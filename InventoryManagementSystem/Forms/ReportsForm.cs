using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Models;
using InventoryManagementSystem.Security;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    public class ReportsForm : UserControl
    {
        private readonly ProductRepository _productRepo = new ProductRepository();
        private readonly CategoryRepository _categoryRepo = new CategoryRepository();
        private readonly SupplierRepository _supplierRepo = new SupplierRepository();
        private readonly StockTransactionRepository _txRepo = new StockTransactionRepository();

        private ComboBox _cboReportType = null!;
        private ComboBox _cboCategory = null!;
        private ComboBox _cboSupplier = null!;
        private ComboBox _cboProduct = null!;
        private DateTimePicker _dtpFrom = null!;
        private DateTimePicker _dtpTo = null!;
        private Panel _pnlDateFilters = null!;

        private Label _lblSummaryMetric1 = null!;
        private Label _lblSummaryMetric2 = null!;
        private Label _lblSummaryMetric3 = null!;

        private DataGridView _dgvReport = null!;
        private bool _suppressEvents = false;
        private int _printRowIndex = 0;
        private int _printPageNumber = 1;

        public ReportsForm()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Dock = DockStyle.Fill;
            Padding = new Padding(18, 14, 18, 16);

            InitializeLayout();
        }

        private void InitializeLayout()
        {
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Color.Transparent
            };
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 136F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var filterCard = UITheme.CreateCardPanel();
            filterCard.Dock = DockStyle.Fill;
            filterCard.Margin = new Padding(0, 0, 0, 12);

            filterCard.Controls.Add(new Label
            {
                Text = "Reports & Analytics",
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(16, 10),
                AutoSize = true
            });

            // Row 1 inside filterCard: FlowLayoutPanel prevents "Report:", "Category:", "Supplier:" from ever overlapping ComboBoxes at High-DPI
            var topFilterRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Location = new Point(14, 38),
                Margin = new Padding(0)
            };

            topFilterRow.Controls.Add(new Label
            {
                Text = "Report:",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 5, 6, 0),
                AutoSize = true
            });

            _cboReportType = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Size = new Size(242, 27),
                Margin = new Padding(0, 1, 16, 0)
            };
            UITheme.StyleComboBox(_cboReportType);
            _cboReportType.Items.AddRange(new object[]
            {
                "1. Current Inventory Report",
                "2. Low-Stock Report",
                "3. Out-of-Stock Report",
                "4. Stock-In Report",
                "5. Stock-Out Report",
                "6. Stock Movement History"
            });
            if (SessionManager.CanViewValuationReport)
            {
                _cboReportType.Items.Add("7. Inventory Value Summary");
            }
            _cboReportType.SelectedIndex = 0;
            _cboReportType.SelectedIndexChanged += (s, e) =>
            {
                bool isTxReport = _cboReportType.SelectedIndex >= 3 && _cboReportType.SelectedIndex <= 5;
                _pnlDateFilters.Visible = isTxReport;
                GenerateReport();
            };
            topFilterRow.Controls.Add(_cboReportType);

            topFilterRow.Controls.Add(new Label
            {
                Text = "Category:",
                UseMnemonic = false,
                Font = UITheme.FontRegular,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 5, 6, 0),
                AutoSize = true
            });

            _cboCategory = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Size = new Size(162, 27),
                Margin = new Padding(0, 1, 16, 0)
            };
            UITheme.StyleComboBox(_cboCategory);
            _cboCategory.SelectedIndexChanged += (s, e) => GenerateReport();
            topFilterRow.Controls.Add(_cboCategory);

            topFilterRow.Controls.Add(new Label
            {
                Text = "Supplier:",
                UseMnemonic = false,
                Font = UITheme.FontRegular,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 5, 6, 0),
                AutoSize = true
            });

            _cboSupplier = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Size = new Size(162, 27),
                Margin = new Padding(0, 1, 0, 0)
            };
            UITheme.StyleComboBox(_cboSupplier);
            _cboSupplier.SelectedIndexChanged += (s, e) => GenerateReport();
            topFilterRow.Controls.Add(_cboSupplier);

            // Row 2 inside filterCard: Date Range + Product Filter (FlowLayoutPanel prevents "From:" / "To:" / "Product:" overlap)
            var dateFlow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Location = new Point(14, 78),
                BackColor = Color.Transparent,
                Visible = false,
                Margin = new Padding(0)
            };
            _pnlDateFilters = dateFlow;

            dateFlow.Controls.Add(new Label { Text = "From:", UseMnemonic = false, Font = UITheme.FontRegular, ForeColor = UITheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 5, 6, 0), AutoSize = true });
            _dtpFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = UITheme.FontRegular, Value = DateTime.Now.AddDays(-30), Size = new Size(124, 27), Margin = new Padding(0, 1, 14, 0) };
            UITheme.StyleDateTimePicker(_dtpFrom);
            _dtpFrom.ValueChanged += (s, e) => GenerateReport();
            dateFlow.Controls.Add(_dtpFrom);

            dateFlow.Controls.Add(new Label { Text = "To:", UseMnemonic = false, Font = UITheme.FontRegular, ForeColor = UITheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 5, 6, 0), AutoSize = true });
            _dtpTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = UITheme.FontRegular, Value = DateTime.Now, Size = new Size(124, 27), Margin = new Padding(0, 1, 16, 0) };
            UITheme.StyleDateTimePicker(_dtpTo);
            _dtpTo.ValueChanged += (s, e) => GenerateReport();
            dateFlow.Controls.Add(_dtpTo);

            dateFlow.Controls.Add(new Label { Text = "Product:", UseMnemonic = false, Font = UITheme.FontRegular, ForeColor = UITheme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 5, 6, 0), AutoSize = true });
            _cboProduct = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Size = new Size(200, 27), Margin = new Padding(0, 1, 0, 0) };
            UITheme.StyleComboBox(_cboProduct);
            _cboProduct.SelectedIndexChanged += (s, e) => GenerateReport();
            dateFlow.Controls.Add(_cboProduct);

            var btnPrintPdf = new GradientButton
            {
                Text = "Print / PDF",
                Size = new Size(132, 34),
                CornerRadius = 9,
                GradientStart = UITheme.ElectricBlue,
                GradientEnd = UITheme.PrimaryBlue,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(filterCard.Width - 300, 76)
            };
            btnPrintPdf.Click += BtnPrintPreview_Click;

            var btnExportCsv = new GradientButton
            {
                Text = "Export CSV",
                Size = new Size(132, 34),
                CornerRadius = 9,
                GradientStart = UITheme.TealGlow,
                GradientEnd = UITheme.SuccessGreen,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(filterCard.Width - 158, 76)
            };
            btnExportCsv.Click += BtnExportCsv_Click;

            filterCard.Controls.Add(topFilterRow);
            filterCard.Controls.Add(_pnlDateFilters);
            filterCard.Controls.Add(btnPrintPdf);
            filterCard.Controls.Add(btnExportCsv);

            // Summary Row
            var summaryCard = UITheme.CreateCardPanel();
            summaryCard.Dock = DockStyle.Fill;
            summaryCard.Margin = new Padding(0, 0, 0, 12);

            var summaryFlow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Location = new Point(16, 10)
            };

            _lblSummaryMetric1 = new Label { Text = "Records: 0", UseMnemonic = false, Font = UITheme.FontBold, ForeColor = UITheme.TextPrimary, BackColor = Color.Transparent, Margin = new Padding(0, 0, 44, 0), AutoSize = true };
            _lblSummaryMetric2 = new Label { Text = "Total Units: 0", UseMnemonic = false, Font = UITheme.FontBold, ForeColor = UITheme.ElectricBlue, BackColor = Color.Transparent, Margin = new Padding(0, 0, 44, 0), AutoSize = true };
            _lblSummaryMetric3 = new Label { Text = "Total Value: ₱0.00", UseMnemonic = false, Font = UITheme.FontBold, ForeColor = UITheme.TealGlow, BackColor = Color.Transparent, Margin = new Padding(0), AutoSize = true };

            summaryFlow.Controls.Add(_lblSummaryMetric1);
            summaryFlow.Controls.Add(_lblSummaryMetric2);
            summaryFlow.Controls.Add(_lblSummaryMetric3);
            summaryCard.Controls.Add(summaryFlow);

            var gridCard = UITheme.CreateCardPanel();
            gridCard.Dock = DockStyle.Fill;

            _dgvReport = new DataGridView { Dock = DockStyle.Fill };
            UITheme.StyleDataGridView(_dgvReport);
            _dgvReport.CellPainting += DgvReport_CellPainting;
            _dgvReport.CellFormatting += DgvReport_CellFormatting;

            gridCard.Controls.Add(_dgvReport);

            mainLayout.Controls.Add(filterCard, 0, 0);
            mainLayout.Controls.Add(summaryCard, 0, 1);
            mainLayout.Controls.Add(gridCard, 0, 2);
            Controls.Add(mainLayout);
        }

        public void ApplyTheme()
        {
            UITheme.ApplyThemeRecursive(this);
            Invalidate(true);
        }

        public void RefreshData()
        {
            try
            {
                _suppressEvents = true;

                _cboCategory.Items.Clear();
                _cboCategory.Items.Add(new Category(0, "All Categories"));
                foreach (var c in _categoryRepo.GetAllCategories()) _cboCategory.Items.Add(c);
                _cboCategory.SelectedIndex = 0;

                _cboSupplier.Items.Clear();
                _cboSupplier.Items.Add(new Supplier(0, "All Suppliers"));
                foreach (var s in _supplierRepo.GetAllSuppliers()) _cboSupplier.Items.Add(s);
                _cboSupplier.SelectedIndex = 0;

                _cboProduct.Items.Clear();
                _cboProduct.Items.Add(new Product { ProductID = 0, SKU = "ALL", ProductName = "All Products" });
                foreach (var p in _productRepo.SearchProducts()) _cboProduct.Items.Add(p);
                _cboProduct.DisplayMember = "ProductName";
                _cboProduct.SelectedIndex = 0;

                _suppressEvents = false;
                GenerateReport();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading reports:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void GenerateReport()
        {
            if (_suppressEvents) return;

            int catId = (_cboCategory.SelectedItem as Category)?.CategoryID ?? 0;
            int supId = (_cboSupplier.SelectedItem as Supplier)?.SupplierID ?? 0;
            int prodId = (_cboProduct.SelectedItem as Product)?.ProductID ?? 0;

            _dgvReport.Rows.Clear();
            _dgvReport.Columns.Clear();

            switch (_cboReportType.SelectedIndex)
            {
                case 0: // Current Inventory Report
                    RenderProductReport(_productRepo.SearchProducts("", catId, "ALL", supId));
                    break;
                case 1: // Low-Stock Report (Qty > 0 and <= ReorderLevel)
                    RenderProductReport(_productRepo.SearchProducts("", catId, "LOW_STOCK", supId));
                    break;
                case 2: // Out-of-Stock Report (Qty == 0)
                    RenderProductReport(_productRepo.SearchProducts("", catId, "OUT_OF_STOCK", supId));
                    break;
                case 3: // Stock-In Report
                    RenderTransactionReport(_txRepo.GetTransactions(_dtpFrom.Value, _dtpTo.Value, "IN", catId, "", 1000, prodId, supId));
                    break;
                case 4: // Stock-Out Report
                    RenderTransactionReport(_txRepo.GetTransactions(_dtpFrom.Value, _dtpTo.Value, "OUT", catId, "", 1000, prodId, supId));
                    break;
                case 5: // Stock Movement History
                    RenderTransactionReport(_txRepo.GetTransactions(_dtpFrom.Value, _dtpTo.Value, "ALL", catId, "", 1000, prodId, supId));
                    break;
                case 6: // Inventory Value Summary (grouped by Category)
                    RenderValueSummaryReport(_productRepo.SearchProducts("", catId, "ALL", supId));
                    break;
            }
        }

        private void RenderProductReport(List<Product> products)
        {
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "SKU", HeaderText = "SKU", FillWeight = 14 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductName", HeaderText = "Product Name", FillWeight = 26 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 16 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Supplier", HeaderText = "Supplier", FillWeight = 16 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cost", HeaderText = "Cost (₱)", FillWeight = 12, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Price", HeaderText = "Price (₱)", FillWeight = 12, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "Qty", FillWeight = 10, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = UITheme.FontBold } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalValue", HeaderText = "Value (₱)", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight, Font = UITheme.FontBold } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 16 });

            int totalUnits = 0;
            decimal totalValue = 0m;
            foreach (var p in products)
            {
                totalUnits += p.QuantityInStock;
                totalValue += p.TotalStockValue;
                _dgvReport.Rows.Add(p.SKU, p.ProductName, p.CategoryName, p.SupplierName,
                    p.PurchasePrice.ToString("N2"), p.UnitPrice.ToString("N2"),
                    p.QuantityInStock, p.TotalStockValue.ToString("N2"), p.StockStatus);
            }

            _lblSummaryMetric1.Text = $"Products: {products.Count:N0}";
            _lblSummaryMetric2.Text = $"Total Units: {totalUnits:N0}";
            _lblSummaryMetric3.Text = $"Total Value: {UITheme.FormatCurrency(totalValue)}";
        }

        private void RenderTransactionReport(List<StockTransaction> movements)
        {
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "TxID", HeaderText = "ID", FillWeight = 8 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "Date", FillWeight = 17 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Type", HeaderText = "Type", FillWeight = 10 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "SKU", HeaderText = "SKU", FillWeight = 14 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Product", HeaderText = "Product", FillWeight = 24 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Supplier", HeaderText = "Supplier", FillWeight = 16 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Qty", HeaderText = "Qty", FillWeight = 10, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Before", HeaderText = "Before", FillWeight = 9, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "After", HeaderText = "After", FillWeight = 9, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = UITheme.FontBold } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Ref", HeaderText = "Reference", FillWeight = 14 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Remarks", HeaderText = "Notes", FillWeight = 20 });

            int totalIn = 0, totalOut = 0;
            foreach (var tx in movements)
            {
                if (tx.TransactionType == "IN") totalIn += tx.Quantity;
                else totalOut += tx.Quantity;

                string qtyText = tx.TransactionType == "IN" ? $"+{tx.Quantity}" : $"-{tx.Quantity}";
                _dgvReport.Rows.Add(tx.TransactionID, tx.TransactionDate.ToString("yyyy-MM-dd HH:mm"), tx.TransactionType,
                    tx.SKU, tx.ProductName, tx.SupplierName, qtyText, tx.PreviousStock, tx.NewStock, tx.ReferenceNo, tx.Remarks);
            }

            _lblSummaryMetric1.Text = $"Transactions: {movements.Count:N0}";
            _lblSummaryMetric2.Text = $"Stock In: +{totalIn:N0}";
            _lblSummaryMetric3.Text = $"Stock Out: -{totalOut:N0}";
        }

        private void RenderValueSummaryReport(List<Product> products)
        {
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "Category", HeaderText = "Category", FillWeight = 26 });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "ProductCount", HeaderText = "Products", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalUnits", HeaderText = "Total Units", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter, Font = UITheme.FontBold } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalCost", HeaderText = "Total Cost (₱)", FillWeight = 18, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "TotalRetail", HeaderText = "Total Value (₱)", FillWeight = 18, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight, Font = UITheme.FontBold } });
            _dgvReport.Columns.Add(new DataGridViewTextBoxColumn { Name = "LowStock", HeaderText = "Low / Out", FillWeight = 14, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });

            var grouped = products.GroupBy(p => p.CategoryName).OrderBy(g => g.Key);
            int grandUnits = 0;
            decimal grandValue = 0m;
            decimal grandCost = 0m;

            foreach (var grp in grouped)
            {
                int units = grp.Sum(p => p.QuantityInStock);
                decimal cost = grp.Sum(p => p.TotalCostValue);
                decimal val = grp.Sum(p => p.TotalStockValue);
                int lowOrOut = grp.Count(p => p.QuantityInStock <= p.ReorderLevel);

                grandUnits += units;
                grandCost += cost;
                grandValue += val;

                _dgvReport.Rows.Add(grp.Key, grp.Count(), units, cost.ToString("N2"), val.ToString("N2"), lowOrOut);
            }

            _lblSummaryMetric1.Text = $"Categories: {grouped.Count():N0}";
            _lblSummaryMetric2.Text = $"Total Units: {grandUnits:N0} (Cost: {UITheme.FormatCurrency(grandCost)})";
            _lblSummaryMetric3.Text = $"Total Value: {UITheme.FormatCurrency(grandValue)}";
        }

        private void BtnExportCsv_Click(object? sender, EventArgs e)
        {
            if (_dgvReport.Rows.Count == 0)
            {
                MessageBox.Show("No rows to export.", "Empty Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string reportSlug = (_cboReportType.SelectedItem?.ToString() ?? "Report")
                .Replace(" ", "_").Replace(".", "").Replace("-", "_");

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Export Report to CSV";
                sfd.Filter = "CSV Files (*.csv)|*.csv";
                sfd.FileName = $"{reportSlug}_{DateTime.Now:yyyyMMdd_HHmm}.csv";

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        var sb = new StringBuilder();
                        var headers = new List<string>();
                        foreach (DataGridViewColumn col in _dgvReport.Columns)
                        {
                            if (col.Visible) headers.Add(EscapeCsv(col.HeaderText));
                        }
                        sb.AppendLine(string.Join(",", headers));

                        foreach (DataGridViewRow row in _dgvReport.Rows)
                        {
                            var cells = new List<string>();
                            foreach (DataGridViewColumn col in _dgvReport.Columns)
                            {
                                if (col.Visible)
                                {
                                    string val = row.Cells[col.Index].FormattedValue?.ToString() ?? string.Empty;
                                    cells.Add(EscapeCsv(val));
                                }
                            }
                            sb.AppendLine(string.Join(",", cells));
                        }

                        File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                        MessageBox.Show($"Report exported to:\n{sfd.FileName}", "Export Complete",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Failed to export CSV:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private static string EscapeCsv(string value)
        {
            if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
                return $"\"{value.Replace("\"", "\"\"")}\"";
            return value;
        }

        private void BtnPrintPreview_Click(object? sender, EventArgs e)
        {
            if (_dgvReport.Rows.Count == 0)
            {
                MessageBox.Show("No rows to print or save as PDF.", "Empty Report",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                string reportTitle = _cboReportType.SelectedItem?.ToString() ?? "Inventory Report";
                using var doc = new PrintDocument
                {
                    DocumentName = $"InventoryPro_{reportTitle}"
                };
                doc.DefaultPageSettings.Landscape = true;
                doc.DefaultPageSettings.Margins = new Margins(40, 40, 44, 44);

                doc.BeginPrint += (s, ev) =>
                {
                    _printRowIndex = 0;
                    _printPageNumber = 1;
                };
                doc.PrintPage += (s, ev) => RenderPrintPage(ev, reportTitle);

                using var preview = new PrintPreviewDialog
                {
                    Document = doc,
                    Text = $"Print / Save as PDF Preview — {reportTitle}",
                    Width = 1100,
                    Height = 760,
                    StartPosition = FormStartPosition.CenterParent,
                    ShowIcon = false
                };
                preview.ShowDialog(FindForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unable to open Print / PDF preview:\n{ex.Message}",
                    "Print Preview Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RenderPrintPage(PrintPageEventArgs e, string reportTitle)
        {
            Graphics g = e.Graphics!;
            Rectangle bounds = e.MarginBounds;
            float y = bounds.Top;

            var visibleCols = new List<DataGridViewColumn>();
            float totalWeight = 0f;
            foreach (DataGridViewColumn col in _dgvReport.Columns)
            {
                if (col.Visible)
                {
                    visibleCols.Add(col);
                    totalWeight += Math.Max(8f, col.FillWeight);
                }
            }
            if (visibleCols.Count == 0)
            {
                e.HasMorePages = false;
                return;
            }

            using var titleFont = new Font("Segoe UI", 14F, FontStyle.Bold);
            using var subFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            using var hdrFont = new Font("Segoe UI Semibold", 8.75F, FontStyle.Bold);
            using var cellFont = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            using var navyBrush = new SolidBrush(Color.FromArgb(15, 23, 42));
            using var blueBrush = new SolidBrush(Color.FromArgb(37, 99, 235));
            using var mutedBrush = new SolidBrush(Color.FromArgb(71, 85, 105));
            using var borderPen = new Pen(Color.FromArgb(203, 213, 225), 1f);

            // Page 1 Header Banner + Summary Bar
            if (_printPageNumber == 1)
            {
                g.FillRectangle(blueBrush, bounds.Left, y, 5, 42);
                g.DrawString("Inventory Pro — Inventory & Stock Management System", subFont, blueBrush, bounds.Left + 12, y);
                g.DrawString(reportTitle, titleFont, navyBrush, bounds.Left + 11, y + 15);

                string metaRight = $"Generated: {DateTime.Now:MMM dd, yyyy hh:mm tt}   |   By: {SessionManager.CurrentActorLabel}";
                SizeF metaSz = g.MeasureString(metaRight, subFont);
                g.DrawString(metaRight, subFont, mutedBrush, bounds.Right - metaSz.Width, y + 22);
                y += 50;

                // Summary Strip
                RectangleF sumBox = new RectangleF(bounds.Left, y, bounds.Width, 26);
                using (var sumFill = new SolidBrush(Color.FromArgb(241, 245, 249)))
                {
                    g.FillRectangle(sumFill, sumBox);
                    g.DrawRectangle(borderPen, sumBox.X, sumBox.Y, sumBox.Width, sumBox.Height);
                }
                string summaryLine = $"{_lblSummaryMetric1.Text}     •     {_lblSummaryMetric2.Text}" +
                                     (SessionManager.CanViewValuationReport ? $"     •     {_lblSummaryMetric3.Text}" : string.Empty);
                g.DrawString(summaryLine, hdrFont, navyBrush, bounds.Left + 10, y + 5);
                y += 36;
            }
            else
            {
                g.DrawString($"{reportTitle} (Continued)", hdrFont, mutedBrush, bounds.Left, y);
                y += 22;
            }

            // Table Column Headers
            float headerH = 26f;
            using (var thFill = new SolidBrush(Color.FromArgb(15, 23, 42)))
            {
                g.FillRectangle(thFill, bounds.Left, y, bounds.Width, headerH);
            }

            float colX = bounds.Left;
            var colWidths = new float[visibleCols.Count];
            for (int i = 0; i < visibleCols.Count; i++)
            {
                colWidths[i] = bounds.Width * (Math.Max(8f, visibleCols[i].FillWeight) / totalWeight);
                RectangleF hRect = new RectangleF(colX + 5, y + 4, colWidths[i] - 10, headerH - 8);
                g.DrawString(visibleCols[i].HeaderText, hdrFont, Brushes.White, hRect, new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                colX += colWidths[i];
            }
            y += headerH;

            // Table Rows
            float rowH = 23f;
            float maxBottom = bounds.Bottom - 24f;
            using var zebraBrush = new SolidBrush(Color.FromArgb(248, 250, 252));
            var cellFormat = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center };

            while (_printRowIndex < _dgvReport.Rows.Count)
            {
                if (y + rowH > maxBottom)
                {
                    DrawPrintFooter(g, bounds, subFont, mutedBrush, _printPageNumber);
                    _printPageNumber++;
                    e.HasMorePages = true;
                    return;
                }

                DataGridViewRow row = _dgvReport.Rows[_printRowIndex];
                if (_printRowIndex % 2 == 1)
                {
                    g.FillRectangle(zebraBrush, bounds.Left, y, bounds.Width, rowH);
                }

                float rx = bounds.Left;
                for (int i = 0; i < visibleCols.Count; i++)
                {
                    string val = row.Cells[visibleCols[i].Index].FormattedValue?.ToString() ?? string.Empty;
                    RectangleF cRect = new RectangleF(rx + 5, y, colWidths[i] - 10, rowH);
                    g.DrawString(val, cellFont, navyBrush, cRect, cellFormat);
                    rx += colWidths[i];
                }

                g.DrawLine(borderPen, bounds.Left, y + rowH, bounds.Right, y + rowH);
                y += rowH;
                _printRowIndex++;
            }

            DrawPrintFooter(g, bounds, subFont, mutedBrush, _printPageNumber);
            e.HasMorePages = false;
        }

        private static void DrawPrintFooter(Graphics g, Rectangle bounds, Font font, Brush brush, int pageNum)
        {
            string pageText = $"Page {pageNum}  •  Tip: Choose 'Microsoft Print to PDF' in the Print dialog to save as a PDF file.";
            g.DrawString(pageText, font, brush, bounds.Left, bounds.Bottom - 16);
        }

        private void DgvReport_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            if (_dgvReport.Columns[e.ColumnIndex].Name == "Status" && e.Value != null)
            {
                UITheme.PaintStatusPillCell(e, e.Value.ToString());
            }
        }

        private void DgvReport_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            string colName = _dgvReport.Columns[e.ColumnIndex].Name;
            if ((colName == "Type" || colName == "Qty") && _cboReportType.SelectedIndex >= 3 && _cboReportType.SelectedIndex <= 5 && e.Value != null)
            {
                string val = e.Value.ToString() ?? string.Empty;
                var cell = _dgvReport.Rows[e.RowIndex].Cells[e.ColumnIndex];
                cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                if (val == "IN" || val.StartsWith("+"))
                {
                    cell.Style.ForeColor = UITheme.TealGlow;
                    cell.Style.Font = UITheme.FontBold;
                }
                else if (val == "OUT" || val.StartsWith("-"))
                {
                    cell.Style.ForeColor = Color.FromArgb(251, 191, 36);
                    cell.Style.Font = UITheme.FontBold;
                }
            }
        }
    }
}
