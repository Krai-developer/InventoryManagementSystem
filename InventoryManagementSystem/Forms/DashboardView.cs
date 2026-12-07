using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Models;
using InventoryManagementSystem.Security;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    /// <summary>
    /// Main Dashboard matching the reference dark navy & electric-blue glass layout:
    /// - Welcome header with user info and live date/time
    /// - 4 glowing glass summary cards (Total Products, Total Stock, Low Stock Items, Total Value)
    /// - Center Inventory List with search, category filter, pill status badges, action buttons, and pagination
    /// - Right Stock Overview Donut Chart + 2x2 Quick Actions (Add, Search, Update, Delete)
    /// - Bottom Recent Activity (real SQL transactions) + Inventory Info card
    /// </summary>
    public class DashboardView : UserControl
    {
        private readonly StockTransactionRepository _txRepo = new StockTransactionRepository();
        private readonly ProductRepository _productRepo = new ProductRepository();
        private readonly CategoryRepository _categoryRepo = new CategoryRepository();
        private readonly ActivityLogRepository _activityRepo = new ActivityLogRepository();

        public event Action? NavigateToProductsRequested;
        public event Action<int>? NavigateToProductEditRequested;
        public event Action? NavigateToLowStockRequested;
        public event Action? NavigateToReportsRequested;
        public event Action? NavigateToActivityRequested;
        public event Action? NavigateToStockInRequested;
        public event Action? NavigateToStockOutRequested;
        public event Action<int>? NavigateToRestockProductRequested;

        // Header Controls
        private Label _lblWelcome = null!;
        private Label _lblWelcomeSub = null!;
        private Label _lblAdminName = null!;
        private Label _lblDateTime = null!;

        // Summary KPI Labels + Smooth Count-Up Animation State
        private Label _lblTotalProductsValue = null!;
        private Label _lblTotalProductsMeta = null!;
        private Label _lblTotalStockValue = null!;
        private Label _lblTotalStockMeta = null!;
        private Label _lblLowStockValue = null!;
        private Label _lblTotalValueAmount = null!;
        private Label _lblTotalValueMeta = null!;

        private System.Windows.Forms.Timer? _kpiAnimTimer;
        private float _kpiAnimStep = 1f;
        private int _kpiStartProducts, _kpiTargetProducts;
        private int _kpiStartStock, _kpiTargetStock;
        private int _kpiStartLow, _kpiTargetLow;
        private decimal _kpiStartValue, _kpiTargetValue;
        private bool _hasAnimatedOnce = false;

        // Inventory List Controls + Pagination
        private TextBox _txtSearch = null!;
        private ComboBox _cboCategory = null!;
        private DataGridView _dgvInventory = null!;
        private Label _lblPageInfo = null!;
        private Button _btnPrevPage = null!;
        private Button _btnCurrentPage = null!;
        private Button _btnNextPage = null!;

        private List<Product> _filteredProducts = new List<Product>();
        private int _currentPage = 1;
        private const int PageSize = 5;
        private bool _suppressFilters = false;

        // Right Stock Overview Donut Chart + Actionable Watchlist + Empty State
        private DonutChartControl _donutChart = null!;
        private Label _lblLegendInStock = null!;
        private Label _lblLegendLowStock = null!;
        private Label _lblLegendOutStock = null!;
        private Panel _pnlWatchlist = null!;
        private Panel _pnlEmptyState = null!;

        // Bottom Recent Activity + Info Panel
        private Panel _pnlActivityList = null!;
        private Label _lblInfoSummary = null!;

        public DashboardView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Dock = DockStyle.Fill;
            Padding = new Padding(18, 12, 18, 14);

            InitializeLayout();
        }

        private void InitializeLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.Transparent
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));        // Row 0: Welcome Header (High-DPI auto-height)
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 114F));  // Row 1: 4 Summary Cards
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));   // Row 2: Inventory List + Right Panels
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 156F));  // Row 3: Bottom Activity + Info Card

            // =================================================================
            // ROW 0: DASHBOARD WELCOME HEADER (2-Column Auto-Reflow — Zero Right-Edge Clipping)
            // =================================================================
            var headerPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, 8),
                Padding = new Padding(0),
                BackColor = Color.Transparent
            };
            headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var leftHeaderHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0),
                Padding = new Padding(14, 0, 8, 4),
                BackColor = Color.Transparent
            };
            leftHeaderHost.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using SolidBrush bar = new SolidBrush(UITheme.ElectricBlue);
                e.Graphics.FillRectangle(bar, 2, 6, 4, 42);
            };

            var welcomeStack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            _lblWelcome = new Label
            {
                Text = "Welcome back!",
                UseMnemonic = false,
                Font = UITheme.FontWelcome,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 0, 0, 2),
                AutoSize = true
            };

            _lblWelcomeSub = new Label
            {
                Text = "Manage your inventory efficiently and keep track of your stock.",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                Margin = new Padding(2, 0, 0, 0),
                AutoSize = true
            };

            welcomeStack.Controls.Add(_lblWelcome);
            welcomeStack.Controls.Add(_lblWelcomeSub);
            leftHeaderHost.Controls.Add(welcomeStack);

            // Right-docked cluster: [Actions] [User Name + Date] [Avatar] — never overflows or clips
            var rightHeaderCluster = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.Transparent,
                Margin = new Padding(8, 4, 0, 0),
                Padding = new Padding(0)
            };

            if (SessionManager.CanManageProducts)
            {
                var btnHeaderStockIn = new Button
                {
                    Text = "Stock In",
                    Size = new Size(88, 34),
                    Margin = new Padding(0, 6, 8, 0)
                };
                UITheme.StyleSecondaryButton(btnHeaderStockIn);
                btnHeaderStockIn.Click += (s, e) => NavigateToStockInRequested?.Invoke();

                var btnPrimaryAdd = new GradientButton
                {
                    Text = "+ Add Product",
                    Size = new Size(124, 34),
                    CornerRadius = 8,
                    GradientStart = UITheme.ElectricBlue,
                    GradientEnd = UITheme.PrimaryBlue,
                    Font = UITheme.FontBold,
                    Margin = new Padding(0, 6, 16, 0)
                };
                btnPrimaryAdd.Click += (s, e) => NavigateToProductsRequested?.Invoke();

                rightHeaderCluster.Controls.Add(btnHeaderStockIn);
                rightHeaderCluster.Controls.Add(btnPrimaryAdd);
            }
            else
            {
                var btnHeaderOut = new Button
                {
                    Text = "Stock Out",
                    Size = new Size(92, 34),
                    Margin = new Padding(0, 6, 8, 0)
                };
                UITheme.StyleSecondaryButton(btnHeaderOut);
                btnHeaderOut.Click += (s, e) => NavigateToStockOutRequested?.Invoke();

                var btnPrimaryIn = new GradientButton
                {
                    Text = "+ Stock In",
                    Size = new Size(106, 34),
                    CornerRadius = 8,
                    GradientStart = UITheme.ElectricBlue,
                    GradientEnd = UITheme.PrimaryBlue,
                    Font = UITheme.FontBold,
                    Margin = new Padding(0, 6, 16, 0)
                };
                btnPrimaryIn.Click += (s, e) => NavigateToStockInRequested?.Invoke();

                rightHeaderCluster.Controls.Add(btnHeaderOut);
                rightHeaderCluster.Controls.Add(btnPrimaryIn);
            }

            var userMetaPanel = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 2, 10, 0),
                Padding = new Padding(0)
            };

            _lblAdminName = new Label
            {
                Text = "Administrator",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Right,
                AutoSize = true,
                MaximumSize = new Size(230, 24),
                AutoEllipsis = true,
                Margin = new Padding(0, 0, 0, 1)
            };

            _lblDateTime = new Label
            {
                Text = DateTime.Now.ToString("MMM dd, yyyy  •  hh:mm tt"),
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Right,
                AutoSize = true,
                Margin = new Padding(0)
            };

            userMetaPanel.Controls.Add(_lblAdminName, 0, 0);
            userMetaPanel.Controls.Add(_lblDateTime, 0, 1);

            var avatarPanel = new Panel
            {
                Size = new Size(42, 42),
                Margin = new Padding(0, 2, 2, 0),
                BackColor = Color.Transparent
            };
            avatarPanel.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle avRect = new Rectangle(2, 2, 36, 36);
                using (Pen ring = new Pen(UITheme.ElectricBlue, 2f))
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(20, 40, 82)))
                {
                    e.Graphics.FillEllipse(fill, avRect);
                    e.Graphics.DrawEllipse(ring, avRect);
                }
                using (SolidBrush white = new SolidBrush(Color.White))
                {
                    e.Graphics.FillEllipse(white, 14, 10, 12, 12);
                    e.Graphics.FillPie(white, 9, 23, 22, 16, 180, 180);
                }
                using (SolidBrush onlineDot = new SolidBrush(UITheme.TealGlow))
                {
                    e.Graphics.FillEllipse(onlineDot, 29, 29, 9, 9);
                }
            };

            rightHeaderCluster.Controls.Add(userMetaPanel);
            rightHeaderCluster.Controls.Add(avatarPanel);

            headerPanel.Controls.Add(leftHeaderHost, 0, 0);
            headerPanel.Controls.Add(rightHeaderCluster, 1, 0);
            root.Controls.Add(headerPanel, 0, 0);

            // =================================================================
            // ROW 1: 4 GLOWING GLASS SUMMARY CARDS
            // =================================================================
            var kpiGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 2, 0, 12),
                BackColor = Color.Transparent
            };
            for (int i = 0; i < 4; i++)
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

            kpiGrid.Controls.Add(CreateKpiGlassCard(
                "Total Products", "0", "0 categories", "CUBE",
                UITheme.ElectricBlue,
                out _lblTotalProductsValue, out _lblTotalProductsMeta,
                new Padding(0, 0, 8, 0)), 0, 0);

            kpiGrid.Controls.Add(CreateKpiGlassCard(
                "Total Stock", "0", "Units on hand", "WAREHOUSE",
                UITheme.TealGlow,
                out _lblTotalStockValue, out _lblTotalStockMeta,
                new Padding(5, 0, 5, 0)), 1, 0);

            kpiGrid.Controls.Add(CreateLowStockKpiCard(new Padding(5, 0, 5, 0)), 2, 0);

            kpiGrid.Controls.Add(CreateKpiGlassCard(
                "Total Value", "₱0.00", "Current valuation", "CURRENCY",
                UITheme.PurpleAccent,
                out _lblTotalValueAmount, out _lblTotalValueMeta,
                new Padding(8, 0, 0, 0)), 3, 0);

            root.Controls.Add(kpiGrid, 0, 1);

            // =================================================================
            // ROW 2: MIDDLE SPLIT (INVENTORY LIST 70% | RIGHT PANELS 30%)
            // =================================================================
            var middleSplit = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 0, 0, 12),
                BackColor = Color.Transparent
            };
            middleSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70F));
            middleSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            // --- LEFT: INVENTORY LIST GLASS CARD ---
            var invCard = UITheme.CreateCardPanel();
            invCard.Dock = DockStyle.Fill;
            invCard.Margin = new Padding(0, 0, 10, 0);
            invCard.Padding = new Padding(14, 12, 14, 10);

            var invTopBar = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Color.Transparent };
            invTopBar.Paint += (s, e) => UITheme.DrawIsometricCube(e.Graphics, new RectangleF(2, 6, 24, 24), glowing: false);

            var lblInvTitle = new Label
            {
                Text = "Inventory List",
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(32, 8),
                AutoSize = true
            };

            _txtSearch = new TextBox
            {
                PlaceholderText = "Search products...",
                Location = new Point(220, 7),
                Size = new Size(210, 27),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            UITheme.StyleTextBox(_txtSearch);
            _txtSearch.TextChanged += (s, e) =>
            {
                _currentPage = 1;
                ApplyInventoryFilter();
            };

            _cboCategory = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(440, 7),
                Size = new Size(165, 27),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            UITheme.StyleComboBox(_cboCategory);
            _cboCategory.SelectedIndexChanged += (s, e) =>
            {
                _currentPage = 1;
                ApplyInventoryFilter();
            };

            invTopBar.Resize += (s, e) =>
            {
                _cboCategory.Left = invTopBar.Width - _cboCategory.Width - 4;
                _txtSearch.Left = _cboCategory.Left - _txtSearch.Width - 10;
            };

            invTopBar.Controls.Add(lblInvTitle);
            invTopBar.Controls.Add(_txtSearch);
            invTopBar.Controls.Add(_cboCategory);

            // Pagination Footer Bar
            var invFooter = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = Color.Transparent };
            _lblPageInfo = new Label
            {
                Text = "Showing 0 of 0 items",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                Location = new Point(2, 10),
                AutoSize = true
            };

            _btnNextPage = new Button { Text = ">", Size = new Size(30, 26), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(invFooter.Width - 34, 6) };
            UITheme.StyleSecondaryButton(_btnNextPage);
            _btnNextPage.Click += (s, e) => ChangePage(1);

            _btnCurrentPage = new Button { Text = "1", Size = new Size(30, 26), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(invFooter.Width - 68, 6) };
            UITheme.StyleButton(_btnCurrentPage, UITheme.PrimaryBlue);

            _btnPrevPage = new Button { Text = "<", Size = new Size(30, 26), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(invFooter.Width - 102, 6) };
            UITheme.StyleSecondaryButton(_btnPrevPage);
            _btnPrevPage.Click += (s, e) => ChangePage(-1);

            invFooter.Controls.Add(_lblPageInfo);
            invFooter.Controls.Add(_btnPrevPage);
            invFooter.Controls.Add(_btnCurrentPage);
            invFooter.Controls.Add(_btnNextPage);

            _dgvInventory = new DataGridView { Dock = DockStyle.Fill };
            UITheme.StyleDataGridView(_dgvInventory);
            _dgvInventory.CellPainting += DgvInventory_CellPainting;
            _dgvInventory.CellClick += DgvInventory_CellClick;
            _dgvInventory.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && _dgvInventory.Rows[e.RowIndex].Tag is Product p)
                {
                    using var dlg = new ProductDetailsDialog(p);
                    dlg.ShowDialog(FindForm());
                }
            };

            // Purpose-built centered Empty State (replaces blank black grid when inventory has 0 products)
            _pnlEmptyState = CreateInventoryEmptyState();
            _pnlEmptyState.Visible = false;

            invCard.Controls.Add(_pnlEmptyState);
            invCard.Controls.Add(_dgvInventory);
            invCard.Controls.Add(invFooter);
            invCard.Controls.Add(invTopBar);

            // --- RIGHT STACK: STOCK OVERVIEW DONUT + QUICK ACTIONS 2x2 ---
            var rightStack = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Color.Transparent
            };
            rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));
            rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));

            // Right Top: Stock Overview Donut Card
            var overviewCard = UITheme.CreateCardPanel();
            overviewCard.Dock = DockStyle.Fill;
            overviewCard.Margin = new Padding(0, 0, 0, 10);
            overviewCard.Padding = new Padding(14, 12, 14, 10);

            var lblOverviewTitle = new Label
            {
                Text = "Stock Overview",
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(14, 10),
                AutoSize = true
            };

            _donutChart = new DonutChartControl
            {
                Location = new Point(12, 38),
                Size = new Size(134, 134)
            };

            int legX = 158;
            int legY = 58;
            overviewCard.Controls.Add(CreateLegendRow("In Stock", UITheme.ElectricBlue, legX, legY, out _lblLegendInStock)); legY += 32;
            overviewCard.Controls.Add(CreateLegendRow("Low Stock", UITheme.WarningAmber, legX, legY, out _lblLegendLowStock)); legY += 32;
            overviewCard.Controls.Add(CreateLegendRow("Out of Stock", UITheme.DangerRed, legX, legY, out _lblLegendOutStock));

            overviewCard.Controls.Add(lblOverviewTitle);
            overviewCard.Controls.Add(_donutChart);

            // Right Bottom: Actionable "Needs Attention" Low Stock Watchlist (replaces rainbow Quick Actions)
            var watchCard = UITheme.CreateCardPanel();
            watchCard.Dock = DockStyle.Fill;
            watchCard.Padding = new Padding(14, 10, 14, 10);

            var watchTop = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = Color.Transparent };
            var lblWatchTitle = new Label
            {
                Text = "Needs Attention",
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(0, 2),
                AutoSize = true
            };
            var lnkWatchAll = new LinkLabel
            {
                Text = "View All ›",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                LinkColor = UITheme.ElectricBlue,
                ActiveLinkColor = Color.White,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(watchTop.Width - 68, 4),
                AutoSize = true
            };
            lnkWatchAll.LinkClicked += (s, e) => NavigateToLowStockRequested?.Invoke();
            watchTop.Controls.Add(lblWatchTitle);
            watchTop.Controls.Add(lnkWatchAll);

            _pnlWatchlist = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            watchCard.Controls.Add(_pnlWatchlist);
            watchCard.Controls.Add(watchTop);

            rightStack.Controls.Add(overviewCard, 0, 0);
            rightStack.Controls.Add(watchCard, 0, 1);

            middleSplit.Controls.Add(invCard, 0, 0);
            middleSplit.Controls.Add(rightStack, 1, 0);
            root.Controls.Add(middleSplit, 0, 2);

            // =================================================================
            // ROW 3: BOTTOM SPLIT (RECENT ACTIVITY 58% | INFO CARD 42%)
            // =================================================================
            var bottomSplit = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            bottomSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));

            // Bottom Left: Recent Activity Glass Card
            var actCard = UITheme.CreateCardPanel();
            actCard.Dock = DockStyle.Fill;
            actCard.Margin = new Padding(0, 0, 10, 0);
            actCard.Padding = new Padding(16, 12, 16, 10);

            var actTop = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = Color.Transparent };
            var lblActTitle = new Label
            {
                Text = "Recent Activity",
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(0, 2),
                AutoSize = true
            };
            var lnkViewAll = new LinkLabel
            {
                Text = "View All ->",
                Font = UITheme.FontSmall,
                LinkColor = UITheme.ElectricBlue,
                ActiveLinkColor = Color.White,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(actTop.Width - 76, 4),
                AutoSize = true,
                Visible = SessionManager.CanViewActivityHistory
            };
            lnkViewAll.LinkClicked += (s, e) =>
            {
                if (!SessionManager.CanViewActivityHistory) return;
                if (NavigateToActivityRequested != null) NavigateToActivityRequested.Invoke();
                else NavigateToReportsRequested?.Invoke();
            };

            actTop.Controls.Add(lblActTitle);
            actTop.Controls.Add(lnkViewAll);

            _pnlActivityList = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                AutoScroll = false
            };

            actCard.Controls.Add(_pnlActivityList);
            actCard.Controls.Add(actTop);

            // Bottom Right: Inventory Information Glass Card
            var infoCard = UITheme.CreateCardPanel(UITheme.ElectricBlue, topTint: true);
            infoCard.Dock = DockStyle.Fill;
            infoCard.Padding = new Padding(16, 14, 16, 12);
            infoCard.Paint += (s, e) =>
            {
                // Draw clean vector box + checklist illustration on the left side of the card
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                UITheme.DrawIsometricCube(g, new RectangleF(18, 30, 74, 74), glowing: true);
            };

            var lblInfoTitle = new Label
            {
                Text = "Keep Your Inventory in Check",
                Font = new Font("Segoe UI Semibold", 11.5F, FontStyle.Bold),
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(110, 18),
                AutoSize = true
            };

            _lblInfoSummary = new Label
            {
                Text = "Track stock levels, manage products, and get alerts for low stock items.",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(110, 46),
                MaximumSize = new Size(320, 0),
                AutoSize = true
            };

            var btnManage = new GradientButton
            {
                Text = "Manage Inventory  ›",
                Location = new Point(110, 98),
                Size = new Size(182, 34),
                CornerRadius = 17,
                GradientStart = UITheme.ElectricBlue,
                GradientEnd = UITheme.PrimaryBlue
            };
            btnManage.Click += (s, e) => NavigateToProductsRequested?.Invoke();

            infoCard.Controls.Add(lblInfoTitle);
            infoCard.Controls.Add(_lblInfoSummary);
            infoCard.Controls.Add(btnManage);

            bottomSplit.Controls.Add(actCard, 0, 0);
            bottomSplit.Controls.Add(infoCard, 1, 0);
            root.Controls.Add(bottomSplit, 0, 3);

            Controls.Add(root);
        }

        private GlassCardPanel CreateKpiGlassCard(
            string labelText,
            string initialValue,
            string metaText,
            string iconKind,
            Color glowColor,
            out Label valueLabel,
            out Label metaLabel,
            Padding margin)
        {
            _ = iconKind;
            var card = UITheme.CreateCardPanel(glowColor, topTint: true);
            card.Dock = DockStyle.Fill;
            card.Margin = margin;
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int dotX = card.ClientSize.Width - 26;
                using SolidBrush halo = new SolidBrush(Color.FromArgb(42, glowColor));
                using SolidBrush dot = new SolidBrush(glowColor);
                e.Graphics.FillEllipse(halo, dotX - 4, 12, 16, 16);
                e.Graphics.FillEllipse(dot, dotX, 16, 8, 8);
            };

            var lblCaption = new Label
            {
                Text = labelText.ToUpperInvariant(),
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 8F, FontStyle.Bold),
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                Location = new Point(18, 13),
                AutoSize = true
            };

            valueLabel = new Label
            {
                Text = initialValue,
                UseMnemonic = false,
                Font = UITheme.FontCardValue,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(16, 35),
                AutoSize = true
            };

            metaLabel = new Label
            {
                Text = metaText,
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 8.25F, FontStyle.Regular),
                ForeColor = glowColor,
                BackColor = Color.Transparent,
                Location = new Point(18, 76),
                AutoSize = true
            };

            card.Controls.Add(lblCaption);
            card.Controls.Add(valueLabel);
            card.Controls.Add(metaLabel);
            return card;
        }

        private GlassCardPanel CreateLowStockKpiCard(Padding margin)
        {
            var card = UITheme.CreateCardPanel(UITheme.WarningAmber, topTint: true);
            card.Dock = DockStyle.Fill;
            card.Margin = margin;
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int dotX = card.ClientSize.Width - 26;
                using SolidBrush halo = new SolidBrush(Color.FromArgb(42, UITheme.WarningAmber));
                using SolidBrush dot = new SolidBrush(UITheme.WarningAmber);
                e.Graphics.FillEllipse(halo, dotX - 4, 12, 16, 16);
                e.Graphics.FillEllipse(dot, dotX, 16, 8, 8);
            };

            var lblCaption = new Label
            {
                Text = "LOW STOCK ALERTS",
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 8F, FontStyle.Bold),
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                Location = new Point(18, 13),
                AutoSize = true
            };

            _lblLowStockValue = new Label
            {
                Text = "0",
                UseMnemonic = false,
                Font = UITheme.FontCardValue,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(16, 35),
                AutoSize = true
            };

            var lnkDetails = new LinkLabel
            {
                Text = "View Details ›",
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 8.25F, FontStyle.Bold),
                LinkColor = Color.FromArgb(251, 191, 36),
                ActiveLinkColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(18, 76),
                AutoSize = true,
                Cursor = Cursors.Hand
            };
            lnkDetails.LinkClicked += (s, e) => NavigateToLowStockRequested?.Invoke();

            card.Controls.Add(lblCaption);
            card.Controls.Add(_lblLowStockValue);
            card.Controls.Add(lnkDetails);
            return card;
        }

        private Panel CreateInventoryEmptyState()
        {
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };

            var content = new Panel
            {
                Size = new Size(360, 178),
                BackColor = Color.Transparent
            };
            content.Paint += (s, e) =>
            {
                UITheme.DrawIsometricCube(e.Graphics, new RectangleF(154, 4, 52, 52), glowing: false);
            };

            var lblTitle = new Label
            {
                Text = "Your inventory is empty",
                UseMnemonic = false,
                Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold),
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(10, 64),
                Size = new Size(340, 26)
            };

            var lblSub = new Label
            {
                Text = SessionManager.CanManageProducts
                    ? "Add your first product or load sample data to explore live analytics."
                    : "No products have been added to the catalog yet.",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(10, 92),
                Size = new Size(340, 34)
            };

            content.Controls.Add(lblTitle);
            content.Controls.Add(lblSub);

            if (SessionManager.CanManageProducts)
            {
                var btnAddFirst = new GradientButton
                {
                    Text = "+ Add First Product",
                    Location = new Point(22, 134),
                    Size = new Size(154, 34),
                    CornerRadius = 8,
                    GradientStart = UITheme.ElectricBlue,
                    GradientEnd = UITheme.PrimaryBlue,
                    Font = UITheme.FontBold
                };
                btnAddFirst.Click += (s, e) => NavigateToProductsRequested?.Invoke();

                var btnLoadDemo = new Button
                {
                    Text = "Load Sample Data",
                    Location = new Point(186, 134),
                    Size = new Size(152, 34)
                };
                UITheme.StyleSecondaryButton(btnLoadDemo);
                btnLoadDemo.Click += (s, e) =>
                {
                    if (new SampleDataService().LoadSampleData(out string msg))
                    {
                        RefreshDashboard();
                        UITheme.ShowToast(this, msg);
                    }
                    else
                    {
                        MessageBox.Show(msg, "Sample Data Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                content.Controls.Add(btnAddFirst);
                content.Controls.Add(btnLoadDemo);
            }

            host.Controls.Add(content);
            host.Resize += (s, e) =>
            {
                content.Location = new Point(
                    Math.Max(0, (host.Width - content.Width) / 2),
                    Math.Max(0, (host.Height - content.Height) / 2));
            };
            return host;
        }

        private void PaintKpiIcon(Graphics g, string kind, Color accent)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle circle = new Rectangle(4, 4, 44, 44);
            using (SolidBrush softFill = new SolidBrush(Color.FromArgb(42, accent)))
            using (Pen glowRing = new Pen(Color.FromArgb(175, accent), 1.8f))
            {
                g.FillEllipse(softFill, circle);
                g.DrawEllipse(glowRing, circle);
            }

            if (kind == "CUBE")
            {
                UITheme.DrawIsometricCube(g, new RectangleF(13, 13, 26, 26), glowing: false);
            }
            else if (kind == "WAREHOUSE")
            {
                using (SolidBrush b = new SolidBrush(accent))
                {
                    g.FillPolygon(b, new[] { new PointF(26, 13), new PointF(38, 22), new PointF(14, 22) });
                    g.FillRectangle(b, 16, 22, 20, 15);
                }
                using (SolidBrush door = new SolidBrush(Color.FromArgb(14, 28, 52)))
                {
                    g.FillRectangle(door, 22, 27, 8, 10);
                }
            }
            else if (kind == "WARNING")
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 158, 11)))
                {
                    g.FillPolygon(b, new[] { new PointF(26, 12), new PointF(39, 35), new PointF(13, 35) });
                }
                // DPI-independent vector exclamation mark centered inside the warning triangle
                using (Pen bangStem = new Pen(Color.FromArgb(24, 18, 8), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                using (SolidBrush bangDot = new SolidBrush(Color.FromArgb(24, 18, 8)))
                {
                    g.DrawLine(bangStem, 26f, 19.5f, 26f, 27.5f);
                    g.FillEllipse(bangDot, 24.5f, 30.2f, 3f, 3f);
                }
            }
            else
            {
                using (Font f = new Font("Segoe UI", 21F, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush white = new SolidBrush(Color.White))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("₱", f, white, new RectangleF(4, 4, 44, 44), sf);
                }
            }
        }

        private Panel CreateLegendRow(string text, Color dotColor, int x, int y, out Label countLabel)
        {
            var row = new Panel { Location = new Point(x, y), Size = new Size(165, 24), BackColor = Color.Transparent };
            row.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(dotColor))
                {
                    e.Graphics.FillEllipse(b, 2, 7, 10, 10);
                }
            };

            var lblName = new Label
            {
                Text = text,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(18, 4),
                AutoSize = true
            };

            countLabel = new Label
            {
                Text = "0",
                Font = UITheme.FontBold,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(115, 3),
                AutoSize = true
            };

            row.Controls.Add(lblName);
            row.Controls.Add(countLabel);
            return row;
        }

        private GradientButton CreateQuickActionTile(string text, Color gradStart, Color gradEnd)
        {
            return new GradientButton
            {
                Text = text,
                Dock = DockStyle.Fill,
                Margin = new Padding(4),
                CornerRadius = 10,
                GradientStart = gradStart,
                GradientEnd = gradEnd,
                Font = UITheme.FontBold
            };
        }

        public void ApplyTheme()
        {
            UITheme.ApplyThemeRecursive(this);
            _lblWelcome.ForeColor = UITheme.TextPrimary;
            _lblWelcomeSub.ForeColor = UITheme.TextMuted;
            _lblAdminName.ForeColor = UITheme.TextPrimary;
            _lblDateTime.ForeColor = UITheme.TextMuted;

            _lblTotalProductsValue.ForeColor = UITheme.TextPrimary;
            _lblTotalStockValue.ForeColor = UITheme.TextPrimary;
            _lblLowStockValue.ForeColor = UITheme.TextPrimary;
            _lblTotalValueAmount.ForeColor = UITheme.TextPrimary;

            _donutChart.Invalidate();
            Invalidate(true);
            RefreshDashboard();
        }

        public void RefreshDashboard()
        {
            try
            {
                _lblDateTime.Text = DateTime.Now.ToString("MMM dd, yyyy  •  hh:mm tt");
                if (SessionManager.CurrentUser != null)
                {
                    _lblAdminName.Text = $"{SessionManager.CurrentUser.FullName} ({SessionManager.CurrentUser.Role})";
                }

                // 1. Load live KPI metrics (with smooth 60 FPS count-up easing when visible)
                DashboardSummary summary = _txRepo.GetDashboardSummary();
                _lblTotalProductsMeta.Text = $"{summary.TotalCategories} categories";
                _lblTotalStockMeta.Text = "Units on hand";
                _lblTotalValueMeta.Text = $"{summary.TodayTransactionsCount} moves today";
                AnimateKpiValues(summary.TotalProducts, summary.TotalUnitsInStock, summary.LowStockCount, summary.TotalInventoryValue);

                // 2. Update Donut Chart + Legend
                int outCount = summary.OutOfStockCount;
                int lowOnly = Math.Max(0, summary.LowStockCount - summary.OutOfStockCount);
                int inStock = Math.Max(0, summary.TotalProducts - summary.LowStockCount);

                _donutChart.SetData(inStock, lowOnly, outCount);
                _lblLegendInStock.Text = inStock.ToString();
                _lblLegendLowStock.Text = lowOnly.ToString();
                _lblLegendOutStock.Text = outCount.ToString();

                _lblInfoSummary.Text = summary.LowStockCount > 0
                    ? $"You currently have {summary.LowStockCount} low-stock item(s) across {summary.TotalProducts} products."
                    : $"All {summary.TotalProducts} products are currently healthy and above reorder thresholds.";

                // 3. Populate Category Filter
                _suppressFilters = true;
                int prevCatId = (_cboCategory.SelectedItem as Category)?.CategoryID ?? 0;
                List<Category> cats = _categoryRepo.GetAllCategories();
                _cboCategory.Items.Clear();
                _cboCategory.Items.Add(new Category(0, "All Categories"));
                foreach (var c in cats) _cboCategory.Items.Add(c);
                _cboCategory.SelectedIndex = 0;
                for (int i = 0; i < _cboCategory.Items.Count; i++)
                {
                    if (((Category)_cboCategory.Items[i]!).CategoryID == prevCatId)
                    {
                        _cboCategory.SelectedIndex = i;
                        break;
                    }
                }
                _suppressFilters = false;

                ApplyInventoryFilter();
                LoadLowStockWatchlist();
                LoadRecentActivity();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error refreshing dashboard:\n{ex.Message}", "Dashboard Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyInventoryFilter()
        {
            if (_suppressFilters) return;

            string kw = _txtSearch.Text.Trim();
            int catId = (_cboCategory.SelectedItem as Category)?.CategoryID ?? 0;
            _filteredProducts = _productRepo.SearchProducts(kw, catId, "ALL");

            int totalPages = Math.Max(1, (int)Math.Ceiling(_filteredProducts.Count / (double)PageSize));
            if (_currentPage > totalPages) _currentPage = totalPages;
            if (_currentPage < 1) _currentPage = 1;

            RenderInventoryPage();
        }

        private void ChangePage(int delta)
        {
            int totalPages = Math.Max(1, (int)Math.Ceiling(_filteredProducts.Count / (double)PageSize));
            int next = _currentPage + delta;
            if (next >= 1 && next <= totalPages)
            {
                _currentPage = next;
                RenderInventoryPage();
            }
        }

        private void RenderInventoryPage()
        {
            int total = _filteredProducts.Count;
            bool isTrulyEmpty = total == 0
                && string.IsNullOrWhiteSpace(_txtSearch.Text)
                && ((_cboCategory.SelectedItem as Category)?.CategoryID ?? 0) == 0;
            _pnlEmptyState.Visible = isTrulyEmpty;
            _dgvInventory.Visible = !isTrulyEmpty;
            if (isTrulyEmpty) _pnlEmptyState.BringToFront();

            int totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            var pageItems = _filteredProducts.Skip((_currentPage - 1) * PageSize).Take(PageSize).ToList();

            _dgvInventory.Rows.Clear();
            _dgvInventory.Columns.Clear();

            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "SKU", HeaderText = "SKU", FillWeight = 14 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Product Name", FillWeight = 28 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 16 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Quantity",
                HeaderText = "Qty",
                FillWeight = 8,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = UITheme.FontBold }
            });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Price",
                HeaderText = "Price (₱)",
                FillWeight = 14,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 17 });
            _dgvInventory.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Actions",
                HeaderText = "Actions",
                FillWeight = 13,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter, ForeColor = UITheme.ElectricBlue, Font = UITheme.FontSmall }
            });

            foreach (var p in pageItems)
            {
                int idx = _dgvInventory.Rows.Add(
                    p.SKU,
                    p.ProductName,
                    p.CategoryName,
                    p.QuantityInStock,
                    p.UnitPrice.ToString("N2"),
                    p.StockStatus,
                    SessionManager.CanManageProducts ? "Edit | Del" : "View");
                _dgvInventory.Rows[idx].Tag = p;
            }

            int start = total == 0 ? 0 : ((_currentPage - 1) * PageSize) + 1;
            int end = Math.Min(_currentPage * PageSize, total);
            _lblPageInfo.Text = $"Showing {start} - {end} of {total} items";
            _btnCurrentPage.Text = _currentPage.ToString();
            _btnPrevPage.Enabled = _currentPage > 1;
            _btnNextPage.Enabled = _currentPage < totalPages;
        }

        private void DgvInventory_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            if (_dgvInventory.Columns[e.ColumnIndex].Name == "Status" && e.Value != null)
            {
                UITheme.PaintStatusPillCell(e, e.Value.ToString());
            }
        }

        private void DgvInventory_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || _dgvInventory.Columns[e.ColumnIndex].Name != "Actions") return;
            if (_dgvInventory.Rows[e.RowIndex].Tag is not Product p) return;

            // Determine whether user clicked left half ("Edit") or right half ("Del") of the Actions cell
            Rectangle cellRect = _dgvInventory.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
            Point cursorPos = _dgvInventory.PointToClient(Cursor.Position);
            bool clickedRightHalf = cursorPos.X > cellRect.X + (cellRect.Width / 2);

            if (clickedRightHalf && SessionManager.CanDeleteProducts)
            {
                ConfirmAndDeleteProduct(p);
            }
            else if (SessionManager.CanManageProducts)
            {
                NavigateToProductEditRequested?.Invoke(p.ProductID);
            }
            else
            {
                using (var dlg = new ProductDetailsDialog(p))
                {
                    dlg.ShowDialog(FindForm());
                }
            }
        }

        private void DeleteSelectedFromDashboard()
        {
            if (!SessionManager.CanDeleteProducts)
            {
                MessageBox.Show("Access denied: Only the Administrator can delete products.",
                    "Permission Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_dgvInventory.CurrentRow?.Tag is Product p)
            {
                ConfirmAndDeleteProduct(p);
            }
            else
            {
                MessageBox.Show("Select a product row in the Inventory List first to delete it.",
                    "Select Product", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void ConfirmAndDeleteProduct(Product p)
        {
            if (!SessionManager.CanDeleteProducts)
            {
                MessageBox.Show("Access denied: Only the Administrator can delete products.",
                    "Permission Denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult confirm = MessageBox.Show(
                $"Delete '{p.ProductName}' ({p.SKU}) from inventory?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm == DialogResult.Yes)
            {
                try
                {
                    _productRepo.DeleteProduct(p.ProductID);
                    RefreshDashboard();
                    UITheme.ShowToast(this, $"Deleted '{p.ProductName}' ({p.SKU}).", ToastKind.Info);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error deleting product:\n{ex.Message}", "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void LoadLowStockWatchlist()
        {
            _pnlWatchlist.Controls.Clear();
            var lowItems = _productRepo.GetLowStockProducts().Take(2).ToList();

            if (lowItems.Count == 0)
            {
                var lblOk = new Label
                {
                    Text = "All stock levels are healthy ✓",
                    UseMnemonic = false,
                    Font = UITheme.FontBold,
                    ForeColor = UITheme.TealGlow,
                    BackColor = Color.Transparent,
                    Location = new Point(2, 18),
                    AutoSize = true
                };
                var lblHint = new Label
                {
                    Text = "Items at or below reorder level appear here for 1-click restock.",
                    UseMnemonic = false,
                    Font = UITheme.FontSmall,
                    ForeColor = UITheme.TextMuted,
                    BackColor = Color.Transparent,
                    Location = new Point(2, 42),
                    MaximumSize = new Size(Math.Max(220, _pnlWatchlist.Width - 12), 0),
                    AutoSize = true
                };
                _pnlWatchlist.Controls.Add(lblOk);
                _pnlWatchlist.Controls.Add(lblHint);
                return;
            }

            int y = 2;
            foreach (var item in lowItems)
            {
                int productId = item.ProductID;
                bool isOut = item.QuantityInStock == 0;
                Color badgeCol = isOut ? UITheme.DangerRed : UITheme.WarningAmber;

                var row = new Panel
                {
                    Location = new Point(0, y),
                    Size = new Size(Math.Max(240, _pnlWatchlist.Width - 4), 42),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    BackColor = UITheme.IsDarkMode ? Color.FromArgb(20, 29, 46) : Color.FromArgb(248, 250, 252)
                };
                row.Paint += (s, e) =>
                {
                    using Pen border = new Pen(UITheme.BorderSubtle, 1f);
                    e.Graphics.DrawRectangle(border, 0, 0, row.Width - 1, row.Height - 1);
                    using SolidBrush stripe = new SolidBrush(badgeCol);
                    e.Graphics.FillRectangle(stripe, 0, 0, 3, row.Height);
                };

                var lblName = new Label
                {
                    Text = item.ProductName,
                    UseMnemonic = false,
                    Font = UITheme.FontBold,
                    ForeColor = UITheme.TextPrimary,
                    BackColor = Color.Transparent,
                    Location = new Point(10, 4),
                    Size = new Size(Math.Max(110, row.Width - 102), 18),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    AutoEllipsis = true
                };

                var lblStock = new Label
                {
                    Text = isOut ? $"{item.SKU}  •  Out of Stock" : $"{item.SKU}  •  {item.QuantityInStock} left (min {item.ReorderLevel})",
                    UseMnemonic = false,
                    Font = new Font("Segoe UI", 7.75F, FontStyle.Regular),
                    ForeColor = badgeCol,
                    BackColor = Color.Transparent,
                    Location = new Point(10, 22),
                    Size = new Size(Math.Max(110, row.Width - 102), 16),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    AutoEllipsis = true
                };

                var btnRestock = new Button
                {
                    Text = "Restock",
                    Size = new Size(76, 26),
                    Location = new Point(row.Width - 82, 8),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    Padding = new Padding(0)
                };
                UITheme.StyleSecondaryButton(btnRestock);
                btnRestock.Font = UITheme.FontSmall;
                btnRestock.Click += (s, e) => NavigateToRestockProductRequested?.Invoke(productId);

                row.Controls.Add(lblName);
                row.Controls.Add(lblStock);
                row.Controls.Add(btnRestock);
                _pnlWatchlist.Controls.Add(row);
                y += 48;
            }
        }

        private void LoadRecentActivity()
        {
            _pnlActivityList.Controls.Clear();

            // Permission Matrix: Admin sees all recent activity; User sees only their own activities
            // (enforced inside ActivityLogRepository.GetActivities).
            List<ActivityLog> logs = _activityRepo.GetActivities(maxRows: 3);

            if (logs.Count == 0)
            {
                var lblEmpty = new Label
                {
                    Text = "No recent activity yet. Add products, categories, suppliers, or record stock movements.",
                    Font = UITheme.FontSmall,
                    ForeColor = UITheme.TextMuted,
                    BackColor = Color.Transparent,
                    Location = new Point(4, 18),
                    AutoSize = true
                };
                _pnlActivityList.Controls.Add(lblEmpty);
                return;
            }

            int y = 6;
            foreach (var log in logs)
            {
                Color dotColor = UITheme.ElectricBlue;
                if (log.Action.Contains("Added") || log.Action.Contains("Received") || log.Action.Contains("Backup"))
                    dotColor = UITheme.TealGlow;
                else if (log.Action.Contains("Updated") || log.Action.Contains("Released") || log.Action.Contains("Restored"))
                    dotColor = UITheme.WarningAmber;
                else if (log.Action.Contains("Deleted") || log.Action.Contains("Cleared"))
                    dotColor = UITheme.DangerRed;

                var row = new Panel
                {
                    Location = new Point(0, y),
                    Size = new Size(_pnlActivityList.Width - 6, 28),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    BackColor = Color.Transparent
                };
                row.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (SolidBrush b = new SolidBrush(dotColor))
                    {
                        e.Graphics.FillEllipse(b, 4, 9, 9, 9);
                    }
                };

                var lblDesc = new Label
                {
                    Text = $"{log.Action}: {log.RelatedRecord}",
                    Font = UITheme.FontSmall,
                    ForeColor = UITheme.TextPrimary,
                    BackColor = Color.Transparent,
                    Location = new Point(22, 5),
                    AutoSize = true
                };

                var lblTime = new Label
                {
                    Text = log.ActivityDate.ToString("MMM dd, yyyy  •  hh:mm tt"),
                    Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                    ForeColor = UITheme.TextMuted,
                    BackColor = Color.Transparent,
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    Location = new Point(row.Width - 175, 5),
                    AutoSize = true
                };

                row.Controls.Add(lblDesc);
                row.Controls.Add(lblTime);
                _pnlActivityList.Controls.Add(row);
                y += 30;
            }
        }

        private void AnimateKpiValues(int products, int stock, int lowStock, decimal totalVal)
        {
            if (!IsHandleCreated || !Visible || (products == 0 && stock == 0 && lowStock == 0 && totalVal == 0m && !_hasAnimatedOnce))
            {
                _kpiAnimTimer?.Stop();
                _kpiTargetProducts = products;
                _kpiTargetStock = stock;
                _kpiTargetLow = lowStock;
                _kpiTargetValue = totalVal;
                _lblTotalProductsValue.Text = products.ToString("N0");
                _lblTotalStockValue.Text = stock.ToString("N0");
                _lblLowStockValue.Text = lowStock.ToString("N0");
                _lblTotalValueAmount.Text = UITheme.FormatCurrency(totalVal);
                return;
            }

            _kpiStartProducts = _hasAnimatedOnce ? _kpiTargetProducts : 0;
            _kpiStartStock = _hasAnimatedOnce ? _kpiTargetStock : 0;
            _kpiStartLow = _hasAnimatedOnce ? _kpiTargetLow : 0;
            _kpiStartValue = _hasAnimatedOnce ? _kpiTargetValue : 0m;

            _kpiTargetProducts = products;
            _kpiTargetStock = stock;
            _kpiTargetLow = lowStock;
            _kpiTargetValue = totalVal;
            _hasAnimatedOnce = true;

            if (_kpiStartProducts == _kpiTargetProducts &&
                _kpiStartStock == _kpiTargetStock &&
                _kpiStartLow == _kpiTargetLow &&
                _kpiStartValue == _kpiTargetValue)
            {
                _lblTotalProductsValue.Text = products.ToString("N0");
                _lblTotalStockValue.Text = stock.ToString("N0");
                _lblLowStockValue.Text = lowStock.ToString("N0");
                _lblTotalValueAmount.Text = UITheme.FormatCurrency(totalVal);
                return;
            }

            _kpiAnimStep = 0f;
            if (_kpiAnimTimer == null)
            {
                _kpiAnimTimer = new System.Windows.Forms.Timer { Interval = 16 };
                _kpiAnimTimer.Tick += (s, e) =>
                {
                    _kpiAnimStep = Math.Min(1f, _kpiAnimStep + 0.048f);
                    float inv = 1f - _kpiAnimStep;
                    float eased = 1f - (inv * inv * inv);

                    int curP = (int)Math.Round(_kpiStartProducts + (_kpiTargetProducts - _kpiStartProducts) * eased);
                    int curS = (int)Math.Round(_kpiStartStock + (_kpiTargetStock - _kpiStartStock) * eased);
                    int curL = (int)Math.Round(_kpiStartLow + (_kpiTargetLow - _kpiStartLow) * eased);
                    decimal curV = _kpiStartValue + (_kpiTargetValue - _kpiStartValue) * (decimal)eased;

                    _lblTotalProductsValue.Text = curP.ToString("N0");
                    _lblTotalStockValue.Text = curS.ToString("N0");
                    _lblLowStockValue.Text = curL.ToString("N0");
                    _lblTotalValueAmount.Text = UITheme.FormatCurrency(curV);

                    if (_kpiAnimStep >= 1f)
                    {
                        _lblTotalProductsValue.Text = _kpiTargetProducts.ToString("N0");
                        _lblTotalStockValue.Text = _kpiTargetStock.ToString("N0");
                        _lblLowStockValue.Text = _kpiTargetLow.ToString("N0");
                        _lblTotalValueAmount.Text = UITheme.FormatCurrency(_kpiTargetValue);
                        _kpiAnimTimer.Stop();
                    }
                };
            }
            _kpiAnimTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _kpiAnimTimer?.Stop();
                _kpiAnimTimer?.Dispose();
                _kpiAnimTimer = null;
            }
            base.Dispose(disposing);
        }
    }
}
