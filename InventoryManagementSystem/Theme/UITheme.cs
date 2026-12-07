using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace InventoryManagementSystem.Theme
{
    /// <summary>
    /// Double-buffered glass-style rounded card with subtle gradient fill and glowing electric-blue edge.
    /// Adapts automatically when Dark Mode is toggled.
    /// </summary>
    public class GlassCardPanel : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 14;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color GlowAccent { get; set; } = Color.FromArgb(56, 139, 253);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ShowTopGlowTint { get; set; } = false;

        public GlassCardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Padding = new Padding(16);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Rectangle shadowRect = new Rectangle(3, 4, Math.Max(2, Width - 5), Math.Max(2, Height - 5));
            Rectangle rect = new Rectangle(1, 1, Math.Max(2, Width - 4), Math.Max(2, Height - 5));

            if (UITheme.IsDarkMode)
            {
                using (GraphicsPath shadowPath = UITheme.CreateRoundedPath(shadowRect, CornerRadius))
                using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(42, 0, 0, 0)))
                {
                    g.FillPath(shadowBrush, shadowPath);
                }
            }
            else
            {
                using (GraphicsPath shadowPath = UITheme.CreateRoundedPath(shadowRect, CornerRadius))
                using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(14, 15, 23, 42)))
                {
                    g.FillPath(shadowBrush, shadowPath);
                }
            }

            using (GraphicsPath path = UITheme.CreateRoundedPath(rect, CornerRadius))
            {
                if (UITheme.IsDarkMode)
                {
                    Color topFill = ShowTopGlowTint
                        ? UITheme.BlendColor(Color.FromArgb(17, 24, 39), GlowAccent, 0.06f)
                        : Color.FromArgb(17, 24, 39);
                    Color bottomFill = Color.FromArgb(14, 20, 33);

                    using (LinearGradientBrush fill = new LinearGradientBrush(rect, topFill, bottomFill, 135f))
                    {
                        g.FillPath(fill, path);
                    }

                    // Crisp 1px neutral hairline border (restrained, no loud neon glow)
                    Color borderColor = ShowTopGlowTint
                        ? UITheme.BlendColor(Color.FromArgb(30, 41, 59), GlowAccent, 0.24f)
                        : Color.FromArgb(30, 41, 59);
                    using (Pen borderPen = new Pen(borderColor, 1f))
                    {
                        g.DrawPath(borderPen, path);
                    }

                    // Whisper-soft top edge highlight for architectural depth
                    Rectangle innerTop = new Rectangle(rect.X + CornerRadius, rect.Y + 1, Math.Max(1, rect.Width - CornerRadius * 2), 1);
                    Color highlightCol = ShowTopGlowTint
                        ? Color.FromArgb(46, GlowAccent)
                        : Color.FromArgb(18, 255, 255, 255);
                    using (Pen highlightPen = new Pen(highlightCol, 1f))
                    {
                        g.DrawLine(highlightPen, innerTop.Left, innerTop.Top, innerTop.Right, innerTop.Top);
                    }
                }
                else
                {
                    using (SolidBrush fill = new SolidBrush(Color.White))
                    using (Pen borderPen = new Pen(Color.FromArgb(216, 224, 236), 1f))
                    {
                        g.FillPath(fill, path);
                        g.DrawPath(borderPen, path);
                    }
                }
            }

            base.OnPaint(e);
        }
    }

    /// <summary>
    /// Rounded gradient button with hover glow, used for active sidebar pills and Quick Action tiles.
    /// </summary>
    public class GradientButton : Button
    {
        private bool _isHovered = false;
        private bool _isPressed = false;
        private float _hoverProgress = 0f;
        private System.Windows.Forms.Timer? _hoverTimer;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color GradientStart { get; set; } = Color.FromArgb(37, 99, 235);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color GradientEnd { get; set; } = Color.FromArgb(29, 78, 216);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 10;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsOutline { get; set; } = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string IconKind { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsActiveNav { get; set; } = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsSidebarItem { get; set; } = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IconOnly { get; set; } = false;

        public GradientButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Font = UITheme.FontBold;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            StartHoverAnimation();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            _isPressed = false;
            StartHoverAnimation();
            base.OnMouseLeave(e);
        }

        private void StartHoverAnimation()
        {
            if (!IsHandleCreated || !Visible)
            {
                _hoverProgress = _isHovered ? 1f : 0f;
                Invalidate();
                return;
            }

            if (_hoverTimer == null)
            {
                _hoverTimer = new System.Windows.Forms.Timer { Interval = 16 };
                _hoverTimer.Tick += (s, e) =>
                {
                    float target = _isHovered ? 1f : 0f;
                    float step = 0.22f;
                    if (Math.Abs(_hoverProgress - target) <= step)
                    {
                        _hoverProgress = target;
                        _hoverTimer.Stop();
                    }
                    else
                    {
                        _hoverProgress += target > _hoverProgress ? step : -step;
                    }
                    Invalidate();
                };
            }
            _hoverTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hoverTimer?.Stop();
                _hoverTimer?.Dispose();
                _hoverTimer = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _isPressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _isPressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            base.OnPaintBackground(pevent);
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(1, 1, Math.Max(2, Width - 3), Math.Max(2, Height - 3));
            using (GraphicsPath path = UITheme.CreateRoundedPath(rect, CornerRadius))
            {
                if (!Enabled)
                {
                    Color disFill = UITheme.IsDarkMode ? Color.FromArgb(26, 35, 50) : Color.FromArgb(226, 232, 240);
                    Color disBorder = UITheme.IsDarkMode ? Color.FromArgb(40, 52, 74) : Color.FromArgb(203, 213, 225);
                    using (SolidBrush dis = new SolidBrush(disFill))
                    using (Pen pen = new Pen(disBorder, 1f))
                    {
                        g.FillPath(dis, path);
                        g.DrawPath(pen, path);
                    }
                }
                else if (IsSidebarItem && IsOutline)
                {
                    if (_hoverProgress > 0.01f)
                    {
                        int alpha = (int)Math.Round(255 * _hoverProgress);
                        Color hovBase = UITheme.IsDarkMode ? Color.FromArgb(24, 33, 51) : Color.FromArgb(239, 246, 255);
                        using (SolidBrush hoverFill = new SolidBrush(Color.FromArgb(alpha, hovBase)))
                        {
                            g.FillPath(hoverFill, path);
                        }
                    }
                }
                else if (IsOutline)
                {
                    Color baseFill = UITheme.IsDarkMode ? Color.FromArgb(20, 29, 46) : Color.FromArgb(248, 250, 252);
                    Color hovFill = UITheme.IsDarkMode ? Color.FromArgb(30, 42, 64) : Color.FromArgb(239, 246, 255);
                    Color basePen = UITheme.IsDarkMode ? Color.FromArgb(45, 58, 82) : Color.FromArgb(203, 213, 225);
                    Color hovPen = Color.FromArgb(150, 59, 130, 246);

                    Color fillC = UITheme.BlendColorAlpha(baseFill, hovFill, _hoverProgress);
                    Color penC = UITheme.BlendColorAlpha(basePen, hovPen, _hoverProgress);
                    using (SolidBrush fill = new SolidBrush(fillC))
                    using (Pen pen = new Pen(penC, 1.1f))
                    {
                        g.FillPath(fill, path);
                        g.DrawPath(pen, path);
                    }
                }
                else
                {
                    Color c1 = _isPressed ? ControlPaint.Dark(GradientStart, 0.1f)
                             : UITheme.BlendColor(GradientStart, ControlPaint.Light(GradientStart, 0.14f), _hoverProgress);
                    Color c2 = _isPressed ? ControlPaint.Dark(GradientEnd, 0.1f)
                             : UITheme.BlendColor(GradientEnd, ControlPaint.Light(GradientEnd, 0.14f), _hoverProgress);

                    using (LinearGradientBrush grad = new LinearGradientBrush(rect, c1, c2, 115f))
                    {
                        g.FillPath(grad, path);
                    }

                    int rimAlpha = (int)Math.Round(110 + (85 * _hoverProgress));
                    using (Pen rim = new Pen(Color.FromArgb(Math.Clamp(rimAlpha, 0, 255), Color.White), 1f))
                    {
                        g.DrawPath(rim, path);
                    }

                    if (IsActiveNav && !IconOnly)
                    {
                        using (SolidBrush bar = new SolidBrush(Color.FromArgb(56, 189, 248)))
                        {
                            g.FillRectangle(bar, rect.X + 2, rect.Y + 6, 3, Math.Max(8, rect.Height - 12));
                        }
                    }
                }
            }

            Color textCol = !Enabled
                ? (UITheme.IsDarkMode ? Color.FromArgb(100, 116, 139) : Color.FromArgb(148, 163, 184))
                : (IsSidebarItem && IsOutline
                    ? (UITheme.IsDarkMode
                        ? UITheme.BlendColor(Color.FromArgb(165, 190, 224), Color.White, _hoverProgress)
                        : UITheme.BlendColor(Color.FromArgb(51, 65, 85), UITheme.PrimaryBlue, _hoverProgress))
                    : (IsOutline ? (UITheme.IsDarkMode ? Color.FromArgb(219, 234, 254) : UITheme.TextPrimary) : ForeColor));

            bool hasIcon = !string.IsNullOrWhiteSpace(IconKind);
            if (hasIcon && (IconOnly || TextAlign == ContentAlignment.MiddleLeft))
            {
                Color iconCol = IsSidebarItem && IsOutline
                    ? (UITheme.IsDarkMode
                        ? UITheme.BlendColor(Color.FromArgb(148, 175, 214), UITheme.ElectricBlue, _hoverProgress)
                        : UITheme.BlendColor(Color.FromArgb(71, 85, 105), UITheme.PrimaryBlue, _hoverProgress))
                    : (IsOutline
                        ? (UITheme.IsDarkMode
                            ? UITheme.BlendColor(Color.FromArgb(147, 197, 253), UITheme.ElectricBlue, _hoverProgress)
                            : UITheme.BlendColor(Color.FromArgb(71, 85, 105), UITheme.PrimaryBlue, _hoverProgress))
                        : Color.White);
                float iconX = IconOnly ? (Width - 16) / 2f : 14f;
                UITheme.DrawNavIcon(g, IconKind, new RectangleF(iconX, (Height - 16) / 2f, 16, 16), iconCol);
            }

            if (IconOnly && hasIcon)
                return;

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (TextAlign == ContentAlignment.MiddleLeft)
            {
                flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                int leftPad = hasIcon ? 38 : Padding.Left;
                Rectangle textRect = new Rectangle(leftPad, 0, Width - leftPad - 8, Height);
                TextRenderer.DrawText(g, Text, Font, textRect, textCol, flags);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, textCol, flags);
            }
        }
    }

    /// <summary>
    /// Smooth GDI+ pill toggle switch for the Dark Mode toggle in the sidebar.
    /// </summary>
    public class ToggleSwitch : Control
    {
        private bool _checked = true;
        private float _knobProgress = 1f;
        private System.Windows.Forms.Timer? _animTimer;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Checked
        {
            get => _checked;
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    StartKnobAnimation();
                    CheckedChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public event EventHandler? CheckedChanged;

        public ToggleSwitch()
        {
            Size = new Size(44, 22);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        private void StartKnobAnimation()
        {
            float target = _checked ? 1f : 0f;
            if (!IsHandleCreated || !Visible)
            {
                _knobProgress = target;
                Invalidate();
                return;
            }

            if (_animTimer == null)
            {
                _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
                _animTimer.Tick += (s, e) =>
                {
                    float t = _checked ? 1f : 0f;
                    float diff = t - _knobProgress;
                    if (Math.Abs(diff) < 0.04f)
                    {
                        _knobProgress = t;
                        _animTimer.Stop();
                    }
                    else
                    {
                        _knobProgress += diff * 0.34f;
                    }
                    Invalidate();
                };
            }
            _animTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer?.Stop();
                _animTimer?.Dispose();
                _animTimer = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = UITheme.CreateRoundedPath(track, track.Height / 2))
            {
                Color offCol = Color.FromArgb(148, 163, 184);
                Color cStart = UITheme.BlendColor(offCol, Color.FromArgb(14, 165, 233), _knobProgress);
                Color cEnd = UITheme.BlendColor(offCol, Color.FromArgb(37, 99, 235), _knobProgress);
                using (LinearGradientBrush bg = new LinearGradientBrush(track, cStart, cEnd, 0f))
                {
                    g.FillPath(bg, path);
                }
            }

            int knobSize = Height - 6;
            float minX = 3f;
            float maxX = Width - knobSize - 4f;
            float knobX = minX + (maxX - minX) * _knobProgress;
            using (SolidBrush knob = new SolidBrush(Color.White))
            {
                g.FillEllipse(knob, knobX, 3f, knobSize, knobSize);
            }
        }
    }

    /// <summary>
    /// Live 4-segment password strength indicator bar with High-DPI safe status label.
    /// </summary>
    public class PasswordStrengthMeter : Control
    {
        private int _score = 0;
        private string _statusText = "8+ chars, A-z, 0-9";
        private Color _barColor = Color.FromArgb(147, 174, 212);

        public PasswordStrengthMeter()
        {
            Size = new Size(300, 18);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public void UpdatePassword(string? password)
        {
            var res = Security.PasswordPolicy.Evaluate(password);
            _score = res.Score;
            _statusText = res.Label;
            _barColor = res.Color;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int labelWidth = 118;
            int totalBarWidth = Math.Max(60, Width - labelWidth - 8);
            int gap = 5;
            int segWidth = Math.Max(10, (totalBarWidth - gap * 3) / 4);
            int barY = (Height - 5) / 2;

            Color emptyCol = UITheme.IsDarkMode ? Color.FromArgb(30, 48, 82) : Color.FromArgb(203, 213, 225);

            for (int i = 0; i < 4; i++)
            {
                Rectangle seg = new Rectangle(i * (segWidth + gap), barY, segWidth, 5);
                Color fillCol = i < _score ? _barColor : emptyCol;
                using (GraphicsPath p = UITheme.CreateRoundedPath(seg, 2))
                using (SolidBrush b = new SolidBrush(fillCol))
                {
                    g.FillPath(b, p);
                }
            }

            Rectangle textRect = new Rectangle(totalBarWidth + 6, 0, Width - totalBarWidth - 6, Height);
            Color textCol = _score == 0 ? UITheme.TextMuted : _barColor;
            TextRenderer.DrawText(
                g,
                _statusText,
                new Font("Segoe UI Semibold", 7.75F, FontStyle.Bold),
                textRect,
                textCol,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>
    /// Custom anti-aliased GDI+ Donut Chart displaying In Stock, Low Stock, and Out of Stock proportions.
    /// </summary>
    public class DonutChartControl : Control
    {
        private int _inStock;
        private int _lowStock;
        private int _outOfStock;
        private float _animStep = 1f;
        private float _sweepProgress = 1f;
        private System.Windows.Forms.Timer? _sweepTimer;

        public DonutChartControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
            Size = new Size(138, 138);
            BackColor = Color.Transparent;
        }

        public void SetData(int inStock, int lowStock, int outOfStock)
        {
            _inStock = Math.Max(0, inStock);
            _lowStock = Math.Max(0, lowStock);
            _outOfStock = Math.Max(0, outOfStock);

            int total = _inStock + _lowStock + _outOfStock;
            if (!IsHandleCreated || !Visible || total == 0)
            {
                _animStep = 1f;
                _sweepProgress = 1f;
                _sweepTimer?.Stop();
                Invalidate();
                return;
            }

            _animStep = 0f;
            _sweepProgress = 0f;
            if (_sweepTimer == null)
            {
                _sweepTimer = new System.Windows.Forms.Timer { Interval = 16 };
                _sweepTimer.Tick += (s, e) =>
                {
                    _animStep = Math.Min(1f, _animStep + 0.045f);
                    float inv = 1f - _animStep;
                    _sweepProgress = 1f - (inv * inv * inv); // Cubic ease-out (~360ms)
                    if (_animStep >= 1f)
                    {
                        _sweepProgress = 1f;
                        _sweepTimer.Stop();
                    }
                    Invalidate();
                };
            }
            _sweepTimer.Start();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _sweepTimer?.Stop();
                _sweepTimer?.Dispose();
                _sweepTimer = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int pad = 12;
            int dia = Math.Max(40, Math.Min(Width, Height) - pad * 2);
            Rectangle arcRect = new Rectangle((Width - dia) / 2, (Height - dia) / 2, dia, dia);
            float thickness = 16f;

            int total = _inStock + _lowStock + _outOfStock;

            using (Pen trackPen = new Pen(UITheme.IsDarkMode ? Color.FromArgb(30, 48, 84) : Color.FromArgb(226, 232, 240), thickness))
            {
                g.DrawEllipse(trackPen, arcRect);
            }

            if (total > 0 && _sweepProgress > 0.005f)
            {
                float startAngle = -90f;
                float remainingDeg = 360f * _sweepProgress;

                void DrawSlice(int value, Color color)
                {
                    if (value <= 0 || remainingDeg <= 0.1f) return;
                    float fullSweep = 360f * value / total;
                    float sweep = Math.Min(fullSweep, remainingDeg);
                    if (sweep > 359.5f) sweep = 359.5f;
                    using (Pen slicePen = new Pen(color, thickness))
                    {
                        slicePen.StartCap = LineCap.Flat;
                        slicePen.EndCap = LineCap.Flat;
                        g.DrawArc(slicePen, arcRect, startAngle, sweep);
                    }
                    startAngle += fullSweep;
                    remainingDeg -= sweep;
                }

                DrawSlice(_inStock, Color.FromArgb(14, 165, 233));    // Electric Blue
                DrawSlice(_lowStock, Color.FromArgb(245, 158, 11));   // Amber Orange
                DrawSlice(_outOfStock, Color.FromArgb(239, 68, 68));  // Crimson Red
            }

            // Center label: Animated Total Count + "Products"
            int displayCount = (int)Math.Round(total * _sweepProgress);
            string numText = displayCount.ToString("N0");
            using (Font numFont = new Font("Segoe UI", 16F, FontStyle.Bold))
            using (Font subFont = new Font("Segoe UI", 8F, FontStyle.Regular))
            using (SolidBrush numBrush = new SolidBrush(UITheme.TextPrimary))
            using (SolidBrush subBrush = new SolidBrush(UITheme.TextMuted))
            {
                SizeF numSz = g.MeasureString(numText, numFont);
                SizeF subSz = g.MeasureString("Products", subFont);
                float centerY = Height / 2f;

                g.DrawString(numText, numFont, numBrush, (Width - numSz.Width) / 2f, centerY - numSz.Height + 6);
                g.DrawString("Products", subFont, subBrush, (Width - subSz.Width) / 2f, centerY + 3);
            }
        }
    }

    public enum ToastKind
    {
        Success,
        Info,
        Warning
    }

    /// <summary>
    /// Non-blocking slide-in toast notification banner anchored at the top-right of the active window.
    /// Replaces disruptive routine "Saved!" MessageBoxes while keeping keyboard/scanner focus intact.
    /// </summary>
    public sealed class ToastNotificationBanner : Control
    {
        private readonly string _message;
        private readonly ToastKind _kind;
        private readonly System.Windows.Forms.Timer _animTimer;
        private readonly System.Windows.Forms.Timer _holdTimer;
        private float _slideProgress = 0f; // 0 = offscreen right, 1 = docked
        private bool _closing = false;
        private int _targetLeft;
        private int _startLeft;

        public ToastNotificationBanner(Form host, string message, ToastKind kind)
        {
            _message = message;
            _kind = kind;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
            Name = "ActiveToastBanner";
            Cursor = Cursors.Hand;

            int width = Math.Min(380, Math.Max(260, host.ClientSize.Width - 48));
            Size measured = TextRenderer.MeasureText(
                message,
                UITheme.FontBold,
                new Size(width - 62, 160),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int height = Math.Max(52, measured.Height + 24);
            Size = new Size(width, height);
            BackColor = UITheme.IsDarkMode ? Color.FromArgb(14, 27, 54) : Color.White;

            UpdateSlideBounds(host);
            Location = new Point(_startLeft, GetTopOffset(host));
            Anchor = AnchorStyles.Top | AnchorStyles.Right;

            _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _holdTimer = new System.Windows.Forms.Timer { Interval = 2900 };

            _animTimer.Tick += AnimTimer_Tick;
            _holdTimer.Tick += (s, e) =>
            {
                _holdTimer.Stop();
                BeginDismiss();
            };

            Click += (s, e) => BeginDismiss();
        }

        private static int GetTopOffset(Form host) => host.MainMenuStrip != null ? 68 : 48;

        private void UpdateSlideBounds(Form host)
        {
            _targetLeft = Math.Max(16, host.ClientSize.Width - Width - 22);
            _startLeft = host.ClientSize.Width + 12;
        }

        public void ShowAnimated()
        {
            if (Parent is Form host)
            {
                UpdateSlideBounds(host);
            }
            BringToFront();
            _animTimer.Start();
            _holdTimer.Start();
        }

        public void BeginDismiss()
        {
            if (_closing) return;
            _closing = true;
            _holdTimer.Stop();
            _animTimer.Start();
        }

        private void AnimTimer_Tick(object? sender, EventArgs e)
        {
            if (IsDisposed || Parent is not Form host)
            {
                _animTimer.Stop();
                return;
            }

            UpdateSlideBounds(host);

            if (!_closing)
            {
                _slideProgress = Math.Min(1f, _slideProgress + 0.14f);
                float inv = 1f - _slideProgress;
                float eased = 1f - (inv * inv * inv);
                Left = (int)Math.Round(_startLeft + (_targetLeft - _startLeft) * eased);
                if (_slideProgress >= 1f)
                {
                    Left = _targetLeft;
                    _animTimer.Stop();
                }
            }
            else
            {
                _slideProgress = Math.Max(0f, _slideProgress - 0.16f);
                float eased = _slideProgress * _slideProgress;
                Left = (int)Math.Round(_startLeft + (_targetLeft - _startLeft) * eased);
                if (_slideProgress <= 0f)
                {
                    _animTimer.Stop();
                    Parent?.Controls.Remove(this);
                    Dispose();
                }
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 4 && Height > 4)
            {
                using GraphicsPath gp = UITheme.CreateRoundedPath(new Rectangle(0, 0, Width, Height), 10);
                Region = new Region(gp);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color accent = _kind switch
            {
                ToastKind.Warning => UITheme.WarningAmber,
                ToastKind.Info => UITheme.ElectricBlue,
                _ => UITheme.SuccessGreen
            };

            Color bgTop = UITheme.IsDarkMode ? Color.FromArgb(17, 33, 66) : Color.FromArgb(255, 255, 255);
            Color bgBot = UITheme.IsDarkMode ? Color.FromArgb(11, 22, 46) : Color.FromArgb(246, 249, 254);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UITheme.CreateRoundedPath(rect, 10))
            using (LinearGradientBrush fill = new LinearGradientBrush(rect, bgTop, bgBot, 90f))
            using (Pen border = new Pen(Color.FromArgb(175, accent), 1.4f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            // Left accent stripe
            using (SolidBrush bar = new SolidBrush(accent))
            {
                g.FillRectangle(bar, 0, 0, 5, Height);
            }

            // Status icon circle
            int iconY = (Height - 24) / 2;
            Rectangle iconCircle = new Rectangle(15, iconY, 24, 24);
            using (SolidBrush circleFill = new SolidBrush(Color.FromArgb(UITheme.IsDarkMode ? 45 : 32, accent)))
            using (Pen iconPen = new Pen(accent, 2.1f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.FillEllipse(circleFill, iconCircle);
                if (_kind == ToastKind.Success)
                {
                    g.DrawLines(iconPen, new[]
                    {
                        new PointF(21.5f, iconY + 12.5f),
                        new PointF(25.5f, iconY + 16.5f),
                        new PointF(33f, iconY + 8.5f)
                    });
                }
                else
                {
                    g.DrawLine(iconPen, 27f, iconY + 7f, 27f, iconY + 13.5f);
                    using SolidBrush dot = new SolidBrush(accent);
                    g.FillEllipse(dot, 25.7f, iconY + 16.2f, 2.6f, 2.6f);
                }
            }

            Rectangle textRect = new Rectangle(48, 8, Width - 74, Height - 16);
            TextRenderer.DrawText(
                g,
                _message,
                UITheme.FontBold,
                textRect,
                UITheme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Subtle dismiss '×'
            Rectangle closeRect = new Rectangle(Width - 24, 6, 18, 18);
            TextRenderer.DrawText(g, "×", UITheme.FontBold, closeRect, UITheme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
                _holdTimer.Stop();
                _holdTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => UITheme.TopBarBg;
        public override Color MenuStripGradientEnd => UITheme.TopBarBg;
        public override Color MenuItemSelected => UITheme.IsDarkMode ? Color.FromArgb(30, 48, 82) : Color.FromArgb(219, 234, 254);
        public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
        public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
        public override Color MenuItemPressedGradientBegin => UITheme.IsDarkMode ? Color.FromArgb(37, 99, 235) : Color.FromArgb(191, 219, 254);
        public override Color MenuItemPressedGradientEnd => MenuItemPressedGradientBegin;
        public override Color MenuItemBorder => UITheme.IsDarkMode ? Color.FromArgb(59, 130, 246) : Color.FromArgb(147, 197, 253);
        public override Color MenuBorder => UITheme.BorderSubtle;
        public override Color ToolStripDropDownBackground => UITheme.IsDarkMode ? Color.FromArgb(14, 19, 29) : Color.White;
        public override Color ImageMarginGradientBegin => ToolStripDropDownBackground;
        public override Color ImageMarginGradientMiddle => ToolStripDropDownBackground;
        public override Color ImageMarginGradientEnd => ToolStripDropDownBackground;
        public override Color SeparatorDark => UITheme.BorderSubtle;
        public override Color SeparatorLight => Color.Transparent;
    }

    /// <summary>
    /// Centralized Obsidian Dark & Crisp Light Theme with live Dark/Light mode switching support.
    /// </summary>
    public static class UITheme
    {
        public static bool IsDarkMode { get; set; } = true;

        // Dynamic theme-aware colors (3-tier neutral obsidian in Dark Mode, crisp alabaster in Light Mode)
        public static Color TopBarBg          => IsDarkMode ? Color.FromArgb(9, 12, 19)     : Color.FromArgb(248, 250, 252);
        public static Color CanvasBg          => IsDarkMode ? Color.FromArgb(11, 15, 23)    : Color.FromArgb(241, 245, 249);
        public static Color SidebarBg         => IsDarkMode ? Color.FromArgb(14, 19, 29)    : Color.White;
        public static Color CardSurface       => IsDarkMode ? Color.FromArgb(17, 24, 39)    : Color.White;
        public static Color InputSurface      => IsDarkMode ? Color.FromArgb(22, 31, 48)    : Color.White;
        public static Color BorderSubtle      => IsDarkMode ? Color.FromArgb(30, 41, 59)    : Color.FromArgb(216, 224, 236);

        public static Color TextPrimary       => IsDarkMode ? Color.FromArgb(248, 250, 252) : Color.FromArgb(15, 23, 42);
        public static Color TextSecondary     => IsDarkMode ? Color.FromArgb(203, 213, 225) : Color.FromArgb(51, 65, 85);
        public static Color TextMuted         => IsDarkMode ? Color.FromArgb(136, 150, 174) : Color.FromArgb(100, 116, 139);

        public static readonly Color SidebarHover      = Color.FromArgb(24, 33, 51);
        public static readonly Color SidebarTextMuted  = Color.FromArgb(148, 163, 184);
        public static readonly Color SidebarTextActive = Color.White;

        // Core Accents (60-30-10 restrained semantic palette)
        public static readonly Color PrimaryBlue       = Color.FromArgb(37, 99, 235);    // #2563EB
        public static readonly Color ElectricBlue      = Color.FromArgb(59, 130, 246);   // #3B82F6
        public static readonly Color SuccessGreen      = Color.FromArgb(16, 185, 129);   // #10B981
        public static readonly Color TealGlow          = Color.FromArgb(16, 185, 129);   // #10B981
        public static readonly Color WarningAmber      = Color.FromArgb(245, 158, 11);   // #F59E0B
        public static readonly Color DangerRed         = Color.FromArgb(239, 68, 68);    // #EF4444
        public static readonly Color PurpleAccent      = Color.FromArgb(139, 92, 246);   // #8B5CF6

        public static readonly Color SuccessSoftBg     = Color.FromArgb(22, 163, 74);
        public static readonly Color WarningSoftBg     = Color.FromArgb(217, 119, 6);
        public static readonly Color DangerSoftBg      = Color.FromArgb(220, 38, 38);

        // Typography
        public static readonly Font FontBrandTitle     = new Font("Segoe UI", 13F, FontStyle.Bold);
        public static readonly Font FontBrandSub       = new Font("Segoe UI", 8.25F, FontStyle.Regular);
        public static readonly Font FontWelcome        = new Font("Segoe UI", 17F, FontStyle.Bold);
        public static readonly Font FontSectionHeader  = new Font("Segoe UI Semibold", 11F, FontStyle.Bold);
        public static readonly Font FontCardValue      = new Font("Segoe UI", 19F, FontStyle.Bold);
        public static readonly Font FontCardLabel      = new Font("Segoe UI", 8.75F, FontStyle.Regular);
        public static readonly Font FontNavButton      = new Font("Segoe UI Semibold", 9.75F, FontStyle.Regular);
        public static readonly Font FontRegular        = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        public static readonly Font FontBold           = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
        public static readonly Font FontSmall          = new Font("Segoe UI", 8.5F, FontStyle.Regular);

        public static string FormatCurrency(decimal amount) => $"₱{amount:N2}";

        private static Icon? _cachedAppIcon;

        public static void ApplyWindowIcon(Form form)
        {
            if (form == null) return;
            try
            {
                _cachedAppIcon ??= Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (_cachedAppIcon != null)
                {
                    form.Icon = _cachedAppIcon;
                }
            }
            catch
            {
                // Ignore if running in headless test runner without associated icon
            }
        }

        public static Color BlendColor(Color baseColor, Color accent, float ratio)
        {
            float t = Math.Clamp(ratio, 0f, 1f);
            int r = (int)(baseColor.R * (1 - t) + accent.R * t);
            int g = (int)(baseColor.G * (1 - t) + accent.G * t);
            int b = (int)(baseColor.B * (1 - t) + accent.B * t);
            return Color.FromArgb(Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
        }

        public static Color BlendColorAlpha(Color baseColor, Color accent, float ratio)
        {
            float t = Math.Clamp(ratio, 0f, 1f);
            int a = (int)(baseColor.A * (1 - t) + accent.A * t);
            int r = (int)(baseColor.R * (1 - t) + accent.R * t);
            int g = (int)(baseColor.G * (1 - t) + accent.G * t);
            int b = (int)(baseColor.B * (1 - t) + accent.B * t);
            return Color.FromArgb(Math.Clamp(a, 0, 255), Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
        }

        /// <summary>
        /// Displays a non-blocking slide-in toast notification in the top-right corner of the active Form.
        /// Safe to call even in headless tests (quietly no-ops if no visible Form hosts the control).
        /// </summary>
        public static void ShowToast(Control? caller, string message, ToastKind kind = ToastKind.Success)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            Form? host = caller?.FindForm();
            if (host == null && Application.OpenForms.Count > 0)
            {
                host = Application.OpenForms[Application.OpenForms.Count - 1];
            }
            if (host == null || host.IsDisposed || !host.IsHandleCreated) return;

            for (int i = host.Controls.Count - 1; i >= 0; i--)
            {
                if (host.Controls[i] is ToastNotificationBanner oldToast)
                {
                    host.Controls.RemoveAt(i);
                    oldToast.Dispose();
                }
            }

            var toast = new ToastNotificationBanner(host, message.Trim(), kind);
            host.Controls.Add(toast);
            toast.ShowAnimated();
        }

        public static GraphicsPath CreateRoundedPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || rect.Width <= 2 || rect.Height <= 2)
            {
                path.AddRectangle(rect);
                return path;
            }

            int d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// Paints the deep navy gradient + subtle electric blue ambient light waves on main surfaces.
        /// </summary>
        public static void PaintAmbientBackground(Graphics g, Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            if (!IsDarkMode)
            {
                using (SolidBrush lightBg = new SolidBrush(CanvasBg))
                {
                    g.FillRectangle(lightBg, bounds);
                }
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush bg = new LinearGradientBrush(
                bounds,
                Color.FromArgb(11, 15, 23),
                Color.FromArgb(13, 18, 28),
                135f))
            {
                g.FillRectangle(bg, bounds);
            }

            // Whisper-soft architectural top-right slate-blue ambient depth (restrained so data stays crisp)
            Rectangle glow1 = new Rectangle(bounds.Width - 460, -140, 560, 360);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(glow1);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = Color.FromArgb(18, 59, 130, 246);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, 59, 130, 246) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        /// <summary>
        /// Draws the 3D glowing isometric cube icon shown in the reference screenshot.
        /// </summary>
        public static void DrawIsometricCube(Graphics g, RectangleF bounds, bool glowing = true)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = bounds.X + bounds.Width / 2f;
            float cy = bounds.Y + bounds.Height / 2f;
            float r = Math.Min(bounds.Width, bounds.Height) * 0.44f;

            if (glowing)
            {
                RectangleF glowRect = new RectangleF(cx - r * 1.3f, cy - r * 1.3f, r * 2.6f, r * 2.6f);
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(glowRect);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(85, 56, 189, 248);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, 56, 189, 248) };
                        g.FillPath(pgb, gp);
                    }
                }
            }

            PointF top = new PointF(cx, cy - r);
            PointF right = new PointF(cx + r * 0.88f, cy - r * 0.45f);
            PointF bottomRight = new PointF(cx + r * 0.88f, cy + r * 0.48f);
            PointF bottom = new PointF(cx, cy + r);
            PointF bottomLeft = new PointF(cx - r * 0.88f, cy + r * 0.48f);
            PointF left = new PointF(cx - r * 0.88f, cy - r * 0.45f);
            PointF center = new PointF(cx, cy + r * 0.04f);

            // Top face (bright cyan-blue)
            using (SolidBrush topBrush = new SolidBrush(Color.FromArgb(56, 189, 248)))
            {
                g.FillPolygon(topBrush, new[] { top, right, center, left });
            }
            // Left face (medium electric blue)
            using (SolidBrush leftBrush = new SolidBrush(Color.FromArgb(37, 99, 235)))
            {
                g.FillPolygon(leftBrush, new[] { left, center, bottom, bottomLeft });
            }
            // Right face (deep royal blue)
            using (SolidBrush rightBrush = new SolidBrush(Color.FromArgb(29, 78, 216)))
            {
                g.FillPolygon(rightBrush, new[] { center, right, bottomRight, bottom });
            }
            // Crisp highlight edges
            using (Pen edgePen = new Pen(Color.FromArgb(180, 186, 230, 253), 1.1f))
            {
                g.DrawLine(edgePen, left, center);
                g.DrawLine(edgePen, right, center);
                g.DrawLine(edgePen, center, bottom);
            }
        }

        public static void StyleTextBox(TextBox txt)
        {
            txt.BackColor = InputSurface;
            txt.ForeColor = TextPrimary;
            txt.BorderStyle = BorderStyle.FixedSingle;
            txt.Font = FontRegular;
        }

        private static readonly ConditionalWeakTable<ComboBox, ThemedComboBoxPainter> _comboPainters = new();
        private static readonly ConditionalWeakTable<NumericUpDown, ThemedNumericUpDownPainter> _numericPainters = new();
        private static readonly ConditionalWeakTable<DateTimePicker, ThemedDateTimePickerPainter> _datePickerPainters = new();

        public static void StyleComboBox(ComboBox cbo)
        {
            cbo.BackColor = InputSurface;
            cbo.ForeColor = TextPrimary;
            cbo.FlatStyle = FlatStyle.Flat;
            cbo.Font = FontRegular;
            cbo.DrawMode = DrawMode.OwnerDrawFixed;
            cbo.ItemHeight = Math.Max(22, (int)Math.Ceiling(cbo.Font.GetHeight()) + 4);

            if (!_comboPainters.TryGetValue(cbo, out _))
            {
                _comboPainters.Add(cbo, new ThemedComboBoxPainter(cbo));
            }

            cbo.Invalidate();
        }

        public static void StyleNumericUpDown(NumericUpDown num)
        {
            num.BackColor = InputSurface;
            num.ForeColor = TextPrimary;
            num.BorderStyle = BorderStyle.FixedSingle;
            num.Font = FontRegular;

            if (!_numericPainters.TryGetValue(num, out _))
            {
                _numericPainters.Add(num, new ThemedNumericUpDownPainter(num));
            }

            num.Invalidate(true);
        }

        public static void StyleDateTimePicker(DateTimePicker dtp)
        {
            dtp.Font = FontRegular;
            dtp.CalendarMonthBackground = InputSurface;
            dtp.CalendarForeColor = TextPrimary;
            dtp.CalendarTitleBackColor = IsDarkMode ? Color.FromArgb(20, 29, 46) : PrimaryBlue;
            dtp.CalendarTitleForeColor = Color.White;
            dtp.CalendarTrailingForeColor = TextMuted;

            if (!_datePickerPainters.TryGetValue(dtp, out _))
            {
                _datePickerPainters.Add(dtp, new ThemedDateTimePickerPainter(dtp));
            }

            dtp.Invalidate();
        }

        public static void StyleDataGridView(DataGridView dgv)
        {
            // Enable double-buffering on DataGridView for smooth, flicker-free scrolling
            typeof(DataGridView).InvokeMember(
                "DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
                null,
                dgv,
                new object[] { true });

            dgv.BackgroundColor = IsDarkMode ? Color.FromArgb(15, 22, 35) : Color.White;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = IsDarkMode ? Color.FromArgb(28, 38, 56) : Color.FromArgb(234, 238, 245);
            dgv.EnableHeadersVisualStyles = false;
            dgv.RowHeadersVisible = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.MultiSelect = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.ReadOnly = true;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = 38;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = IsDarkMode ? Color.FromArgb(20, 29, 46) : Color.FromArgb(241, 245, 249);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = IsDarkMode ? Color.FromArgb(148, 163, 184) : Color.FromArgb(51, 65, 85);
            dgv.ColumnHeadersDefaultCellStyle.Font = FontBold;
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = dgv.ColumnHeadersDefaultCellStyle.BackColor;
            dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = dgv.ColumnHeadersDefaultCellStyle.ForeColor;
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 10, 0);

            dgv.RowTemplate.Height = 42;
            dgv.DefaultCellStyle.BackColor = IsDarkMode ? Color.FromArgb(15, 22, 35) : Color.White;
            dgv.DefaultCellStyle.ForeColor = IsDarkMode ? Color.FromArgb(241, 245, 249) : Color.FromArgb(15, 23, 42);
            dgv.DefaultCellStyle.Font = FontRegular;
            dgv.DefaultCellStyle.SelectionBackColor = IsDarkMode ? Color.FromArgb(30, 48, 82) : Color.FromArgb(219, 234, 254);
            dgv.DefaultCellStyle.SelectionForeColor = IsDarkMode ? Color.White : Color.FromArgb(23, 37, 84);
            dgv.DefaultCellStyle.Padding = new Padding(10, 0, 10, 0);

            dgv.AlternatingRowsDefaultCellStyle.BackColor = IsDarkMode ? Color.FromArgb(17, 25, 40) : Color.FromArgb(248, 250, 253);
        }

        public static void StyleButton(Button btn, Color bgColor, Color? fgColor = null)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = bgColor;
            btn.ForeColor = fgColor ?? Color.White;
            btn.Font = FontBold;
            btn.Cursor = Cursors.Hand;
            btn.TextAlign = ContentAlignment.MiddleCenter;
            btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(bgColor, 0.08f);
            btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(bgColor, 0.1f);
            ApplyRoundedRegion(btn, 8);
        }

        public static void StyleSecondaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = IsDarkMode ? Color.FromArgb(45, 58, 82) : Color.FromArgb(203, 213, 225);
            btn.BackColor = IsDarkMode ? Color.FromArgb(22, 31, 48) : Color.White;
            btn.ForeColor = IsDarkMode ? Color.FromArgb(226, 232, 240) : Color.FromArgb(51, 65, 85);
            btn.Font = FontBold;
            btn.Cursor = Cursors.Hand;
            btn.TextAlign = ContentAlignment.MiddleCenter;
            btn.FlatAppearance.MouseOverBackColor = IsDarkMode ? Color.FromArgb(30, 42, 64) : Color.FromArgb(241, 245, 249);
            btn.Region = null;
        }

        private static void ApplyRoundedRegion(Button btn, int radius)
        {
            if (btn.Width > 4 && btn.Height > 4)
            {
                using (GraphicsPath path = CreateRoundedPath(new Rectangle(0, 0, btn.Width, btn.Height), radius))
                {
                    btn.Region = new Region(path);
                }
            }
            btn.Resize -= Btn_ResizeRegion;
            btn.Resize += Btn_ResizeRegion;
        }

        private static void Btn_ResizeRegion(object? sender, EventArgs e)
        {
            if (sender is Button b && b.Width > 4 && b.Height > 4)
            {
                using (GraphicsPath path = CreateRoundedPath(new Rectangle(0, 0, b.Width, b.Height), 8))
                {
                    b.Region = new Region(path);
                }
            }
        }

        /// <summary>
        /// Recursively updates colors and styles of all child controls inside a UserControl/Form
        /// when switching between Dark Mode and Light Mode so no text becomes invisible.
        /// </summary>
        public static void ApplyThemeRecursive(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c.Name == "SidebarPanel" || c.Name == "TitleBarPanel" || c is ToastNotificationBanner)
                    continue;
                if (c is GlassCardPanel || c is GradientButton || c is DonutChartControl || c is ToggleSwitch || c is PasswordStrengthMeter)
                {
                    c.Invalidate();
                }
                else if (c is DataGridView dgv)
                {
                    StyleDataGridView(dgv);
                }
                else if (c is TextBox txt)
                {
                    StyleTextBox(txt);
                }
                else if (c is ComboBox cbo)
                {
                    StyleComboBox(cbo);
                }
                else if (c is NumericUpDown num)
                {
                    StyleNumericUpDown(num);
                }
                else if (c is DateTimePicker dtp)
                {
                    StyleDateTimePicker(dtp);
                }
                else if (c is Button btn)
                {
                    // Restyle standard flat secondary buttons
                    if (btn.FlatStyle == FlatStyle.Flat && btn.FlatAppearance.BorderSize > 0)
                    {
                        StyleSecondaryButton(btn);
                    }
                }
                else if (c is CheckBox chk)
                {
                    chk.ForeColor = TextSecondary;
                }
                else if (c is GroupBox grp)
                {
                    grp.ForeColor = TextSecondary;
                }
                else if (c is LinkLabel lnk)
                {
                    lnk.LinkColor = ElectricBlue;
                    lnk.ActiveLinkColor = IsDarkMode ? Color.White : PrimaryBlue;
                }
                else if (c is Label lbl)
                {
                    // Prevent '&' in titles/descriptions from being eaten as keyboard mnemonics
                    lbl.UseMnemonic = false;

                    // Preserve intentional semantic accent colors (blue, green, amber, red, purple)
                    Color fc = lbl.ForeColor;
                    bool isAccent =
                        fc == ElectricBlue || fc == PrimaryBlue || fc == TealGlow ||
                        fc == SuccessGreen || fc == WarningAmber || fc == DangerRed ||
                        fc == PurpleAccent ||
                        (fc.B > 220 && fc.R < 140) ||                 // sky-blue badge/accent
                        (fc.R > 200 && fc.G < 130 && fc.B < 130) ||   // soft red error/alert
                        (fc.R > 220 && fc.G > 150 && fc.B < 80);      // amber highlight

                    if (!isAccent)
                    {
                        if (lbl.Font.Size >= 10.5f || lbl == parent)
                            lbl.ForeColor = TextPrimary;
                        else if (lbl.Font.Bold)
                            lbl.ForeColor = TextPrimary;
                        else if (lbl.Font.Size <= 8.6f)
                            lbl.ForeColor = TextMuted;
                        else
                            lbl.ForeColor = TextSecondary;
                    }
                }

                if (c.HasChildren)
                {
                    ApplyThemeRecursive(c);
                }
            }
        }

        public static GlassCardPanel CreateCardPanel(Color? glowAccent = null, bool topTint = false)
        {
            return new GlassCardPanel
            {
                GlowAccent = glowAccent ?? Color.FromArgb(56, 139, 253),
                ShowTopGlowTint = topTint
            };
        }

        /// <summary>
        /// Draws crisp 16x16 GDI+ vector navigation icons for sidebar buttons.
        /// </summary>
        public static void DrawNavIcon(Graphics g, string kind, RectangleF r, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using Pen pen = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using SolidBrush brush = new SolidBrush(color);

            float x = r.X, y = r.Y, w = r.Width, h = r.Height;

            switch (kind.ToUpperInvariant())
            {
                case "DASHBOARD":
                    g.DrawRectangle(pen, x + 1, y + 1, 5.5f, 5.5f);
                    g.DrawRectangle(pen, x + 9, y + 1, 5.5f, 5.5f);
                    g.DrawRectangle(pen, x + 1, y + 9, 5.5f, 5.5f);
                    g.DrawRectangle(pen, x + 9, y + 9, 5.5f, 5.5f);
                    break;
                case "PRODUCTS":
                    g.DrawPolygon(pen, new[] { new PointF(x + w / 2, y + 1), new PointF(x + w - 1, y + 4.5f), new PointF(x + w / 2, y + 8), new PointF(x + 1, y + 4.5f) });
                    g.DrawLine(pen, x + 1, y + 4.5f, x + 1, y + h - 4);
                    g.DrawLine(pen, x + w - 1, y + 4.5f, x + w - 1, y + h - 4);
                    g.DrawLine(pen, x + w / 2, y + 8, x + w / 2, y + h - 1);
                    g.DrawLine(pen, x + 1, y + h - 4, x + w / 2, y + h - 1);
                    g.DrawLine(pen, x + w - 1, y + h - 4, x + w / 2, y + h - 1);
                    break;
                case "CATEGORIES":
                    g.DrawPolygon(pen, new[] { new PointF(x + 2, y + 2), new PointF(x + 8.5f, y + 2), new PointF(x + w - 1, y + 9), new PointF(x + 9, y + h - 1), new PointF(x + 2, y + 8.5f) });
                    g.FillEllipse(brush, x + 4.5f, y + 4.5f, 2.5f, 2.5f);
                    break;
                case "SUPPLIERS":
                    g.DrawRectangle(pen, x + 1, y + 3, 9, 8);
                    g.DrawPolygon(pen, new[] { new PointF(x + 10, y + 5), new PointF(x + 13.5f, y + 5), new PointF(x + w - 1, y + 8), new PointF(x + w - 1, y + 11), new PointF(x + 10, y + 11) });
                    g.DrawEllipse(pen, x + 2.5f, y + 11, 3, 3);
                    g.DrawEllipse(pen, x + 10.5f, y + 11, 3, 3);
                    break;
                case "STOCK":
                case "STOCKIN":
                    g.DrawLine(pen, x + 3, y + 5, x + w - 3, y + 5);
                    g.DrawLine(pen, x + w - 6, y + 2, x + w - 3, y + 5);
                    g.DrawLine(pen, x + w - 6, y + 8, x + w - 3, y + 5);
                    g.DrawLine(pen, x + w - 3, y + 11, x + 3, y + 11);
                    g.DrawLine(pen, x + 6, y + 8, x + 3, y + 11);
                    g.DrawLine(pen, x + 6, y + 14, x + 3, y + 11);
                    break;
                case "STOCKOUT":
                    g.DrawLine(pen, x + 2, y + h / 2, x + w - 2, y + h / 2);
                    g.DrawLine(pen, x + w - 6, y + 4, x + w - 2, y + h / 2);
                    g.DrawLine(pen, x + w - 6, y + h - 4, x + w - 2, y + h / 2);
                    break;
                case "HISTORY":
                case "ACTIVITY":
                    g.DrawEllipse(pen, x + 1.5f, y + 1.5f, w - 3, h - 3);
                    g.DrawLine(pen, x + w / 2, y + 4.5f, x + w / 2, y + h / 2);
                    g.DrawLine(pen, x + w / 2, y + h / 2, x + w - 4.5f, y + h / 2 + 2);
                    break;
                case "REPORTS":
                    g.DrawLine(pen, x + 2, y + h - 2, x + w - 2, y + h - 2);
                    g.DrawLine(pen, x + 4, y + h - 2, x + 4, y + 9);
                    g.DrawLine(pen, x + 8, y + h - 2, x + 8, y + 4);
                    g.DrawLine(pen, x + 12, y + h - 2, x + 12, y + 6.5f);
                    break;
                case "USERS":
                case "PROFILE":
                    g.DrawEllipse(pen, x + 5, y + 1.5f, 6, 6);
                    g.DrawArc(pen, x + 2, y + 9, 12, 9, 180, 180);
                    break;
                case "SETTINGS":
                    g.DrawEllipse(pen, x + 5.5f, y + 5.5f, 5, 5);
                    g.DrawEllipse(pen, x + 2, y + 2, 12, 12);
                    break;
                case "SEARCH":
                    g.DrawEllipse(pen, x + 2, y + 2, 9.5f, 9.5f);
                    g.DrawLine(pen, x + 10.2f, y + 10.2f, x + 14.5f, y + 14.5f);
                    break;
                case "LOGOUT":
                    g.DrawLine(pen, x + 2.5f, y + 2.5f, x + 8, y + 2.5f);
                    g.DrawLine(pen, x + 2.5f, y + 2.5f, x + 2.5f, y + 13.5f);
                    g.DrawLine(pen, x + 2.5f, y + 13.5f, x + 8, y + 13.5f);
                    g.DrawLine(pen, x + 6.5f, y + 8, x + 14, y + 8);
                    g.DrawLine(pen, x + 11, y + 5, x + 14, y + 8);
                    g.DrawLine(pen, x + 11, y + 11, x + 14, y + 8);
                    break;
                case "SIDEBAR":
                    g.DrawRectangle(pen, x + 1.5f, y + 2.5f, w - 3f, h - 5f);
                    g.DrawLine(pen, x + 6f, y + 2.5f, x + 6f, y + h - 2.5f);
                    break;
                case "SUN":
                    g.DrawEllipse(pen, x + 4.5f, y + 4.5f, 7f, 7f);
                    g.DrawLine(pen, x + 8, y + 1.2f, x + 8, y + 2.8f);
                    g.DrawLine(pen, x + 8, y + 13.2f, x + 8, y + 14.8f);
                    g.DrawLine(pen, x + 1.2f, y + 8, x + 2.8f, y + 8);
                    g.DrawLine(pen, x + 13.2f, y + 8, x + 14.8f, y + 8);
                    g.DrawLine(pen, x + 3.2f, y + 3.2f, x + 4.4f, y + 4.4f);
                    g.DrawLine(pen, x + 11.6f, y + 11.6f, x + 12.8f, y + 12.8f);
                    g.DrawLine(pen, x + 12.8f, y + 3.2f, x + 11.6f, y + 4.4f);
                    g.DrawLine(pen, x + 4.4f, y + 11.6f, x + 3.2f, y + 12.8f);
                    break;
                case "MOON":
                    g.DrawArc(pen, x + 2.5f, y + 2.2f, 11.5f, 11.5f, 45, 250);
                    g.DrawArc(pen, x + 6f, y + 3.2f, 7.5f, 7.5f, 95, 165);
                    break;
                default:
                    g.FillEllipse(brush, x + 5, y + 5, 6, 6);
                    break;
            }
        }

        /// <summary>
        /// Paints a crisp 1px glowing border around frameless application windows.
        /// </summary>
        public static void PaintFramelessWindowBorder(Graphics g, Rectangle clientRect)
        {
            using Pen border = new Pen(IsDarkMode ? Color.FromArgb(95, 56, 139, 253) : Color.FromArgb(180, 203, 213, 225), 1.5f);
            g.DrawRectangle(border, 0, 0, Math.Max(1, clientRect.Width - 1), Math.Max(1, clientRect.Height - 1));
        }

        /// <summary>
        /// Custom-paints a modern dark-glass rounded status pill with a glowing status dot
        /// ("In Stock", "Low Stock", "Out of Stock") inside a DataGridView cell.
        /// </summary>
        public static void PaintStatusPillCell(DataGridViewCellPaintingEventArgs e, string? status)
        {
            if (string.IsNullOrEmpty(status)) return;

            e.PaintBackground(e.ClipBounds, true);

            Color accent = SuccessGreen;
            Color pillFill = IsDarkMode ? Color.FromArgb(16, 64, 48) : Color.FromArgb(220, 252, 231);
            Color textCol = IsDarkMode ? Color.FromArgb(134, 239, 172) : Color.FromArgb(22, 101, 52);

            if (status.Contains("Out", StringComparison.OrdinalIgnoreCase))
            {
                accent = DangerRed;
                pillFill = IsDarkMode ? Color.FromArgb(78, 22, 32) : Color.FromArgb(254, 226, 226);
                textCol = IsDarkMode ? Color.FromArgb(252, 165, 165) : Color.FromArgb(153, 27, 27);
            }
            else if (status.Contains("Low", StringComparison.OrdinalIgnoreCase))
            {
                accent = WarningAmber;
                pillFill = IsDarkMode ? Color.FromArgb(78, 48, 16) : Color.FromArgb(254, 243, 199);
                textCol = IsDarkMode ? Color.FromArgb(253, 224, 71) : Color.FromArgb(146, 64, 14);
            }

            int pillW = Math.Min(e.CellBounds.Width - 12, 102);
            int pillH = 24;
            Rectangle pillRect = new Rectangle(
                e.CellBounds.X + (e.CellBounds.Width - pillW) / 2,
                e.CellBounds.Y + (e.CellBounds.Height - pillH) / 2,
                Math.Max(20, pillW),
                pillH);

            e.Graphics!.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = CreateRoundedPath(pillRect, 12))
            using (SolidBrush fill = new SolidBrush(pillFill))
            using (Pen border = new Pen(Color.FromArgb(140, accent), 1f))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }

            using (SolidBrush dot = new SolidBrush(accent))
            {
                e.Graphics.FillEllipse(dot, pillRect.X + 9, pillRect.Y + 9, 6, 6);
            }

            Rectangle textRect = new Rectangle(pillRect.X + 16, pillRect.Y, pillRect.Width - 18, pillRect.Height);
            TextRenderer.DrawText(
                e.Graphics,
                status,
                FontSmall,
                textRect,
                textCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // Preserve bottom gridline
            using (Pen gridPen = new Pen(IsDarkMode ? Color.FromArgb(24, 42, 76) : Color.FromArgb(234, 238, 245)))
            {
                e.Graphics.DrawLine(gridPen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
            }

            e.Handled = true;
        }

        /// <summary>
        /// Custom-paints WinForms ComboBox borders, dropdown arrow button, and dropdown list items
        /// so no bright-white native Win32 arrow box or stark white border clashes with Dark Mode.
        /// </summary>
        private sealed class ThemedComboBoxPainter : NativeWindow
        {
            private const int WM_PAINT = 0x000F;
            private readonly ComboBox _cbo;
            private bool _isHovered;

            public ThemedComboBoxPainter(ComboBox cbo)
            {
                _cbo = cbo;
                _cbo.DrawItem += OnDrawItem;
                _cbo.HandleCreated += OnHandleCreated;
                _cbo.HandleDestroyed += OnHandleDestroyed;
                _cbo.Disposed += OnDisposed;
                _cbo.MouseEnter += OnMouseEnter;
                _cbo.MouseLeave += OnMouseLeave;
                _cbo.GotFocus += OnStateChanged;
                _cbo.LostFocus += OnStateChanged;
                _cbo.DropDown += OnStateChanged;
                _cbo.DropDownClosed += OnStateChanged;

                if (_cbo.IsHandleCreated)
                {
                    AssignHandle(_cbo.Handle);
                }
            }

            private void OnHandleCreated(object? sender, EventArgs e)
            {
                if (_cbo.IsHandleCreated && Handle == IntPtr.Zero)
                {
                    AssignHandle(_cbo.Handle);
                }
            }

            private void OnHandleDestroyed(object? sender, EventArgs e)
            {
                if (Handle != IntPtr.Zero)
                {
                    ReleaseHandle();
                }
            }

            private void OnDisposed(object? sender, EventArgs e)
            {
                _cbo.DrawItem -= OnDrawItem;
                _cbo.HandleCreated -= OnHandleCreated;
                _cbo.HandleDestroyed -= OnHandleDestroyed;
                _cbo.Disposed -= OnDisposed;
                _cbo.MouseEnter -= OnMouseEnter;
                _cbo.MouseLeave -= OnMouseLeave;
                _cbo.GotFocus -= OnStateChanged;
                _cbo.LostFocus -= OnStateChanged;
                _cbo.DropDown -= OnStateChanged;
                _cbo.DropDownClosed -= OnStateChanged;
                if (Handle != IntPtr.Zero)
                {
                    ReleaseHandle();
                }
            }

            private void OnMouseEnter(object? sender, EventArgs e)
            {
                _isHovered = true;
                _cbo.Invalidate();
            }

            private void OnMouseLeave(object? sender, EventArgs e)
            {
                _isHovered = false;
                _cbo.Invalidate();
            }

            private void OnStateChanged(object? sender, EventArgs e)
            {
                _cbo.Invalidate();
            }

            private void OnDrawItem(object? sender, DrawItemEventArgs e)
            {
                if (e.Bounds.Width <= 0 || e.Bounds.Height <= 0) return;

                bool isEditBox = e.State.HasFlag(DrawItemState.ComboBoxEdit);
                bool isSelected = !isEditBox && e.State.HasFlag(DrawItemState.Selected);

                Color bg = isSelected
                    ? (IsDarkMode ? Color.FromArgb(30, 58, 110) : Color.FromArgb(219, 234, 254))
                    : InputSurface;
                Color fg = isSelected
                    ? (IsDarkMode ? Color.White : Color.FromArgb(23, 37, 84))
                    : (_cbo.Enabled ? TextPrimary : TextMuted);

                using (SolidBrush bgBrush = new SolidBrush(bg))
                {
                    e.Graphics.FillRectangle(bgBrush, e.Bounds);
                }

                string text = string.Empty;
                if (e.Index >= 0 && e.Index < _cbo.Items.Count)
                {
                    text = _cbo.GetItemText(_cbo.Items[e.Index]) ?? string.Empty;
                }
                else if (isEditBox)
                {
                    text = _cbo.Text;
                }

                Rectangle textRect = new Rectangle(
                    e.Bounds.X + 6,
                    e.Bounds.Y,
                    Math.Max(1, e.Bounds.Width - 10),
                    e.Bounds.Height);

                TextRenderer.DrawText(
                    e.Graphics,
                    text,
                    _cbo.Font,
                    textRect,
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);

                if (m.Msg == WM_PAINT && Handle != IntPtr.Zero && _cbo.Width > 4 && _cbo.Height > 4)
                {
                    using Graphics g = Graphics.FromHwnd(Handle);
                    PaintChrome(g);
                }
                else if (m.Msg == 0x0318 && m.WParam != IntPtr.Zero && _cbo.Width > 4 && _cbo.Height > 4)
                {
                    using Graphics g = Graphics.FromHdc(m.WParam);
                    PaintChrome(g);
                }
            }

            private void PaintChrome(Graphics g)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;

                    int w = _cbo.Width;
                    int h = _cbo.Height;
                    bool isActive = _cbo.Focused || _cbo.DroppedDown;

                    Color bg = InputSurface;
                    Color buttonBg = isActive
                        ? BlendColor(bg, ElectricBlue, IsDarkMode ? 0.16f : 0.10f)
                        : (_isHovered ? BlendColor(bg, ElectricBlue, IsDarkMode ? 0.10f : 0.06f) : bg);
                    Color border = isActive
                        ? ElectricBlue
                        : (_isHovered
                            ? (IsDarkMode ? Color.FromArgb(68, 92, 130) : Color.FromArgb(148, 163, 184))
                            : (IsDarkMode ? Color.FromArgb(45, 58, 82) : Color.FromArgb(203, 213, 225)));
                    Color arrowColor = isActive ? ElectricBlue : TextSecondary;

                    int buttonWidth = Math.Max(18, SystemInformation.HorizontalScrollBarArrowWidth + 2);
                    Rectangle buttonRect = new Rectangle(w - buttonWidth - 1, 1, buttonWidth, h - 2);

                    // Erase native white inner halo around the text area
                    using (Pen innerMask = new Pen(bg, 2f))
                    {
                        g.DrawRectangle(innerMask, 1, 1, w - 3, h - 3);
                    }

                    // Overpaint the bright-white native dropdown arrow button with matching dark/light surface
                    using (SolidBrush btnBrush = new SolidBrush(buttonBg))
                    {
                        g.FillRectangle(btnBrush, buttonRect);
                    }

                    // Crisp anti-aliased chevron arrow centered inside the dropdown button
                    float cx = buttonRect.X + buttonRect.Width / 2f;
                    float cy = buttonRect.Y + buttonRect.Height / 2f;
                    using (Pen arrowPen = new Pen(arrowColor, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        g.DrawLines(arrowPen, new[]
                        {
                            new PointF(cx - 3.6f, cy - 1.5f),
                            new PointF(cx, cy + 2.1f),
                            new PointF(cx + 3.6f, cy - 1.5f)
                        });
                    }

                    // Clean 1px themed outer border
                    using (Pen borderPen = new Pen(border, 1f))
                    {
                        g.DrawRectangle(borderPen, 0, 0, w - 1, h - 1);
                    }
            }
        }

        /// <summary>
        /// Custom-paints the native Win32 Up/Down spinner buttons and outer border of NumericUpDown
        /// so they match both Dark Mode and Light Mode cleanly with zero white glare.
        /// </summary>
        private sealed class ThemedNumericUpDownPainter : NativeWindow
        {
            private const int WM_PAINT = 0x000F;
            private const int WM_NCPAINT = 0x0085;
            private const int WM_PRINTCLIENT = 0x0318;

            private readonly NumericUpDown _num;
            private readonly SpinnerChildPainter _spinnerPainter;

            public ThemedNumericUpDownPainter(NumericUpDown num)
            {
                _num = num;
                _spinnerPainter = new SpinnerChildPainter(num);

                _num.HandleCreated += (s, e) => AttachHandles();
                _num.HandleDestroyed += (s, e) => DetachHandles();
                _num.GotFocus += (s, e) => _num.Invalidate(true);
                _num.LostFocus += (s, e) => _num.Invalidate(true);
                _num.Enter += (s, e) => _num.Invalidate(true);
                _num.Leave += (s, e) => _num.Invalidate(true);

                if (_num.IsHandleCreated)
                {
                    AttachHandles();
                }
            }

            private void AttachHandles()
            {
                if (Handle == IntPtr.Zero && _num.IsHandleCreated)
                {
                    AssignHandle(_num.Handle);
                }
                _spinnerPainter.TryAttach();
            }

            private void DetachHandles()
            {
                _spinnerPainter.Detach();
                if (Handle != IntPtr.Zero)
                {
                    ReleaseHandle();
                }
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);

                if ((m.Msg == WM_PAINT || m.Msg == WM_NCPAINT) && Handle != IntPtr.Zero && _num.Width > 4 && _num.Height > 4)
                {
                    using Graphics g = Graphics.FromHwnd(Handle);
                    PaintOuterBorder(g);
                }
                else if (m.Msg == WM_PRINTCLIENT && m.WParam != IntPtr.Zero && _num.Width > 4 && _num.Height > 4)
                {
                    using Graphics g = Graphics.FromHdc(m.WParam);
                    PaintOuterBorder(g);
                }
            }

            private void PaintOuterBorder(Graphics g)
            {
                int w = _num.Width;
                int h = _num.Height;
                bool active = _num.ContainsFocus;

                Color bg = InputSurface;
                Color border = active
                    ? ElectricBlue
                    : (IsDarkMode ? Color.FromArgb(45, 58, 82) : Color.FromArgb(203, 213, 225));

                using (Pen innerMask = new Pen(bg, 2f))
                {
                    g.DrawRectangle(innerMask, 1, 1, w - 3, h - 3);
                }
                using (Pen borderPen = new Pen(border, 1f))
                {
                    g.DrawRectangle(borderPen, 0, 0, w - 1, h - 1);
                }
            }

            private sealed class SpinnerChildPainter : NativeWindow
            {
                private readonly NumericUpDown _owner;
                private Control? _spinner;
                private bool _hovered;

                public SpinnerChildPainter(NumericUpDown owner)
                {
                    _owner = owner;
                }

                public void TryAttach()
                {
                    if (_owner.Controls.Count == 0) return;
                    Control upDown = _owner.Controls[0];
                    if (_spinner != upDown)
                    {
                        Detach();
                        _spinner = upDown;
                        _spinner.HandleCreated += (s, e) => AssignIfReady();
                        _spinner.HandleDestroyed += (s, e) => { if (Handle != IntPtr.Zero) ReleaseHandle(); };
                        _spinner.MouseEnter += (s, e) => { _hovered = true; _spinner.Invalidate(); };
                        _spinner.MouseLeave += (s, e) => { _hovered = false; _spinner.Invalidate(); };
                    }
                    AssignIfReady();
                }

                private void AssignIfReady()
                {
                    if (_spinner != null && _spinner.IsHandleCreated && Handle == IntPtr.Zero)
                    {
                        AssignHandle(_spinner.Handle);
                    }
                }

                public void Detach()
                {
                    if (Handle != IntPtr.Zero)
                    {
                        ReleaseHandle();
                    }
                }

                protected override void WndProc(ref Message m)
                {
                    base.WndProc(ref m);

                    if (_spinner == null || _spinner.Width < 6 || _spinner.Height < 8) return;

                    if (m.Msg == WM_PAINT && Handle != IntPtr.Zero)
                    {
                        using Graphics g = Graphics.FromHwnd(Handle);
                        PaintSpinner(g, _spinner.Width, _spinner.Height);
                    }
                    else if (m.Msg == WM_PRINTCLIENT && m.WParam != IntPtr.Zero)
                    {
                        using Graphics g = Graphics.FromHdc(m.WParam);
                        PaintSpinner(g, _spinner.Width, _spinner.Height);
                    }
                }

                private void PaintSpinner(Graphics g, int w, int h)
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;

                    Color baseBg = IsDarkMode ? Color.FromArgb(26, 36, 56) : Color.FromArgb(241, 245, 249);
                    Color fillBg = _hovered
                        ? BlendColor(baseBg, ElectricBlue, IsDarkMode ? 0.16f : 0.10f)
                        : baseBg;
                    Color divider = IsDarkMode ? Color.FromArgb(45, 58, 82) : Color.FromArgb(203, 213, 225);
                    Color arrowCol = _hovered ? ElectricBlue : TextSecondary;

                    using (SolidBrush bg = new SolidBrush(fillBg))
                    {
                        g.FillRectangle(bg, 0, 0, w, h);
                    }

                    int midY = h / 2;
                    using (Pen divPen = new Pen(divider, 1f))
                    {
                        g.DrawLine(divPen, 0, 0, 0, h);
                        g.DrawLine(divPen, 1, midY, w - 1, midY);
                    }

                    float cx = w / 2f;
                    float upCy = midY / 2f;
                    float dnCy = midY + (h - midY) / 2f;

                    using (Pen arrowPen = new Pen(arrowCol, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        // Up chevron
                        g.DrawLines(arrowPen, new[]
                        {
                            new PointF(cx - 3.0f, upCy + 1.4f),
                            new PointF(cx, upCy - 1.6f),
                            new PointF(cx + 3.0f, upCy + 1.4f)
                        });

                        // Down chevron
                        g.DrawLines(arrowPen, new[]
                        {
                            new PointF(cx - 3.0f, dnCy - 1.4f),
                            new PointF(cx, dnCy + 1.6f),
                            new PointF(cx + 3.0f, dnCy - 1.4f)
                        });
                    }
                }
            }
        }

        /// <summary>
        /// Custom-paints the native Win32 DateTimePicker surface, checkbox, text, border, and calendar dropdown button
        /// so it integrates seamlessly with both Dark Mode and Light Mode.
        /// </summary>
        private sealed class ThemedDateTimePickerPainter : NativeWindow
        {
            private const int WM_PAINT = 0x000F;
            private const int WM_PRINTCLIENT = 0x0318;

            private readonly DateTimePicker _dtp;
            private bool _isHovered;

            public ThemedDateTimePickerPainter(DateTimePicker dtp)
            {
                _dtp = dtp;

                _dtp.HandleCreated += (s, e) => Attach();
                _dtp.HandleDestroyed += (s, e) => Detach();
                _dtp.MouseEnter += (s, e) => { _isHovered = true; _dtp.Invalidate(); };
                _dtp.MouseLeave += (s, e) => { _isHovered = false; _dtp.Invalidate(); };
                _dtp.GotFocus += (s, e) => _dtp.Invalidate();
                _dtp.LostFocus += (s, e) => _dtp.Invalidate();
                _dtp.ValueChanged += (s, e) => _dtp.Invalidate();
                _dtp.CloseUp += (s, e) => _dtp.Invalidate();

                if (_dtp.IsHandleCreated)
                {
                    Attach();
                }
            }

            private void Attach()
            {
                if (Handle == IntPtr.Zero && _dtp.IsHandleCreated)
                {
                    AssignHandle(_dtp.Handle);
                }
            }

            private void Detach()
            {
                if (Handle != IntPtr.Zero)
                {
                    ReleaseHandle();
                }
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);

                if (_dtp.Width <= 4 || _dtp.Height <= 4) return;

                if (m.Msg == WM_PAINT && Handle != IntPtr.Zero)
                {
                    using Graphics g = Graphics.FromHwnd(Handle);
                    PaintDatePicker(g);
                }
                else if (m.Msg == WM_PRINTCLIENT && m.WParam != IntPtr.Zero)
                {
                    using Graphics g = Graphics.FromHdc(m.WParam);
                    PaintDatePicker(g);
                }
            }

            private void PaintDatePicker(Graphics g)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                int w = _dtp.Width;
                int h = _dtp.Height;
                bool active = _dtp.Focused;

                Color bg = InputSurface;
                Color btnBase = IsDarkMode ? Color.FromArgb(26, 36, 56) : Color.FromArgb(241, 245, 249);
                Color btnBg = active || _isHovered
                    ? BlendColor(btnBase, ElectricBlue, IsDarkMode ? 0.16f : 0.10f)
                    : btnBase;
                Color border = active
                    ? ElectricBlue
                    : (_isHovered
                        ? (IsDarkMode ? Color.FromArgb(68, 92, 130) : Color.FromArgb(148, 163, 184))
                        : (IsDarkMode ? Color.FromArgb(45, 58, 82) : Color.FromArgb(203, 213, 225)));
                Color iconCol = active || _isHovered ? ElectricBlue : TextSecondary;

                using (SolidBrush fill = new SolidBrush(bg))
                {
                    g.FillRectangle(fill, 0, 0, w, h);
                }

                int textLeft = 7;
                if (_dtp.ShowCheckBox)
                {
                    int boxSize = 13;
                    int boxY = (h - boxSize) / 2;
                    Rectangle boxRect = new Rectangle(6, boxY, boxSize, boxSize);
                    if (_dtp.Checked)
                    {
                        using (GraphicsPath bp = CreateRoundedPath(boxRect, 3))
                        using (SolidBrush cbFill = new SolidBrush(ElectricBlue))
                        {
                            g.FillPath(cbFill, bp);
                        }
                        using (Pen ckPen = new Pen(Color.White, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                        {
                            g.DrawLines(ckPen, new[]
                            {
                                new PointF(boxRect.X + 3f, boxRect.Y + 6.8f),
                                new PointF(boxRect.X + 5.6f, boxRect.Y + 9.4f),
                                new PointF(boxRect.X + 10.2f, boxRect.Y + 3.8f)
                            });
                        }
                    }
                    else
                    {
                        using (GraphicsPath bp = CreateRoundedPath(boxRect, 3))
                        using (Pen cbPen = new Pen(border, 1.2f))
                        {
                            g.DrawPath(cbPen, bp);
                        }
                    }
                    textLeft = 24;
                }

                int buttonW = 24;
                Rectangle btnRect = new Rectangle(w - buttonW - 1, 1, buttonW, h - 2);
                using (SolidBrush bBrush = new SolidBrush(btnBg))
                {
                    g.FillRectangle(bBrush, btnRect);
                }
                using (Pen divPen = new Pen(IsDarkMode ? Color.FromArgb(45, 58, 82) : Color.FromArgb(203, 213, 225), 1f))
                {
                    g.DrawLine(divPen, btnRect.X, 1, btnRect.X, h - 2);
                }

                // Draw crisp calendar glyph + subtle chevron inside the button
                float cx = btnRect.X + btnRect.Width / 2f;
                float cy = btnRect.Y + btnRect.Height / 2f;
                using (Pen calPen = new Pen(iconCol, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawRectangle(calPen, cx - 5.5f, cy - 4.2f, 11f, 9.2f);
                    g.DrawLine(calPen, cx - 5.5f, cy - 1.2f, cx + 5.5f, cy - 1.2f);
                    g.DrawLine(calPen, cx - 2.8f, cy - 6.0f, cx - 2.8f, cy - 3.6f);
                    g.DrawLine(calPen, cx + 2.8f, cy - 6.0f, cx + 2.8f, cy - 3.6f);
                }

                bool muted = !_dtp.Enabled || (_dtp.ShowCheckBox && !_dtp.Checked);
                Color fg = muted ? TextMuted : TextPrimary;
                Rectangle textRect = new Rectangle(textLeft, 0, Math.Max(10, btnRect.X - textLeft - 4), h);
                TextRenderer.DrawText(
                    g,
                    _dtp.Text,
                    _dtp.Font,
                    textRect,
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                using (Pen borderPen = new Pen(border, 1f))
                {
                    g.DrawRectangle(borderPen, 0, 0, w - 1, h - 1);
                }
            }
        }
    }
}
