using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Models;
using InventoryManagementSystem.Security;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    /// <summary>
    /// Main Application Window matching the dark navy & electric-blue glass reference layout.
    /// Includes custom frameless dark title bar (draggable with Min/Max/Close), MenuStrip,
    /// left sidebar with 3D cube logo and Dark Mode toggle, and live bottom status bar.
    /// </summary>
    public class MainForm : Form
    {
        // Win32 native drag for custom frameless title bar
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;
        private const int WM_SETREDRAW = 0x000B;

        private readonly StockTransactionRepository _txRepo = new StockTransactionRepository();

        private Panel _titleBarPanel = null!;
        private Label _lblAppTitle = null!;
        private Button _btnWinMin = null!;
        private Button _btnWinMax = null!;
        private Button _btnWinClose = null!;
        private MenuStrip _mainMenuStrip = null!;
        private Panel _sidebarPanel = null!;
        private Panel _darkModePanel = null!;
        private Label _lblBrandName = null!;
        private Label _lblBrandSub = null!;
        private Label _lblDarkMode = null!;
        private SidebarEdgeToggleButton _btnToggleSidebar = null!;
        private GradientButton _btnCommandTrigger = null!;
        private GradientButton _btnLogout = null!;
        private GradientButton _btnThemeCompact = null!;
        private readonly List<Label> _sidebarSectionHeaders = new List<Label>();
        private readonly List<int> _collapsedDividerYs = new List<int>();
        private readonly ToolTip _sidebarToolTip = new ToolTip { InitialDelay = 220, ReshowDelay = 100 };
        private Panel _contentHostPanel = null!;

        private const int SidebarExpandedWidth = 228;
        private const int SidebarCollapsedWidth = 64;
        private bool _isSidebarCollapsed = false;
        private readonly System.Windows.Forms.Timer _sidebarSlideTimer = new System.Windows.Forms.Timer { Interval = 16 };
        private int _slideStartW;
        private int _slideTargetW;
        private float _slideStep = 1f;
        private bool _slideSwitchedMidway = false;

        private ToggleSwitch _tglDarkMode = null!;

        private GradientButton _btnNavDashboard = null!;
        private GradientButton _btnNavProducts = null!;
        private GradientButton _btnNavCategories = null!;
        private GradientButton _btnNavSuppliers = null!;
        private GradientButton _btnNavStock = null!;
        private GradientButton _btnNavStockIn = null!;
        private GradientButton _btnNavStockOut = null!;
        private GradientButton _btnNavTxHistory = null!;
        private GradientButton _btnNavReports = null!;
        private GradientButton _btnNavActivity = null!;
        private GradientButton _btnNavUsers = null!;
        private GradientButton _btnNavSettings = null!;
        private GradientButton _btnNavProfile = null!;
        private readonly List<GradientButton> _navButtons = new List<GradientButton>();
        private GradientButton? _activeNavButton;
        private float _navIndicatorY = -1f;
        private float _navIndicatorTargetY = -1f;
        private readonly System.Windows.Forms.Timer _navAnimTimer = new System.Windows.Forms.Timer { Interval = 16 };

        private DashboardView _dashboardView = null!;
        private ProductsForm _productsForm = null!;
        private CategoriesForm _categoriesForm = null!;
        private SuppliersForm _suppliersForm = null!;
        private StockTransactionForm _stockTransactionForm = null!;
        private TransactionHistoryForm _transactionHistoryForm = null!;
        private LowStockForm _lowStockForm = null!;
        private ReportsForm _reportsForm = null!;
        private ActivityHistoryForm _activityHistoryForm = null!;
        private UserManagementForm _userManagementForm = null!;
        private SettingsForm _settingsForm = null!;
        private UserProfileForm _userProfileForm = null!;

        private readonly UserActivityMessageFilter _activityFilter = new UserActivityMessageFilter();
        private readonly System.Windows.Forms.Timer _idleWatchdogTimer = new System.Windows.Forms.Timer { Interval = 5000 };

        public bool LoggedOut { get; private set; } = false;

        public MainForm(string dbStatusMessage)
        {
            SessionManager.RequireAuthenticated("access the main application");
            _ = dbStatusMessage;

            Text = "Inventory and Stock Management System";
            UITheme.ApplyWindowIcon(this);
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(1380, 820);
            MinimumSize = new Size(1180, 720);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UITheme.CanvasBg;
            Font = UITheme.FontRegular;
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);

            InitializeTitleBar();
            InitializeMenuStrip();
            InitializeShellLayout();
            InitializeViews();

            _idleWatchdogTimer.Tick += IdleWatchdogTimer_Tick;
            _navAnimTimer.Tick += NavAnimTimer_Tick;
            _sidebarSlideTimer.Tick += SidebarSlideTimer_Tick;
            Load += MainForm_Load;
            FormClosing += MainForm_FormClosing;
            FormClosed += MainForm_FormClosed;
        }

        // Allow resizing the frameless window from edges
        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                Point pos = PointToClient(Cursor.Position);
                int grip = 6;
                if (pos.X <= grip && pos.Y <= grip) m.Result = (IntPtr)HTTOPLEFT;
                else if (pos.X >= Width - grip && pos.Y <= grip) m.Result = (IntPtr)HTTOPRIGHT;
                else if (pos.X <= grip && pos.Y >= Height - grip) m.Result = (IntPtr)HTBOTTOMLEFT;
                else if (pos.X >= Width - grip && pos.Y >= Height - grip) m.Result = (IntPtr)HTBOTTOMRIGHT;
                else if (pos.X <= grip) m.Result = (IntPtr)HTLEFT;
                else if (pos.X >= Width - grip) m.Result = (IntPtr)HTRIGHT;
                else if (pos.Y <= grip) m.Result = (IntPtr)HTTOP;
                else if (pos.Y >= Height - grip) m.Result = (IntPtr)HTBOTTOM;
                return;
            }
            base.WndProc(ref m);
        }

        private void InitializeTitleBar()
        {
            _titleBarPanel = new Panel
            {
                Name = "TitleBarPanel",
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = UITheme.TopBarBg
            };
            _titleBarPanel.MouseDown += TitleBar_MouseDown;
            _titleBarPanel.DoubleClick += (s, e) => ToggleMaximize();
            _titleBarPanel.Paint += (s, e) =>
            {
                UITheme.DrawIsometricCube(e.Graphics, new RectangleF(10, 7, 22, 22), glowing: false);
                using (Pen border = new Pen(UITheme.BorderSubtle, 1))
                {
                    e.Graphics.DrawLine(border, 0, _titleBarPanel.Height - 1, _titleBarPanel.Width, _titleBarPanel.Height - 1);
                }
            };

            string roleBadge = SessionManager.CurrentUser != null
                ? $"  •  {SessionManager.CurrentUser.FullName} ({SessionManager.CurrentUser.Role})"
                : string.Empty;

            _lblAppTitle = new Label
            {
                Text = "Inventory and Stock Management System" + roleBadge,
                Font = new Font("Segoe UI Semibold", 9.25F, FontStyle.Regular),
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(38, 9),
                AutoSize = true
            };
            _lblAppTitle.MouseDown += TitleBar_MouseDown;

            _btnWinClose = CreateWindowButton("✕", Color.FromArgb(220, 38, 38));
            _btnWinClose.Click += (s, e) => Close();

            _btnWinMax = CreateWindowButton("☐", Color.FromArgb(30, 58, 110));
            _btnWinMax.Click += (s, e) => ToggleMaximize();

            _btnWinMin = CreateWindowButton("—", Color.FromArgb(30, 58, 110));
            _btnWinMin.Click += (s, e) => WindowState = FormWindowState.Minimized;

            _titleBarPanel.Controls.Add(_lblAppTitle);
            _titleBarPanel.Controls.Add(_btnWinMin);
            _titleBarPanel.Controls.Add(_btnWinMax);
            _titleBarPanel.Controls.Add(_btnWinClose);
        }

        private Button CreateWindowButton(string glyph, Color hoverBg)
        {
            var btn = new Button
            {
                Text = glyph,
                Dock = DockStyle.Right,
                Width = 44,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(203, 213, 225),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = hoverBg;
            btn.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(hoverBg, 0.1f);
            return btn;
        }

        private void TitleBar_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal
                : FormWindowState.Maximized;
        }

        private void InitializeMenuStrip()
        {
            _mainMenuStrip = new MenuStrip
            {
                BackColor = UITheme.TopBarBg,
                ForeColor = Color.FromArgb(191, 219, 254),
                Font = UITheme.FontSmall,
                Padding = new Padding(10, 2, 10, 2),
                Dock = DockStyle.Top,
                Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable())
            };

            var mnuFile = CreateTopMenu("&File");
            mnuFile.DropDownItems.Add(CreateSubMenu("&Quick Command Palette", (s, e) => OpenCommandPalette(), Keys.Control | Keys.K));
            mnuFile.DropDownItems.Add(CreateSubMenu("&Toggle Sidebar", (s, e) => ToggleSidebar(), Keys.Control | Keys.B));
            mnuFile.DropDownItems.Add(CreateSubMenu("&Refresh View", (s, e) => RefreshActiveView(), Keys.F5));
            mnuFile.DropDownItems.Add(CreateSubMenu("My &Profile", (s, e) => OpenProfileView()));
            mnuFile.DropDownItems.Add(new ToolStripSeparator());
            mnuFile.DropDownItems.Add(CreateSubMenu("&Lock / Sign Out Session", (s, e) => PerformLogout(), Keys.Control | Keys.L));
            mnuFile.DropDownItems.Add(CreateSubMenu("E&xit", (s, e) => Close(), Keys.Alt | Keys.F4));

            var mnuInventory = CreateTopMenu("&Inventory");
            mnuInventory.DropDownItems.Add(CreateSubMenu("&Dashboard", (s, e) => _btnNavDashboard.PerformClick()));
            mnuInventory.DropDownItems.Add(CreateSubMenu("&Products", (s, e) => _btnNavProducts.PerformClick()));
            if (SessionManager.IsAdmin)
            {
                mnuInventory.DropDownItems.Add(CreateSubMenu("&Categories", (s, e) => _btnNavCategories.PerformClick()));
                mnuInventory.DropDownItems.Add(CreateSubMenu("&Suppliers", (s, e) => _btnNavSuppliers.PerformClick()));
            }
            mnuInventory.DropDownItems.Add(new ToolStripSeparator());
            mnuInventory.DropDownItems.Add(CreateSubMenu("Stock &In", (s, e) => OpenStockView("IN", 0)));
            mnuInventory.DropDownItems.Add(CreateSubMenu("Stock &Out", (s, e) => OpenStockView("OUT", 0)));
            mnuInventory.DropDownItems.Add(CreateSubMenu("&Low Stock Alerts", (s, e) => OpenLowStockView()));

            var mnuReports = CreateTopMenu("&Reports");
            mnuReports.DropDownItems.Add(CreateSubMenu("Inventory &Reports & CSV Export", (s, e) => _btnNavReports.PerformClick()));
            if (SessionManager.IsAdmin)
            {
                mnuReports.DropDownItems.Add(CreateSubMenu("&Activity History", (s, e) => _btnNavActivity.PerformClick()));
                mnuReports.DropDownItems.Add(new ToolStripSeparator());
                mnuReports.DropDownItems.Add(CreateSubMenu("&User Management", (s, e) => _btnNavUsers.PerformClick()));
                mnuReports.DropDownItems.Add(CreateSubMenu("&Settings / Backup & Restore", (s, e) => _btnNavSettings.PerformClick()));
            }

            var mnuHelp = CreateTopMenu("&Help");
            mnuHelp.DropDownItems.Add(CreateSubMenu("&About Inventory Pro", (s, e) => ShowAboutDialog()));

            _mainMenuStrip.Items.AddRange(new ToolStripItem[] { mnuFile, mnuInventory, mnuReports, mnuHelp });
            MainMenuStrip = _mainMenuStrip;
        }

        private static ToolStripMenuItem CreateTopMenu(string text) => new ToolStripMenuItem(text) { ForeColor = Color.FromArgb(191, 219, 254) };

        private static ToolStripMenuItem CreateSubMenu(string text, EventHandler onClick, Keys shortcut = Keys.None)
        {
            var item = new ToolStripMenuItem(text, null, onClick) { ForeColor = Color.White };
            if (shortcut != Keys.None) item.ShortcutKeys = shortcut;
            return item;
        }

        private void InitializeShellLayout()
        {
            // Left Sidebar matching the reference screenshot
            _sidebarPanel = new Panel
            {
                Name = "SidebarPanel",
                Dock = DockStyle.Left,
                Width = SidebarExpandedWidth,
                BackColor = UITheme.SidebarBg
            };
            typeof(Panel).InvokeMember(
                "DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.SetProperty,
                null,
                _sidebarPanel,
                new object[] { true });
            _sidebarPanel.Paint += (s, e) =>
            {
                if (_sidebarPanel.ClientRectangle.Width <= 0 || _sidebarPanel.ClientRectangle.Height <= 0) return;
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color topCol = UITheme.IsDarkMode ? Color.FromArgb(14, 19, 29) : Color.White;
                Color botCol = UITheme.IsDarkMode ? Color.FromArgb(10, 14, 22) : Color.FromArgb(248, 250, 252);
                using (LinearGradientBrush sbBg = new LinearGradientBrush(
                    _sidebarPanel.ClientRectangle,
                    topCol,
                    botCol,
                    90f))
                {
                    g.FillRectangle(sbBg, _sidebarPanel.ClientRectangle);
                }

                // Sliding active indicator rail along left edge of sidebar
                if (_navIndicatorY > 0f)
                {
                    RectangleF pillRect = new RectangleF(4f, _navIndicatorY + 6f, 3.5f, 20f);
                    using (SolidBrush pill = new SolidBrush(UITheme.ElectricBlue))
                    {
                        g.FillRectangle(pill, pillRect);
                    }
                }

                // Subtle 1px hairline border separating sidebar from workspace
                using (Pen rightEdge = new Pen(UITheme.BorderSubtle, 1f))
                {
                    g.DrawLine(rightEdge, _sidebarPanel.Width - 1, 0, _sidebarPanel.Width - 1, _sidebarPanel.Height);
                }

                // 3D Isometric Cube Brand Logo (auto-centers cleanly in both Expanded & Collapsed modes)
                float cubeSize = _isSidebarCollapsed ? 32f : 44f;
                float cubeX = (_sidebarPanel.Width - cubeSize) / 2f;
                float cubeY = _isSidebarCollapsed ? 14f : 10f;
                UITheme.DrawIsometricCube(g, new RectangleF(cubeX, cubeY, cubeSize, cubeSize), glowing: false);

                // Subtle divider line separating brand header from grouped navigation
                int divY = _isSidebarCollapsed ? 88 : 114;
                int padX = _isSidebarCollapsed ? 14 : 16;
                using (Pen div = new Pen(UITheme.BorderSubtle, 1f))
                {
                    g.DrawLine(div, padX, divY, _sidebarPanel.Width - padX, divY);
                    if (_isSidebarCollapsed)
                    {
                        foreach (int sepY in _collapsedDividerYs)
                        {
                            g.DrawLine(div, 16, sepY, _sidebarPanel.Width - 16, sepY);
                        }
                    }
                }
            };

            _lblBrandName = new Label
            {
                Text = "Inventory Pro",
                UseMnemonic = false,
                Font = UITheme.FontBrandTitle,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(26, 58),
                Size = new Size(160, 28)
            };

            _lblBrandSub = new Label
            {
                Text = SessionManager.IsAdmin ? "ADMINISTRATOR" : "INVENTORY STAFF",
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold),
                ForeColor = SessionManager.IsAdmin ? Color.FromArgb(59, 130, 246) : Color.FromArgb(16, 185, 129),
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(10, 88),
                Size = new Size(208, 18)
            };

            _sidebarPanel.Controls.Add(_lblBrandName);
            _sidebarPanel.Controls.Add(_lblBrandSub);

            // Quick Command Palette trigger button (Ctrl+K)
            _btnCommandTrigger = new GradientButton
            {
                Text = "Search...            Ctrl+K",
                IconKind = "SEARCH",
                IsOutline = true,
                Location = new Point(14, 122),
                Size = new Size(200, 30),
                CornerRadius = 7,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0),
                Font = UITheme.FontSmall
            };
            _btnCommandTrigger.Click += (s, e) => OpenCommandPalette();
            _sidebarToolTip.SetToolTip(_btnCommandTrigger, "Quick Command Palette (Ctrl+K)");
            _sidebarPanel.Controls.Add(_btnCommandTrigger);

            // Grouped Navigation Sections tailored per role (zero truncated labels)
            bool isAdmin = SessionManager.IsAdmin;
            int navY = 158;

            AddSidebarSectionHeader("OPERATIONS", ref navY, visible: true);
            _btnNavDashboard  = CreateSidebarNavButton("Dashboard", "DASHBOARD", ref navY, visible: true);
            _btnNavProducts   = CreateSidebarNavButton("Products", "PRODUCTS", ref navY, visible: true);
            _btnNavCategories = CreateSidebarNavButton("Categories", "CATEGORIES", ref navY, visible: isAdmin);
            _btnNavSuppliers  = CreateSidebarNavButton("Suppliers", "SUPPLIERS", ref navY, visible: isAdmin);
            _btnNavStock      = CreateSidebarNavButton("Stock Control", "STOCK", ref navY, visible: isAdmin);
            _btnNavStockIn    = CreateSidebarNavButton("Stock In", "STOCKIN", ref navY, visible: !isAdmin);
            _btnNavStockOut   = CreateSidebarNavButton("Stock Out", "STOCKOUT", ref navY, visible: !isAdmin);

            AddSidebarSectionHeader("ANALYTICS", ref navY, visible: true);
            _btnNavTxHistory  = CreateSidebarNavButton("Transactions", "HISTORY", ref navY, visible: !isAdmin);
            _btnNavReports    = CreateSidebarNavButton("Reports", "REPORTS", ref navY, visible: true);
            _btnNavActivity   = CreateSidebarNavButton("Activity Log", "ACTIVITY", ref navY, visible: isAdmin);

            AddSidebarSectionHeader(isAdmin ? "SYSTEM" : "ACCOUNT", ref navY, visible: true);
            _btnNavUsers      = CreateSidebarNavButton("Users", "USERS", ref navY, visible: isAdmin);
            _btnNavSettings   = CreateSidebarNavButton("Settings", "SETTINGS", ref navY, visible: isAdmin);
            _btnNavProfile    = CreateSidebarNavButton("My Account", "PROFILE", ref navY, visible: !isAdmin);

            // Bottom Logout + Dark Mode Panel inside Sidebar
            _darkModePanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 104,
                BackColor = Color.Transparent,
                Padding = new Padding(14, 6, 14, 10)
            };
            _darkModePanel.Paint += (s, e) =>
            {
                if (_isSidebarCollapsed) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle box = new Rectangle(14, 52, Math.Max(20, _darkModePanel.Width - 28), 40);
                Color boxFill = UITheme.IsDarkMode ? Color.FromArgb(17, 24, 39) : Color.FromArgb(241, 245, 249);
                using (GraphicsPath p = UITheme.CreateRoundedPath(box, 10))
                using (SolidBrush fill = new SolidBrush(boxFill))
                using (Pen border = new Pen(UITheme.BorderSubtle, 1f))
                {
                    e.Graphics.FillPath(fill, p);
                    e.Graphics.DrawPath(border, p);
                }
            };

            _btnLogout = new GradientButton
            {
                Text = "Sign Out",
                IconKind = "LOGOUT",
                Location = new Point(14, 6),
                Size = new Size(200, 36),
                CornerRadius = 8,
                IsOutline = true,
                Font = UITheme.FontBold
            };
            _btnLogout.Click += (s, e) => PerformLogout();
            _sidebarToolTip.SetToolTip(_btnLogout, "Sign Out (Ctrl+L)");

            _btnThemeCompact = new GradientButton
            {
                IconKind = AppSettings.Current.DarkMode ? "SUN" : "MOON",
                IconOnly = true,
                IsSidebarItem = true,
                IsOutline = true,
                Location = new Point(12, 10),
                Size = new Size(40, 34),
                CornerRadius = 8,
                Visible = false
            };
            _btnThemeCompact.Click += (s, e) => _tglDarkMode.Checked = !_tglDarkMode.Checked;
            _sidebarToolTip.SetToolTip(_btnThemeCompact, "Toggle Dark / Light Mode");

            _lblDarkMode = new Label
            {
                Text = "Dark Mode",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = UITheme.TextPrimary,
                BackColor = UITheme.IsDarkMode ? Color.FromArgb(17, 24, 39) : Color.FromArgb(241, 245, 249),
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(26, 60),
                Size = new Size(118, 24)
            };

            _tglDarkMode = new ToggleSwitch
            {
                Checked = AppSettings.Current.DarkMode,
                Location = new Point(156, 61)
            };
            _sidebarToolTip.SetToolTip(_tglDarkMode, "Toggle Dark / Light Mode");
            _tglDarkMode.CheckedChanged += (s, e) =>
            {
                AppSettings.Current.DarkMode = _tglDarkMode.Checked;
                AppSettings.Save();
                ApplyThemeMode(_tglDarkMode.Checked);
            };

            _darkModePanel.Controls.Add(_btnThemeCompact);
            _darkModePanel.Controls.Add(_btnLogout);
            _darkModePanel.Controls.Add(_lblDarkMode);
            _darkModePanel.Controls.Add(_tglDarkMode);
            _sidebarPanel.Controls.Add(_darkModePanel);

            // Main Content Host Panel with ambient blue lighting
            _contentHostPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.CanvasBg
            };
            _contentHostPanel.Paint += (s, e) => UITheme.PaintAmbientBackground(e.Graphics, _contentHostPanel.ClientRectangle);

            Controls.Add(_contentHostPanel);
            Controls.Add(_sidebarPanel);
            Controls.Add(_mainMenuStrip);
            Controls.Add(_titleBarPanel);

            // Circular collapse/expand chevron button docked cleanly inside the sidebar's right edge
            _btnToggleSidebar = new SidebarEdgeToggleButton
            {
                Size = new Size(26, 26)
            };
            _btnToggleSidebar.Click += (s, e) => ToggleSidebar();
            _sidebarToolTip.SetToolTip(_btnToggleSidebar, "Collapse sidebar (Ctrl+B)");
            _sidebarPanel.Controls.Add(_btnToggleSidebar);
            _btnToggleSidebar.BringToFront();

            _sidebarPanel.SizeChanged += (s, e) => PositionEdgeToggleButton();
            PositionEdgeToggleButton();
        }

        private void PositionEdgeToggleButton()
        {
            if (_btnToggleSidebar == null || _sidebarPanel == null) return;
            if (_isSidebarCollapsed && _sidebarPanel.Width <= SidebarCollapsedWidth + 8)
            {
                _btnToggleSidebar.Location = new Point((_sidebarPanel.Width - _btnToggleSidebar.Width) / 2, 54);
            }
            else
            {
                _btnToggleSidebar.Location = new Point(Math.Max(19, _sidebarPanel.Width - _btnToggleSidebar.Width - 8), 59);
            }
            _btnToggleSidebar.BringToFront();
        }

        private void AddSidebarSectionHeader(string title, ref int y, bool visible = true)
        {
            if (!visible) return;

            y += 6;
            var lblSection = new Label
            {
                Text = title,
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 7.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(112, 142, 184),
                BackColor = Color.Transparent,
                Location = new Point(22, y),
                Size = new Size(172, 18)
            };
            _sidebarPanel.Controls.Add(lblSection);
            _sidebarSectionHeaders.Add(lblSection);
            y += 19;
        }

        private GradientButton CreateSidebarNavButton(string text, string iconKind, ref int y, bool visible = true)
        {
            var btn = new GradientButton
            {
                Text = text,
                IconKind = iconKind,
                IsSidebarItem = true,
                Location = new Point(14, y),
                Size = new Size(200, 32),
                CornerRadius = 8,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(16, 0, 0, 0),
                Font = UITheme.FontNavButton,
                IsOutline = true,
                GradientStart = Color.FromArgb(24, 33, 51),
                GradientEnd = Color.FromArgb(20, 29, 46),
                Visible = visible
            };

            _sidebarPanel.Controls.Add(btn);
            _navButtons.Add(btn);
            _sidebarToolTip.SetToolTip(btn, text);
            if (visible) y += 34;
            return btn;
        }

        private void InitializeViews()
        {
            _dashboardView = new DashboardView();
            _productsForm = new ProductsForm();
            _categoriesForm = new CategoriesForm();
            _suppliersForm = new SuppliersForm();
            _stockTransactionForm = new StockTransactionForm();
            _transactionHistoryForm = new TransactionHistoryForm();
            _lowStockForm = new LowStockForm();
            _reportsForm = new ReportsForm();
            _activityHistoryForm = new ActivityHistoryForm();
            _userManagementForm = new UserManagementForm();
            _settingsForm = new SettingsForm();
            _userProfileForm = new UserProfileForm();

            _btnNavDashboard.Click += (s, e) =>
            {
                NavigateTo(_btnNavDashboard, _dashboardView);
                _dashboardView.RefreshDashboard();
            };

            _btnNavProducts.Click += (s, e) =>
            {
                NavigateTo(_btnNavProducts, _productsForm);
                _productsForm.RefreshData();
            };

            _btnNavCategories.Click += (s, e) =>
            {
                if (!EnsureAdminAccess("manage categories")) return;
                NavigateTo(_btnNavCategories, _categoriesForm);
                _categoriesForm.RefreshData();
            };

            _btnNavSuppliers.Click += (s, e) =>
            {
                if (!EnsureAdminAccess("manage suppliers")) return;
                NavigateTo(_btnNavSuppliers, _suppliersForm);
                _suppliersForm.RefreshData();
            };

            _btnNavStock.Click += (s, e) => OpenStockView("IN", 0);
            _btnNavStockIn.Click += (s, e) => OpenStockView("IN", 0);
            _btnNavStockOut.Click += (s, e) => OpenStockView("OUT", 0);
            _btnNavTxHistory.Click += (s, e) =>
            {
                NavigateTo(_btnNavTxHistory, _transactionHistoryForm);
                _transactionHistoryForm.RefreshData();
            };

            _btnNavReports.Click += (s, e) =>
            {
                NavigateTo(_btnNavReports, _reportsForm);
                _reportsForm.RefreshData();
            };

            _btnNavActivity.Click += (s, e) =>
            {
                if (!EnsureAdminAccess("view activity history")) return;
                NavigateTo(_btnNavActivity, _activityHistoryForm);
                _activityHistoryForm.RefreshData();
            };

            _btnNavUsers.Click += (s, e) =>
            {
                if (!EnsureAdminAccess("manage user accounts")) return;
                NavigateTo(_btnNavUsers, _userManagementForm);
                _userManagementForm.RefreshData();
            };

            _btnNavSettings.Click += (s, e) =>
            {
                if (!EnsureAdminAccess("access backup and application settings")) return;
                NavigateTo(_btnNavSettings, _settingsForm);
                _settingsForm.RefreshData();
            };

            _btnNavProfile.Click += (s, e) =>
            {
                NavigateTo(_btnNavProfile, _userProfileForm);
                _userProfileForm.RefreshData();
            };

            // Wire Dashboard Quick Actions & Links to actual working features
            _dashboardView.NavigateToProductsRequested += () => _btnNavProducts.PerformClick();
            _dashboardView.NavigateToProductEditRequested += productId =>
            {
                NavigateTo(_btnNavProducts, _productsForm);
                _productsForm.RefreshData(productId);
            };
            _dashboardView.NavigateToLowStockRequested += () => OpenLowStockView();
            _dashboardView.NavigateToReportsRequested += () => _btnNavReports.PerformClick();
            _dashboardView.NavigateToActivityRequested += () => _btnNavActivity.PerformClick();
            _dashboardView.NavigateToStockInRequested += () => OpenStockView("IN", 0);
            _dashboardView.NavigateToStockOutRequested += () => OpenStockView("OUT", 0);
            _dashboardView.NavigateToRestockProductRequested += productId => OpenStockView("IN", productId);

            // Wire cross-view updates
            _productsForm.QuickStockInRequested += productId => OpenStockView("IN", productId);
            _productsForm.QuickStockOutRequested += productId => OpenStockView("OUT", productId);
            _lowStockForm.OpenFullStockInRequested += productId => OpenStockView("IN", productId);
            _lowStockForm.OpenProductEditRequested += productId =>
            {
                NavigateTo(_btnNavProducts, _productsForm);
                _productsForm.RefreshData(productId);
            };
            _settingsForm.DataRestored += () => _dashboardView.RefreshDashboard();

            // Apply initial theme pass across all views so UseMnemonic=false and colors are consistent from startup
            ApplyThemeMode(_tglDarkMode.Checked);
        }

        private void MainForm_Load(object? sender, EventArgs e)
        {
            Application.AddMessageFilter(_activityFilter);
            SessionManager.TouchActivity();
            _idleWatchdogTimer.Start();

            NavigateTo(_btnNavDashboard, _dashboardView);
            _dashboardView.RefreshDashboard();
        }

        private void MainForm_FormClosed(object? sender, FormClosedEventArgs e)
        {
            _sidebarSlideTimer.Stop();
            _sidebarSlideTimer.Dispose();
            _sidebarToolTip.Dispose();
            _navAnimTimer.Stop();
            _navAnimTimer.Dispose();
            _idleWatchdogTimer.Stop();
            _idleWatchdogTimer.Dispose();
            Application.RemoveMessageFilter(_activityFilter);
        }

        public void ToggleSidebar()
        {
            SetSidebarCollapsed(!_isSidebarCollapsed, animate: IsHandleCreated && Visible);
        }

        public void SetSidebarCollapsed(bool collapsed, bool animate = true)
        {
            _isSidebarCollapsed = collapsed;
            _btnToggleSidebar.IsCollapsed = collapsed;
            _btnToggleSidebar.Invalidate();
            _sidebarToolTip.SetToolTip(_btnToggleSidebar, collapsed ? "Expand sidebar (Ctrl+B)" : "Collapse sidebar (Ctrl+B)");

            int targetW = collapsed ? SidebarCollapsedWidth : SidebarExpandedWidth;

            if (!animate || !IsHandleCreated || !Visible)
            {
                _sidebarSlideTimer.Stop();
                _contentHostPanel.Dock = DockStyle.Fill;
                _sidebarPanel.Width = targetW;
                ApplySidebarCollapsedLayout(collapsed);
                PositionEdgeToggleButton();
                return;
            }

            // Silky 60 FPS zero-reflow slide: keep _contentHostPanel at a constant width and only shift .Left during slide!
            _slideStartW = _sidebarPanel.Width;
            _slideTargetW = targetW;
            _slideStep = 0f;
            _slideSwitchedMidway = false;

            int contentTop = _sidebarPanel.Top;
            int contentHeight = Math.Max(100, ClientSize.Height - contentTop);
            int fixedWidth = Math.Max(400, ClientSize.Width - Math.Min(_slideStartW, _slideTargetW));

            SendMessage(Handle, WM_SETREDRAW, 0, 0);
            try
            {
                _contentHostPanel.Dock = DockStyle.None;
                _contentHostPanel.SetBounds(_slideStartW, contentTop, fixedWidth, contentHeight);
                if (collapsed)
                {
                    // Switch sidebar items to compact icons up front so nothing clips as width shrinks
                    ApplySidebarCollapsedLayout(true);
                    _slideSwitchedMidway = true;
                }
            }
            finally
            {
                SendMessage(Handle, WM_SETREDRAW, 1, 0);
                Invalidate(true);
            }

            _sidebarSlideTimer.Start();
        }

        private void SidebarSlideTimer_Tick(object? sender, EventArgs e)
        {
            _slideStep = Math.Min(1f, _slideStep + 0.085f); // ~190ms silky EaseOutCubic
            float inv = 1f - _slideStep;
            float eased = 1f - (inv * inv * inv);
            int curW = (int)Math.Round(_slideStartW + (_slideTargetW - _slideStartW) * eased);

            if (!_isSidebarCollapsed && !_slideSwitchedMidway && curW >= 150)
            {
                ApplySidebarCollapsedLayout(false);
                _slideSwitchedMidway = true;
            }

            _sidebarPanel.Width = curW;
            _contentHostPanel.Left = curW;
            PositionEdgeToggleButton();

            if (_slideStep >= 1f)
            {
                _sidebarSlideTimer.Stop();
                SendMessage(Handle, WM_SETREDRAW, 0, 0);
                try
                {
                    _sidebarPanel.Width = _slideTargetW;
                    if (!_slideSwitchedMidway)
                    {
                        ApplySidebarCollapsedLayout(_isSidebarCollapsed);
                    }
                    _contentHostPanel.Dock = DockStyle.Fill;
                    PositionEdgeToggleButton();
                }
                finally
                {
                    SendMessage(Handle, WM_SETREDRAW, 1, 0);
                    Invalidate(true);
                    Update();
                }
            }
        }

        private void ApplySidebarCollapsedLayout(bool collapsed)
        {
            _sidebarPanel.SuspendLayout();
            _collapsedDividerYs.Clear();

            _lblBrandName.Visible = !collapsed;
            _lblBrandSub.Visible = !collapsed;

            bool isAdmin = SessionManager.IsAdmin;

            if (collapsed)
            {
                _btnCommandTrigger.Location = new Point(12, 98);
                _btnCommandTrigger.Size = new Size(40, 34);
                _btnCommandTrigger.IconOnly = true;

                foreach (var hdr in _sidebarSectionHeaders) hdr.Visible = false;

                int y = 142;
                void PlaceRailBtn(GradientButton b)
                {
                    if (!b.Visible) return;
                    b.Location = new Point(12, y);
                    b.Size = new Size(40, 34);
                    b.IconOnly = true;
                    y += 38;
                }

                void AddRailDivider()
                {
                    y += 3;
                    _collapsedDividerYs.Add(y);
                    y += 8;
                }

                // OPERATIONS
                PlaceRailBtn(_btnNavDashboard);
                PlaceRailBtn(_btnNavProducts);
                if (isAdmin)
                {
                    PlaceRailBtn(_btnNavCategories);
                    PlaceRailBtn(_btnNavSuppliers);
                    PlaceRailBtn(_btnNavStock);
                }
                else
                {
                    PlaceRailBtn(_btnNavStockIn);
                    PlaceRailBtn(_btnNavStockOut);
                }

                AddRailDivider();

                // ANALYTICS
                if (!isAdmin) PlaceRailBtn(_btnNavTxHistory);
                PlaceRailBtn(_btnNavReports);
                if (isAdmin) PlaceRailBtn(_btnNavActivity);

                AddRailDivider();

                // SYSTEM / ACCOUNT
                if (isAdmin)
                {
                    PlaceRailBtn(_btnNavUsers);
                    PlaceRailBtn(_btnNavSettings);
                }
                else
                {
                    PlaceRailBtn(_btnNavProfile);
                }

                // Bottom rail: clean Sun/Moon icon + Sign Out icon
                _darkModePanel.Height = 96;
                _btnThemeCompact.Visible = true;
                _btnThemeCompact.Location = new Point(12, 8);
                _btnThemeCompact.Size = new Size(40, 34);
                _btnLogout.Location = new Point(12, 50);
                _btnLogout.Size = new Size(40, 34);
                _btnLogout.IconOnly = true;
                _lblDarkMode.Visible = false;
                _tglDarkMode.Visible = false;
            }
            else
            {
                _btnCommandTrigger.Location = new Point(14, 122);
                _btnCommandTrigger.Size = new Size(200, 30);
                _btnCommandTrigger.IconOnly = false;

                int y = 158;
                int hdrIdx = 0;

                void PlaceHeader()
                {
                    if (hdrIdx < _sidebarSectionHeaders.Count)
                    {
                        y += 6;
                        _sidebarSectionHeaders[hdrIdx].Location = new Point(22, y);
                        _sidebarSectionHeaders[hdrIdx].Visible = true;
                        hdrIdx++;
                        y += 19;
                    }
                }

                void PlaceBtn(GradientButton b)
                {
                    if (!b.Visible) return;
                    b.Location = new Point(14, y);
                    b.Size = new Size(200, 32);
                    b.IconOnly = false;
                    y += 34;
                }

                PlaceHeader();
                PlaceBtn(_btnNavDashboard);
                PlaceBtn(_btnNavProducts);
                if (isAdmin)
                {
                    PlaceBtn(_btnNavCategories);
                    PlaceBtn(_btnNavSuppliers);
                    PlaceBtn(_btnNavStock);
                }
                else
                {
                    PlaceBtn(_btnNavStockIn);
                    PlaceBtn(_btnNavStockOut);
                }

                PlaceHeader();
                if (!isAdmin) PlaceBtn(_btnNavTxHistory);
                PlaceBtn(_btnNavReports);
                if (isAdmin) PlaceBtn(_btnNavActivity);

                PlaceHeader();
                if (isAdmin)
                {
                    PlaceBtn(_btnNavUsers);
                    PlaceBtn(_btnNavSettings);
                }
                else
                {
                    PlaceBtn(_btnNavProfile);
                }

                _darkModePanel.Height = 104;
                _btnThemeCompact.Visible = false;
                _btnLogout.Location = new Point(14, 6);
                _btnLogout.Size = new Size(200, 36);
                _btnLogout.IconOnly = false;
                _lblDarkMode.Visible = true;
                _tglDarkMode.Visible = true;
                _tglDarkMode.Location = new Point(156, 61);
            }

            if (_activeNavButton != null)
            {
                _navIndicatorY = _activeNavButton.Top;
                _navIndicatorTargetY = _activeNavButton.Top;
            }

            _sidebarPanel.ResumeLayout();
            _sidebarPanel.Invalidate(true);
            _darkModePanel.Invalidate(true);
        }

        private void NavAnimTimer_Tick(object? sender, EventArgs e)
        {
            float diff = _navIndicatorTargetY - _navIndicatorY;
            if (Math.Abs(diff) < 0.6f)
            {
                _navIndicatorY = _navIndicatorTargetY;
                _navAnimTimer.Stop();
            }
            else
            {
                _navIndicatorY += diff * 0.34f;
            }
            _sidebarPanel.Invalidate(new Rectangle(0, 118, 12, _sidebarPanel.Height - 220));
        }

        private void IdleWatchdogTimer_Tick(object? sender, EventArgs e)
        {
            if (LoggedOut || !SessionManager.IsAuthenticated)
                return;

            int timeoutMins = AppSettings.Current.IdleTimeoutMinutes;
            if (timeoutMins <= 0)
                return;

            if (SessionManager.IdleDuration.TotalMinutes >= timeoutMins)
            {
                _idleWatchdogTimer.Stop();

                string username = SessionManager.CurrentUser?.Username ?? "Unknown";
                ActivityLogRepository.LogSafe(
                    "Session Timed Out",
                    username,
                    $"Session automatically locked after {timeoutMins} minute(s) of inactivity.");

                // Close any owned modal dialogs safely before signing out
                foreach (Form owned in OwnedForms)
                {
                    try { owned.Close(); } catch { }
                }

                SessionManager.Logout();
                _contentHostPanel.Controls.Clear();
                LoggedOut = true;

                MessageBox.Show(
                    $"For your security, your session was automatically signed out after {timeoutMins} minute(s) of inactivity.\n\nPlease sign in again to continue.",
                    "Session Timed Out",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                Close();
            }
        }

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (LoggedOut) return;

            if (e.CloseReason == CloseReason.UserClosing)
            {
                DialogResult result = MessageBox.Show(
                    "Are you sure you want to close Inventory Pro?",
                    "Confirm Exit",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (result == DialogResult.No)
                {
                    e.Cancel = true;
                    return;
                }
            }

            if (SessionManager.IsAdmin && AppSettings.Current.AutoBackupOnClose)
            {
                new BackupService().CreateRollingAutoBackup(out _);
            }
        }

        private bool EnsureAdminAccess(string action)
        {
            if (!SessionManager.IsAdmin)
            {
                MessageBox.Show(
                    $"Access denied: Administrator privileges are required to {action}.",
                    "Administrator Required",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        public void PerformLogout()
        {
            _idleWatchdogTimer.Stop();
            string username = SessionManager.CurrentUser?.Username ?? "Unknown";
            ActivityLogRepository.LogSafe("User Logout", username, "Signed out of session.");
            SessionManager.Logout();
            _contentHostPanel.Controls.Clear();
            LoggedOut = true;
            Close();
        }

        private void OpenProfileView()
        {
            GradientButton targetBtn = SessionManager.IsAdmin ? (_activeNavButton ?? _btnNavDashboard) : _btnNavProfile;
            NavigateTo(targetBtn, _userProfileForm);
            _userProfileForm.RefreshData();
        }

        private void OpenStockView(string mode, int preselectedProductId)
        {
            GradientButton navBtn = SessionManager.IsAdmin
                ? _btnNavStock
                : (mode.Equals("OUT", StringComparison.OrdinalIgnoreCase) ? _btnNavStockOut : _btnNavStockIn);
            NavigateTo(navBtn, _stockTransactionForm);
            _stockTransactionForm.SetTransactionMode(mode, preselectedProductId);
        }

        private void OpenLowStockView()
        {
            NavigateTo(_btnNavProducts, _lowStockForm);
            _lowStockForm.RefreshData();
        }

        private void NavigateTo(GradientButton activeBtn, UserControl view)
        {
            if (!SessionManager.IsAuthenticated)
            {
                PerformLogout();
                return;
            }

            if ((view == _categoriesForm || view == _suppliersForm || view == _activityHistoryForm || view == _userManagementForm || view == _settingsForm)
                && !SessionManager.IsAdmin)
            {
                MessageBox.Show("Access denied: This section is restricted to the Administrator.",
                    "Access Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _activeNavButton = activeBtn;
            foreach (var btn in _navButtons)
            {
                btn.IsOutline = true;
                btn.IsActiveNav = false;
                btn.GradientStart = Color.FromArgb(24, 48, 92);
                btn.GradientEnd = Color.FromArgb(18, 36, 72);
                btn.ForeColor = UITheme.SidebarTextMuted;
                btn.Invalidate();
            }

            activeBtn.IsOutline = false;
            activeBtn.IsActiveNav = true;
            activeBtn.GradientStart = UITheme.ElectricBlue;
            activeBtn.GradientEnd = UITheme.PrimaryBlue;
            activeBtn.ForeColor = Color.White;
            activeBtn.Invalidate();

            _navIndicatorTargetY = activeBtn.Top;
            if (_navIndicatorY < 0f || !IsHandleCreated || !Visible)
            {
                _navIndicatorY = _navIndicatorTargetY;
                _sidebarPanel.Invalidate(new Rectangle(0, 118, 12, _sidebarPanel.Height - 220));
            }
            else
            {
                _navAnimTimer.Start();
            }

            _contentHostPanel.SuspendLayout();
            _contentHostPanel.Controls.Clear();
            view.Dock = DockStyle.Fill;
            _contentHostPanel.Controls.Add(view);
            _contentHostPanel.ResumeLayout();
        }

        private void ApplyThemeMode(bool isDark)
        {
            UITheme.IsDarkMode = isDark;
            BackColor = UITheme.CanvasBg;
            _contentHostPanel.BackColor = UITheme.CanvasBg;
            _contentHostPanel.Invalidate(true);

            // Theme Title Bar & Window Controls
            _titleBarPanel.BackColor = UITheme.TopBarBg;
            _lblAppTitle.ForeColor = UITheme.TextPrimary;
            Color winBtnFg = isDark ? Color.FromArgb(203, 213, 225) : Color.FromArgb(51, 65, 85);
            Color winBtnHov = isDark ? Color.FromArgb(30, 48, 82) : Color.FromArgb(226, 232, 240);
            _btnWinMin.ForeColor = winBtnFg;
            _btnWinMax.ForeColor = winBtnFg;
            _btnWinClose.ForeColor = winBtnFg;
            _btnWinMin.FlatAppearance.MouseOverBackColor = winBtnHov;
            _btnWinMax.FlatAppearance.MouseOverBackColor = winBtnHov;
            _titleBarPanel.Invalidate(true);

            // Theme MenuStrip & Dropdowns
            _mainMenuStrip.BackColor = UITheme.TopBarBg;
            _mainMenuStrip.ForeColor = UITheme.TextPrimary;
            foreach (ToolStripItem topItem in _mainMenuStrip.Items)
            {
                topItem.ForeColor = isDark ? Color.FromArgb(191, 219, 254) : Color.FromArgb(30, 41, 59);
                if (topItem is ToolStripMenuItem menu)
                {
                    foreach (ToolStripItem sub in menu.DropDownItems)
                    {
                        sub.ForeColor = UITheme.TextPrimary;
                    }
                }
            }
            _mainMenuStrip.Invalidate(true);

            // Theme Left Sidebar & Bottom Dark Mode Controls
            _sidebarPanel.BackColor = UITheme.SidebarBg;
            _lblBrandName.ForeColor = UITheme.TextPrimary;
            _lblBrandSub.ForeColor = SessionManager.IsAdmin
                ? (isDark ? Color.FromArgb(96, 165, 250) : Color.FromArgb(37, 99, 235))
                : (isDark ? Color.FromArgb(52, 211, 153) : Color.FromArgb(5, 150, 105));
            Color hdrCol = isDark ? Color.FromArgb(112, 142, 184) : Color.FromArgb(100, 116, 139);
            foreach (var hdr in _sidebarSectionHeaders) hdr.ForeColor = hdrCol;
            _lblDarkMode.ForeColor = UITheme.TextPrimary;
            _lblDarkMode.BackColor = isDark ? Color.FromArgb(17, 24, 39) : Color.FromArgb(241, 245, 249);
            _btnThemeCompact.IconKind = isDark ? "SUN" : "MOON";
            _btnThemeCompact.Invalidate();
            _btnToggleSidebar?.Invalidate();
            _sidebarPanel.Invalidate(true);
            _darkModePanel.Invalidate(true);

            _dashboardView.ApplyTheme();
            _productsForm.ApplyTheme();
            _categoriesForm.ApplyTheme();
            _suppliersForm.ApplyTheme();
            _stockTransactionForm.ApplyTheme();
            _transactionHistoryForm.ApplyTheme();
            _lowStockForm.ApplyTheme();
            _reportsForm.ApplyTheme();
            _activityHistoryForm.ApplyTheme();
            _userManagementForm.ApplyTheme();
            _settingsForm.ApplyTheme();
            _userProfileForm.ApplyTheme();

            if (_activeNavButton != null)
            {
                _activeNavButton.Invalidate();
            }
        }

        private void RefreshActiveView()
        {
            if (_contentHostPanel.Controls.Count == 0) return;
            Control active = _contentHostPanel.Controls[0];

            if (active == _dashboardView) _dashboardView.RefreshDashboard();
            else if (active == _productsForm) _productsForm.RefreshData();
            else if (active == _categoriesForm) _categoriesForm.RefreshData();
            else if (active == _suppliersForm) _suppliersForm.RefreshData();
            else if (active == _stockTransactionForm) _stockTransactionForm.RefreshData();
            else if (active == _transactionHistoryForm) _transactionHistoryForm.RefreshData();
            else if (active == _lowStockForm) _lowStockForm.RefreshData();
            else if (active == _reportsForm) _reportsForm.RefreshData();
            else if (active == _activityHistoryForm) _activityHistoryForm.RefreshData();
            else if (active == _userManagementForm) _userManagementForm.RefreshData();
            else if (active == _settingsForm) _settingsForm.RefreshData();
            else if (active == _userProfileForm) _userProfileForm.RefreshData();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K))
            {
                OpenCommandPalette();
                return true;
            }
            if (keyData == (Keys.Control | Keys.B))
            {
                ToggleSidebar();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void OpenCommandPalette()
        {
            var entries = new List<CommandPaletteEntry>
            {
                new("Dashboard", "Overview, KPIs, and stock health", "Navigate", () => _btnNavDashboard.PerformClick()),
                new("Products", "Browse, search, or edit inventory catalog", "Navigate", () => _btnNavProducts.PerformClick()),
                new("Record Stock In", "Receive incoming stock delivery", "Action", () => OpenStockView("IN", 0)),
                new("Record Stock Out", "Dispatch outgoing stock", "Action", () => OpenStockView("OUT", 0)),
                new("Low Stock Alerts", "Inspect items at or below reorder level", "Navigate", () => OpenLowStockView()),
                new("Reports & Exports", "7 reports with CSV & Print/PDF preview", "Navigate", () => _btnNavReports.PerformClick())
            };

            if (SessionManager.IsAdmin)
            {
                entries.Add(new("Categories", "Manage product categories", "Navigate", () => _btnNavCategories.PerformClick()));
                entries.Add(new("Suppliers", "Manage supplier directory", "Navigate", () => _btnNavSuppliers.PerformClick()));
                entries.Add(new("Activity Log", "Audit trail of system & user events", "Navigate", () => _btnNavActivity.PerformClick()));
                entries.Add(new("Users", "Manage accounts and unlock lockouts", "Navigate", () => _btnNavUsers.PerformClick()));
                entries.Add(new("Settings & Sample Data", "Backups, restore, sample data, and timeout", "Navigate", () => _btnNavSettings.PerformClick()));
            }
            else
            {
                entries.Add(new("Transactions", "View your recorded stock movements", "Navigate", () => _btnNavTxHistory.PerformClick()));
                entries.Add(new("My Account", "Update profile and password", "Navigate", () => OpenProfileView()));
            }

            entries.Add(new("Toggle Sidebar", "Collapse or expand left navigation (Ctrl+B)", "View", () => ToggleSidebar()));
            entries.Add(new("Toggle Dark / Light Mode", "Switch visual theme immediately", "Theme", () => _tglDarkMode.Checked = !_tglDarkMode.Checked));
            entries.Add(new("Lock / Sign Out Session", "End current session (Ctrl+L)", "Security", () => PerformLogout()));

            try
            {
                var products = new ProductRepository().SearchProducts(string.Empty, 0, "ALL");
                foreach (var p in products)
                {
                    int pid = p.ProductID;
                    entries.Add(new(
                        $"{p.ProductName} ({p.SKU})",
                        $"{p.CategoryName}  •  Qty: {p.QuantityInStock}  •  {UITheme.FormatCurrency(p.UnitPrice)}",
                        "Product",
                        () =>
                        {
                            NavigateTo(_btnNavProducts, _productsForm);
                            _productsForm.RefreshData(pid);
                        }));
                }
            }
            catch { }

            using var palette = new CommandPaletteDialog(entries);
            palette.ShowDialog(this);
        }

        private void ShowAboutDialog()
        {
            MessageBox.Show(
                "Inventory Pro — Inventory and Stock Management System\n\n" +
                "Platform: C# Windows Forms (.NET 9.0)\n" +
                "Database: Microsoft SQL Server (ADO.NET)\n" +
                "Features: Products, Categories, Suppliers, Stock In & Out,\n" +
                "Low-Stock Alerts, Reports (CSV & PDF), User Accounts, and Backups.",
                "About Inventory Pro",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private sealed class UserActivityMessageFilter : IMessageFilter
        {
            private Point _lastMousePos;

            public bool PreFilterMessage(ref Message m)
            {
                const int WM_MOUSEMOVE = 0x0200;
                const int WM_LBUTTONDOWN = 0x0201;
                const int WM_RBUTTONDOWN = 0x0204;
                const int WM_MOUSEWHEEL = 0x020A;
                const int WM_KEYDOWN = 0x0100;
                const int WM_SYSKEYDOWN = 0x0104;

                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN ||
                    m.Msg == WM_MOUSEWHEEL || m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN)
                {
                    SessionManager.TouchActivity();
                }
                else if (m.Msg == WM_MOUSEMOVE)
                {
                    Point cur = Cursor.Position;
                    if (cur != _lastMousePos)
                    {
                        _lastMousePos = cur;
                        SessionManager.TouchActivity();
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// Floating circular chevron toggle button straddling the sidebar's right divider edge.
        /// </summary>
        private sealed class SidebarEdgeToggleButton : Control
        {
            private bool _hovered;

            [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
            public bool IsCollapsed { get; set; }

            public SidebarEdgeToggleButton()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.UserPaint |
                         ControlStyles.ResizeRedraw |
                         ControlStyles.OptimizedDoubleBuffer, true);
                DoubleBuffered = true;
                Cursor = Cursors.Hand;
                Size = new Size(26, 26);
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                using GraphicsPath gp = new GraphicsPath();
                gp.AddEllipse(0, 0, Width, Height);
                Region = new Region(gp);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                _hovered = true;
                Invalidate();
                base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                _hovered = false;
                Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color fillCol = _hovered
                    ? UITheme.ElectricBlue
                    : (UITheme.IsDarkMode ? Color.FromArgb(22, 31, 48) : Color.White);
                Color borderCol = _hovered
                    ? UITheme.ElectricBlue
                    : (UITheme.IsDarkMode ? Color.FromArgb(51, 65, 85) : Color.FromArgb(203, 213, 225));
                Color arrowCol = _hovered
                    ? Color.White
                    : (UITheme.IsDarkMode ? Color.FromArgb(203, 213, 225) : Color.FromArgb(51, 65, 85));

                RectangleF circle = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
                using (SolidBrush fill = new SolidBrush(fillCol))
                using (Pen border = new Pen(borderCol, 1.3f))
                {
                    g.FillEllipse(fill, circle);
                    g.DrawEllipse(border, circle);
                }

                float cx = Width / 2f;
                float cy = Height / 2f;
                using Pen chev = new Pen(arrowCol, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                if (IsCollapsed)
                {
                    // Right chevron ›
                    g.DrawLines(chev, new[]
                    {
                        new PointF(cx - 1.8f, cy - 4.0f),
                        new PointF(cx + 2.4f, cy),
                        new PointF(cx - 1.8f, cy + 4.0f)
                    });
                }
                else
                {
                    // Left chevron ‹
                    g.DrawLines(chev, new[]
                    {
                        new PointF(cx + 1.8f, cy - 4.0f),
                        new PointF(cx - 2.4f, cy),
                        new PointF(cx + 1.8f, cy + 4.0f)
                    });
                }
            }
        }
    }
}
