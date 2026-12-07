using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    public sealed record CommandPaletteEntry(string Title, string Subtitle, string Category, Action Execute);

    /// <summary>
    /// Keyboard-first Ctrl+K Command Palette allowing instant navigation, actions, and product SKU jumps.
    /// </summary>
    public sealed class CommandPaletteDialog : Form
    {
        private readonly List<CommandPaletteEntry> _allEntries;
        private List<CommandPaletteEntry> _filteredEntries = new List<CommandPaletteEntry>();
        private TextBox _txtQuery = null!;
        private ListBox _lstResults = null!;
        private Label _lblHint = null!;

        public CommandPaletteDialog(IEnumerable<CommandPaletteEntry> entries)
        {
            _allEntries = entries.ToList();

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(560, 410);
            BackColor = UITheme.IsDarkMode ? Color.FromArgb(17, 24, 39) : Color.White;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;

            InitializeLayout();
            ApplyFilter(string.Empty);
        }

        private void InitializeLayout()
        {
            var searchHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(16, 14, 16, 10),
                BackColor = UITheme.IsDarkMode ? Color.FromArgb(20, 29, 46) : Color.FromArgb(248, 250, 252)
            };
            searchHost.Paint += (s, e) =>
            {
                using Pen div = new Pen(UITheme.BorderSubtle, 1f);
                e.Graphics.DrawLine(div, 0, searchHost.Height - 1, searchHost.Width, searchHost.Height - 1);
            };

            _txtQuery = new TextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = searchHost.BackColor,
                ForeColor = UITheme.TextPrimary,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Regular),
                PlaceholderText = "Type a command, screen, or product SKU..."
            };
            _txtQuery.TextChanged += (s, e) => ApplyFilter(_txtQuery.Text);
            _txtQuery.KeyDown += TxtQuery_KeyDown;
            searchHost.Controls.Add(_txtQuery);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                Padding = new Padding(16, 0, 16, 0),
                BackColor = UITheme.IsDarkMode ? Color.FromArgb(14, 20, 33) : Color.FromArgb(241, 245, 249)
            };
            footer.Paint += (s, e) =>
            {
                using Pen div = new Pen(UITheme.BorderSubtle, 1f);
                e.Graphics.DrawLine(div, 0, 0, footer.Width, 0);
            };
            _lblHint = new Label
            {
                Dock = DockStyle.Fill,
                Text = "↑↓ Navigate   •   Enter Select   •   Esc Close",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent
            };
            footer.Controls.Add(_lblHint);

            _lstResults = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = BackColor,
                ForeColor = UITheme.TextPrimary,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 46,
                IntegralHeight = false
            };
            _lstResults.DrawItem += LstResults_DrawItem;
            _lstResults.DoubleClick += (s, e) => ExecuteSelected();
            _lstResults.Click += (s, e) => ExecuteSelected();

            Controls.Add(_lstResults);
            Controls.Add(searchHost);
            Controls.Add(footer);

            Shown += (s, e) => _txtQuery.Focus();
            Deactivate += (s, e) =>
            {
                if (!IsDisposed && Visible) Close();
            };
        }

        private void ApplyFilter(string raw)
        {
            string q = (raw ?? string.Empty).Trim();
            _filteredEntries = string.IsNullOrEmpty(q)
                ? _allEntries.Take(14).ToList()
                : _allEntries
                    .Where(item =>
                        item.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        item.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        item.Category.Contains(q, StringComparison.OrdinalIgnoreCase))
                    .Take(16)
                    .ToList();

            _lstResults.BeginUpdate();
            _lstResults.Items.Clear();
            foreach (var entry in _filteredEntries)
            {
                _lstResults.Items.Add(entry);
            }
            if (_lstResults.Items.Count > 0)
            {
                _lstResults.SelectedIndex = 0;
            }
            _lstResults.EndUpdate();
        }

        private void TxtQuery_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down)
            {
                e.Handled = true;
                if (_lstResults.Items.Count > 0)
                    _lstResults.SelectedIndex = Math.Min(_lstResults.Items.Count - 1, _lstResults.SelectedIndex + 1);
            }
            else if (e.KeyCode == Keys.Up)
            {
                e.Handled = true;
                if (_lstResults.Items.Count > 0)
                    _lstResults.SelectedIndex = Math.Max(0, _lstResults.SelectedIndex - 1);
            }
            else if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                ExecuteSelected();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        private void ExecuteSelected()
        {
            if (_lstResults.SelectedItem is CommandPaletteEntry selected)
            {
                DialogResult = DialogResult.OK;
                Close();
                selected.Execute();
            }
        }

        private void LstResults_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _filteredEntries.Count) return;

            var item = _filteredEntries[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            Color bg = selected
                ? (UITheme.IsDarkMode ? Color.FromArgb(30, 48, 82) : Color.FromArgb(239, 246, 255))
                : BackColor;

            using (SolidBrush b = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
            }

            if (selected)
            {
                using SolidBrush accent = new SolidBrush(UITheme.ElectricBlue);
                e.Graphics.FillRectangle(accent, e.Bounds.X, e.Bounds.Y + 6, 3, e.Bounds.Height - 12);
            }

            Rectangle titleRect = new Rectangle(e.Bounds.X + 16, e.Bounds.Y + 5, e.Bounds.Width - 110, 20);
            Rectangle subRect = new Rectangle(e.Bounds.X + 16, e.Bounds.Y + 24, e.Bounds.Width - 110, 17);
            Rectangle catRect = new Rectangle(e.Bounds.Right - 96, e.Bounds.Y + 12, 82, 22);

            TextRenderer.DrawText(
                e.Graphics,
                item.Title,
                UITheme.FontBold,
                titleRect,
                UITheme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                e.Graphics,
                item.Subtitle,
                UITheme.FontSmall,
                subRect,
                UITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath pill = UITheme.CreateRoundedPath(catRect, 6))
            using (SolidBrush pillBg = new SolidBrush(UITheme.IsDarkMode ? Color.FromArgb(24, 34, 54) : Color.FromArgb(226, 232, 240)))
            {
                e.Graphics.FillPath(pillBg, pill);
            }
            TextRenderer.DrawText(
                e.Graphics,
                item.Category,
                new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold),
                catRect,
                UITheme.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 4 && Height > 4)
            {
                using GraphicsPath gp = UITheme.CreateRoundedPath(new Rectangle(0, 0, Width, Height), 12);
                Region = new Region(gp);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath borderPath = UITheme.CreateRoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), 12);
            using Pen borderPen = new Pen(UITheme.IsDarkMode ? Color.FromArgb(51, 65, 85) : Color.FromArgb(203, 213, 225), 1.4f);
            e.Graphics.DrawPath(borderPen, borderPath);
        }
    }
}
