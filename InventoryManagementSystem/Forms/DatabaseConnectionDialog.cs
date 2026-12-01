using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    /// <summary>
    /// Guided SQL Server setup & connection dialog shown when running on a new PC
    /// where LocalDB or SQLEXPRESS is stopped or uses a custom instance name.
    /// </summary>
    public class DatabaseConnectionDialog : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        private ComboBox _cboServer = null!;
        private Label _lblStatus = null!;

        public string ConnectedStatusMessage { get; private set; } = string.Empty;

        public DatabaseConnectionDialog(string initialError)
        {
            Text = "Database Setup & Connection — Inventory Pro";
            UITheme.ApplyWindowIcon(this);
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(540, 470);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UITheme.CanvasBg;
            Font = UITheme.FontRegular;
            DoubleBuffered = true;

            Paint += (s, e) =>
            {
                UITheme.PaintAmbientBackground(e.Graphics, ClientRectangle);
                UITheme.PaintFramelessWindowBorder(e.Graphics, ClientRectangle);
            };
            MouseDown += DragWindow;

            InitializeControls(initialError);
        }

        private void DragWindow(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        private void InitializeControls(string initialError)
        {
            var btnClose = new Button
            {
                Text = "✕",
                Size = new Size(38, 34),
                Location = new Point(Width - 44, 8),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(203, 213, 225),
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(220, 38, 38);
            btnClose.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnClose);

            var lblTitle = new Label
            {
                Text = "SQL Server Connection Setup",
                UseMnemonic = false,
                Font = UITheme.FontWelcome,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(28, 18),
                AutoSize = true
            };
            lblTitle.MouseDown += DragWindow;
            Controls.Add(lblTitle);

            var lblSub = new Label
            {
                Text = "Connect Inventory Pro to SQL Server LocalDB or SQL Server Express on this PC.",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.SidebarTextMuted,
                BackColor = Color.Transparent,
                Location = new Point(30, 66),
                MaximumSize = new Size(Width - 60, 0),
                AutoSize = true
            };
            Controls.Add(lblSub);

            var card = new GlassCardPanel
            {
                Location = new Point(28, 98),
                Size = new Size(Width - 56, 344),
                Padding = new Padding(22)
            };

            int x = 22;
            int w = card.Width - 44;
            int y = 18;

            card.Controls.Add(new Label
            {
                Text = "SQL Server Instance Name",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = Color.FromArgb(219, 234, 254),
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                AutoSize = true
            });
            y += 24;

            _cboServer = new ComboBox
            {
                Location = new Point(x, y),
                Size = new Size(w, 28),
                DropDownStyle = ComboBoxStyle.DropDown
            };
            UITheme.StyleComboBox(_cboServer);
            _cboServer.Items.AddRange(new object[]
            {
                @"(localdb)\MSSQLLocalDB",
                @".\SQLEXPRESS",
                @"localhost\SQLEXPRESS",
                @"localhost",
                @"(local)"
            });
            _cboServer.Text = DbConnection.ActiveServer;
            card.Controls.Add(_cboServer);
            y += 42;

            var btnConnect = new GradientButton
            {
                Text = "Test & Connect Database",
                Location = new Point(x, y),
                Size = new Size(214, 38),
                CornerRadius = 9,
                GradientStart = UITheme.ElectricBlue,
                GradientEnd = UITheme.PrimaryBlue
            };
            btnConnect.Click += BtnConnect_Click;
            card.Controls.Add(btnConnect);

            var btnStartLocalDb = new GradientButton
            {
                Text = "Auto-Start LocalDB",
                Location = new Point(x + 226, y),
                Size = new Size(w - 226, 38),
                CornerRadius = 9,
                GradientStart = UITheme.TealGlow,
                GradientEnd = UITheme.SuccessGreen
            };
            btnStartLocalDb.Click += BtnStartLocalDb_Click;
            card.Controls.Add(btnStartLocalDb);
            y += 50;

            _lblStatus = new Label
            {
                Text = initialError,
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = Color.FromArgb(251, 191, 36),
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                MaximumSize = new Size(w, 0),
                AutoSize = true
            };
            card.Controls.Add(_lblStatus);

            var lnkDownloadLocalDb = new LinkLabel
            {
                Text = "Need SQL Server on this PC? Download Microsoft SQL Server Express / LocalDB",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                LinkColor = UITheme.ElectricBlue,
                ActiveLinkColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(x, card.Height - 72),
                MaximumSize = new Size(w, 0),
                AutoSize = true
            };
            lnkDownloadLocalDb.LinkClicked += (s, e) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/sql-server-express-localdb",
                        UseShellExecute = true
                    });
                }
                catch { }
            };
            card.Controls.Add(lnkDownloadLocalDb);

            var btnExit = new Button
            {
                Text = "Exit Application",
                Location = new Point(card.Width - 162, card.Height - 38),
                Size = new Size(140, 30)
            };
            UITheme.StyleSecondaryButton(btnExit);
            btnExit.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            card.Controls.Add(btnExit);

            Controls.Add(card);
            AcceptButton = btnConnect;
        }

        private void BtnStartLocalDb_Click(object? sender, EventArgs e)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                bool started = DbConnection.TryStartLocalDbInstance(out string msg);
                _lblStatus.Text = msg;
                _lblStatus.ForeColor = started ? UITheme.TealGlow : Color.FromArgb(248, 113, 113);
                if (started)
                {
                    _cboServer.Text = @"(localdb)\MSSQLLocalDB";
                    BtnConnect_Click(sender, e);
                }
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void BtnConnect_Click(object? sender, EventArgs e)
        {
            string server = _cboServer.Text.Trim();
            if (string.IsNullOrWhiteSpace(server))
            {
                _lblStatus.Text = "Please enter or select a SQL Server instance name.";
                _lblStatus.ForeColor = Color.FromArgb(248, 113, 113);
                return;
            }

            Cursor = Cursors.WaitCursor;
            try
            {
                DbConnection.SetCustomServer(server, persist: true);
                if (DatabaseInitializer.InitializeDatabase(out string statusMsg))
                {
                    ConnectedStatusMessage = statusMsg;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else
                {
                    _lblStatus.Text = statusMsg;
                    _lblStatus.ForeColor = Color.FromArgb(248, 113, 113);
                }
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }
    }
}
