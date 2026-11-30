using System;
using System.Drawing;
using System.Windows.Forms;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    /// <summary>
    /// Settings screen providing database Backup & Restore with integrity verification
    /// and live SQL Server connection/record diagnostics. High-DPI safe with UseMnemonic = false.
    /// </summary>
    public class SettingsForm : UserControl
    {
        private readonly BackupService _backupService = new BackupService();
        private readonly ProductRepository _productRepo = new ProductRepository();
        private readonly CategoryRepository _categoryRepo = new CategoryRepository();
        private readonly SupplierRepository _supplierRepo = new SupplierRepository();
        private readonly StockTransactionRepository _txRepo = new StockTransactionRepository();
        private readonly ActivityLogRepository _activityRepo = new ActivityLogRepository();

        private Label _lblTitle = null!;
        private Label _lblSubtitle = null!;
        private GlassCardPanel _backupCard = null!;
        private GlassCardPanel _restoreCard = null!;
        private GlassCardPanel _systemCard = null!;

        private Label _lblBackupStatus = null!;
        private Label _lblRestoreStatus = null!;
        private Label _lblServerInfo = null!;
        private Label _lblDatabaseInfo = null!;
        private Label _lblRecordCounts = null!;

        public event Action? DataRestored;

        public SettingsForm()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = UITheme.FontRegular;

            InitializeLayout();
        }

        private void InitializeLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(22, 14, 22, 16),
                BackColor = Color.Transparent,
                AutoScroll = true
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 240));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 208));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Header (FlowLayoutPanel + AutoSize row prevents title/subtitle overlap at 100%, 125%, or 150% Windows DPI)
            var headerPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, 6),
                Margin = new Padding(0)
            };
            _lblTitle = new Label
            {
                Text = "Settings & Data Backup",
                UseMnemonic = false,
                Font = UITheme.FontWelcome,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            _lblSubtitle = new Label
            {
                Text = "Create verified backups, restore inventory data safely, and inspect active SQL Server storage.",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Margin = new Padding(2, 0, 0, 0)
            };
            headerPanel.Controls.Add(_lblTitle);
            headerPanel.Controls.Add(_lblSubtitle);
            root.Controls.Add(headerPanel, 0, 0);

            // 1. Backup Card
            _backupCard = new GlassCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 8),
                Padding = new Padding(22, 16, 22, 16)
            };

            var lblBackupHeader = new Label
            {
                Text = "Create Inventory Backup",
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(22, 14),
                AutoSize = true
            };
            var lblBackupDesc = new Label
            {
                Text = "Exports all Categories, Suppliers, Products, Stock Transactions, and Activity Logs into a SHA-256 tamper-signed .json file or an AES-256-GCM password-encrypted .imsbak archive.",
                UseMnemonic = false,
                Font = UITheme.FontRegular,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(22, 46),
                MaximumSize = new Size(780, 0),
                AutoSize = true
            };
            var btnBackup = new GradientButton
            {
                Text = "Create Backup (.imsbak / .json)...",
                Location = new Point(22, 118),
                Size = new Size(242, 38),
                CornerRadius = 10,
                GradientStart = UITheme.ElectricBlue,
                GradientEnd = UITheme.PrimaryBlue
            };
            btnBackup.Click += BtnBackup_Click;

            _lblBackupStatus = new Label
            {
                Text = "Supports AES-256 encrypted (.imsbak) and SHA-256 signed (.json) backups.",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                BackColor = Color.Transparent,
                Location = new Point(278, 128),
                AutoSize = true
            };

            var tglAutoBackup = new ToggleSwitch
            {
                Checked = AppSettings.Current.AutoBackupOnClose,
                Location = new Point(22, 174)
            };
            tglAutoBackup.CheckedChanged += (s, e) =>
            {
                AppSettings.Current.AutoBackupOnClose = tglAutoBackup.Checked;
                AppSettings.Save();
            };

            var lblAutoBackup = new Label
            {
                Text = "Auto-backup when closing app (automatically keeps latest 5 rolling backups)",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(76, 176),
                AutoSize = true
            };

            var btnOpenAutoFolder = new Button
            {
                Text = "Open Auto-Backups",
                Location = new Point(660, 169),
                Size = new Size(156, 30)
            };
            UITheme.StyleSecondaryButton(btnOpenAutoFolder);
            btnOpenAutoFolder.Click += (s, e) =>
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = AppSettings.RollingBackupDirectory,
                        UseShellExecute = true
                    });
                }
                catch { }
            };

            _backupCard.Controls.Add(lblBackupHeader);
            _backupCard.Controls.Add(lblBackupDesc);
            _backupCard.Controls.Add(btnBackup);
            _backupCard.Controls.Add(_lblBackupStatus);
            _backupCard.Controls.Add(tglAutoBackup);
            _backupCard.Controls.Add(lblAutoBackup);
            _backupCard.Controls.Add(btnOpenAutoFolder);
            root.Controls.Add(_backupCard, 0, 1);

            // 2. Restore Card
            _restoreCard = new GlassCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 6, 0, 8),
                Padding = new Padding(22, 16, 22, 16)
            };

            var lblRestoreHeader = new Label
            {
                Text = "Restore from Backup",
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(22, 14),
                AutoSize = true
            };
            var lblRestoreDesc = new Label
            {
                Text = "Restores inventory tables from a SHA-256 signed .json or AES-256 encrypted .imsbak backup. Requires Administrator password re-verification and validates integrity signatures before modifying data.",
                UseMnemonic = false,
                Font = UITheme.FontRegular,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Location = new Point(22, 46),
                MaximumSize = new Size(780, 0),
                AutoSize = true
            };
            var btnRestore = new GradientButton
            {
                Text = "Restore Backup (.imsbak / .json)...",
                Location = new Point(22, 120),
                Size = new Size(242, 38),
                CornerRadius = 10,
                GradientStart = Color.FromArgb(245, 158, 11),
                GradientEnd = Color.FromArgb(180, 83, 9)
            };
            btnRestore.Click += BtnRestore_Click;

            _lblRestoreStatus = new Label
            {
                Text = "Protected by SHA-256 tamper verification + Admin password confirmation.",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.WarningAmber,
                BackColor = Color.Transparent,
                Location = new Point(278, 130),
                AutoSize = true
            };

            _restoreCard.Controls.Add(lblRestoreHeader);
            _restoreCard.Controls.Add(lblRestoreDesc);
            _restoreCard.Controls.Add(btnRestore);
            _restoreCard.Controls.Add(_lblRestoreStatus);
            root.Controls.Add(_restoreCard, 0, 2);

            // 3. System, Security & Database Diagnostics Card
            _systemCard = new GlassCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 6, 0, 0),
                Padding = new Padding(22, 16, 22, 16),
                MinimumSize = new Size(0, 228)
            };

            var sysStack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var lblSystemHeader = new Label
            {
                Text = "Security & Database Information",
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            _lblServerInfo = new Label
            {
                Text = $"SQL Server Instance: {DbConnection.ActiveServer}",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };

            _lblDatabaseInfo = new Label
            {
                Text = $"Database Name: {DbConnection.DatabaseName}  |  Security: PBKDF2-SHA256 + Single-Admin RBAC + AES-256 Backups",
                UseMnemonic = false,
                Font = UITheme.FontRegular,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            _lblRecordCounts = new Label
            {
                Text = "Loading record summary...",
                UseMnemonic = false,
                Font = UITheme.FontRegular,
                ForeColor = UITheme.ElectricBlue,
                BackColor = Color.Transparent,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 10)
            };

            var actionRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };

            var btnRefreshInfo = new Button
            {
                Text = "Refresh Status",
                Size = new Size(146, 32),
                Margin = new Padding(0, 0, 22, 0)
            };
            UITheme.StyleSecondaryButton(btnRefreshInfo);
            btnRefreshInfo.Click += (s, e) => RefreshData();

            var lblIdleCaption = new Label
            {
                Text = "Auto-Lock Session on Inactivity:",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 6, 8, 0),
                AutoSize = true
            };

            var cboIdleTimeout = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Size = new Size(156, 28),
                Margin = new Padding(0, 2, 0, 0)
            };
            UITheme.StyleComboBox(cboIdleTimeout);
            cboIdleTimeout.Items.AddRange(new object[]
            {
                "Off (Never)",
                "5 minutes",
                "10 minutes",
                "15 minutes",
                "30 minutes"
            });
            cboIdleTimeout.SelectedIndex = AppSettings.Current.IdleTimeoutMinutes switch
            {
                0 => 0,
                5 => 1,
                10 => 2,
                30 => 4,
                _ => 3
            };
            cboIdleTimeout.SelectedIndexChanged += (s, e) =>
            {
                AppSettings.Current.IdleTimeoutMinutes = cboIdleTimeout.SelectedIndex switch
                {
                    0 => 0,
                    1 => 5,
                    2 => 10,
                    4 => 30,
                    _ => 15
                };
                AppSettings.Save();
            };

            actionRow.Controls.Add(btnRefreshInfo);
            actionRow.Controls.Add(lblIdleCaption);
            actionRow.Controls.Add(cboIdleTimeout);

            sysStack.Controls.Add(lblSystemHeader);
            sysStack.Controls.Add(_lblServerInfo);
            sysStack.Controls.Add(_lblDatabaseInfo);
            sysStack.Controls.Add(_lblRecordCounts);
            sysStack.Controls.Add(actionRow);
            _systemCard.Controls.Add(sysStack);
            root.Controls.Add(_systemCard, 0, 3);

            Controls.Add(root);
        }

        public void RefreshData()
        {
            try
            {
                int products = _productRepo.SearchProducts().Count;
                int categories = _categoryRepo.GetAllCategories().Count;
                int suppliers = _supplierRepo.GetAllSuppliers().Count;
                int transactions = _txRepo.GetTransactions(maxRows: 5000).Count;
                int activities = _activityRepo.GetActivities(maxRows: 5000).Count;

                _lblServerInfo.Text = $"SQL Server Instance: {DbConnection.ActiveServer}";
                _lblRecordCounts.Text = $"Active Records:  {products} Products   |   {categories} Categories   |   {suppliers} Suppliers   |   {transactions} Stock Transactions   |   {activities} Activity Logs";
            }
            catch (Exception ex)
            {
                _lblRecordCounts.Text = $"Unable to read database statistics: {ex.Message}";
            }
        }

        private void BtnBackup_Click(object? sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Save Inventory Database Backup";
                sfd.Filter = "Encrypted Backup - AES-256 (*.imsbak)|*.imsbak|Signed JSON Backup (*.json)|*.json";
                sfd.FilterIndex = 1;
                sfd.FileName = $"InventoryBackup_{DateTime.Now:yyyyMMdd_HHmm}.imsbak";

                if (sfd.ShowDialog(this) != DialogResult.OK)
                    return;

                string? passphrase = null;
                if (sfd.FileName.EndsWith(".imsbak", StringComparison.OrdinalIgnoreCase))
                {
                    if (!ConfirmPasswordDialog.PromptBackupPassphrase(FindForm(), creatingNewBackup: true, out string entered))
                        return;
                    passphrase = entered;
                }

                bool ok = _backupService.CreateBackup(sfd.FileName, out string msg, passphrase);
                if (ok)
                {
                    _lblBackupStatus.Text = $"Last backup saved & verified: {DateTime.Now:MMM dd, yyyy h:mm tt}";
                    _lblBackupStatus.ForeColor = UITheme.SuccessGreen;
                    RefreshData();
                    MessageBox.Show(msg, "Backup Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    _lblBackupStatus.Text = "Backup failed. See error details.";
                    _lblBackupStatus.ForeColor = UITheme.DangerRed;
                    MessageBox.Show(msg, "Backup Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnRestore_Click(object? sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Select Inventory Backup File to Restore";
                ofd.Filter = "All Supported Backups (*.imsbak;*.json)|*.imsbak;*.json|Encrypted Backup (*.imsbak)|*.imsbak|Signed JSON Backup (*.json)|*.json";

                if (ofd.ShowDialog(this) != DialogResult.OK)
                    return;

                string? passphrase = null;
                if (BackupService.IsEncryptedBackupFile(ofd.FileName))
                {
                    if (!ConfirmPasswordDialog.PromptBackupPassphrase(FindForm(), creatingNewBackup: false, out string entered))
                        return;
                    passphrase = entered;
                }

                if (!_backupService.ValidateBackupFile(ofd.FileName, out InventoryBackupData? preview, out string error, passphrase) || preview == null)
                {
                    _lblRestoreStatus.Text = "Selected backup file failed validation. Existing data was not modified.";
                    _lblRestoreStatus.ForeColor = UITheme.DangerRed;
                    MessageBox.Show($"Cannot restore from this file:\n\n{error}", "Backup Verification Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Require live Administrator password re-authentication before overwriting database tables
                if (!ConfirmPasswordDialog.VerifyCurrentUser(FindForm(), "restore and overwrite database records"))
                {
                    return;
                }

                string sigStatus = string.IsNullOrWhiteSpace(preview.IntegrityHash) ? "Legacy v1.0" : "SHA-256 Verified";
                string confirmText =
                    $"Backup file validated ({sigStatus}).\n\n" +
                    $"Exported At: {preview.ExportedAt:MMM dd, yyyy h:mm tt}\n" +
                    $"Categories: {preview.Categories.Count}\n" +
                    $"Suppliers: {preview.Suppliers.Count}\n" +
                    $"Products: {preview.Products.Count}\n" +
                    $"Stock Transactions: {preview.StockTransactions.Count}\n" +
                    $"Activity Logs: {preview.ActivityLogs.Count}\n\n" +
                    "WARNING: Restoring will replace all current inventory records in the database.\n" +
                    "Do you want to continue?";

                if (MessageBox.Show(confirmText, "Confirm Data Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }

                bool ok = _backupService.RestoreBackup(ofd.FileName, out string msg, passphrase);
                if (ok)
                {
                    _lblRestoreStatus.Text = $"Data restored successfully on {DateTime.Now:MMM dd, yyyy h:mm tt}.";
                    _lblRestoreStatus.ForeColor = UITheme.SuccessGreen;
                    RefreshData();
                    DataRestored?.Invoke();
                    MessageBox.Show(msg, "Restore Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    _lblRestoreStatus.Text = "Restore failed; database was rolled back safely.";
                    _lblRestoreStatus.ForeColor = UITheme.DangerRed;
                    MessageBox.Show(msg, "Restore Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        public void ApplyTheme()
        {
            UITheme.ApplyThemeRecursive(this);
            Invalidate(true);
        }
    }
}
