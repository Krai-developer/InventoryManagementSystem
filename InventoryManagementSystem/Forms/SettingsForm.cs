using System;
using System.Drawing;
using System.Windows.Forms;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    /// <summary>
    /// Settings screen for creating backups, restoring backups, and configuring session preferences.
    /// </summary>
    public class SettingsForm : UserControl
    {
        private readonly BackupService _backupService = new BackupService();
        private readonly SampleDataService _sampleDataService = new SampleDataService();

        private Label _lblTitle = null!;
        private GlassCardPanel _backupCard = null!;
        private GlassCardPanel _restoreCard = null!;
        private GlassCardPanel _sampleDataCard = null!;
        private GlassCardPanel _sessionCard = null!;

        public event Action? DataRestored;

        public SettingsForm()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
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
                RowCount = 6,
                Padding = new Padding(22, 14, 22, 16),
                BackColor = Color.Transparent,
                AutoScroll = true
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 152));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 114));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 114));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 114));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Header
            var headerPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, 8),
                Margin = new Padding(0)
            };
            _lblTitle = new Label
            {
                Text = "Settings",
                UseMnemonic = false,
                Font = UITheme.FontWelcome,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 2)
            };
            headerPanel.Controls.Add(_lblTitle);
            root.Controls.Add(headerPanel, 0, 0);

            // 1. Backup Card
            _backupCard = new GlassCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 10),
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

            var btnBackup = new GradientButton
            {
                Text = "Create Backup",
                Location = new Point(22, 48),
                Size = new Size(176, 38),
                CornerRadius = 10,
                GradientStart = UITheme.ElectricBlue,
                GradientEnd = UITheme.PrimaryBlue
            };
            btnBackup.Click += BtnBackup_Click;

            var autoBackupRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Location = new Point(22, 98),
                Margin = new Padding(0)
            };

            var tglAutoBackup = new ToggleSwitch
            {
                Checked = AppSettings.Current.AutoBackupOnClose,
                Margin = new Padding(0, 5, 10, 0)
            };
            tglAutoBackup.CheckedChanged += (s, e) =>
            {
                AppSettings.Current.AutoBackupOnClose = tglAutoBackup.Checked;
                AppSettings.Save();
            };

            var lblAutoBackup = new Label
            {
                Text = "Auto-backup when closing app",
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 7, 18, 0),
                AutoSize = true
            };

            var btnOpenAutoFolder = new Button
            {
                Text = "Open Folder",
                Size = new Size(124, 30),
                Margin = new Padding(0)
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

            autoBackupRow.Controls.Add(tglAutoBackup);
            autoBackupRow.Controls.Add(lblAutoBackup);
            autoBackupRow.Controls.Add(btnOpenAutoFolder);

            _backupCard.Controls.Add(lblBackupHeader);
            _backupCard.Controls.Add(btnBackup);
            _backupCard.Controls.Add(autoBackupRow);
            root.Controls.Add(_backupCard, 0, 1);

            // 2. Restore Card
            _restoreCard = new GlassCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 0, 10),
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

            var btnRestore = new GradientButton
            {
                Text = "Restore Backup",
                Location = new Point(22, 50),
                Size = new Size(176, 38),
                CornerRadius = 10,
                GradientStart = Color.FromArgb(245, 158, 11),
                GradientEnd = Color.FromArgb(180, 83, 9)
            };
            btnRestore.Click += BtnRestore_Click;

            _restoreCard.Controls.Add(lblRestoreHeader);
            _restoreCard.Controls.Add(btnRestore);
            root.Controls.Add(_restoreCard, 0, 2);

            // 3. Sample Inventory Data Card (1-Click Demo Seeder & Safe Cleanup)
            _sampleDataCard = new GlassCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 0, 10),
                Padding = new Padding(22, 16, 22, 16)
            };

            var lblSampleHeader = new Label
            {
                Text = "Sample Inventory Data",
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(22, 14),
                AutoSize = true
            };

            var sampleBtnRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Location = new Point(22, 50),
                Margin = new Padding(0)
            };

            var btnLoadSample = new GradientButton
            {
                Text = "Load Sample Data",
                Size = new Size(176, 38),
                Margin = new Padding(0, 0, 12, 0),
                CornerRadius = 10,
                GradientStart = Color.FromArgb(16, 185, 129),
                GradientEnd = Color.FromArgb(5, 150, 105)
            };
            btnLoadSample.Click += BtnLoadSample_Click;

            var btnClearSample = new Button
            {
                Text = "Clear Sample Data",
                Size = new Size(164, 38),
                Margin = new Padding(0)
            };
            UITheme.StyleSecondaryButton(btnClearSample);
            btnClearSample.Click += BtnClearSample_Click;

            sampleBtnRow.Controls.Add(btnLoadSample);
            sampleBtnRow.Controls.Add(btnClearSample);

            _sampleDataCard.Controls.Add(lblSampleHeader);
            _sampleDataCard.Controls.Add(sampleBtnRow);
            root.Controls.Add(_sampleDataCard, 0, 3);

            // 4. Session Security Card
            _sessionCard = new GlassCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 0, 0),
                Padding = new Padding(22, 16, 22, 16)
            };

            var lblSessionHeader = new Label
            {
                Text = "Session Security",
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = UITheme.TextPrimary,
                BackColor = Color.Transparent,
                Location = new Point(22, 14),
                AutoSize = true
            };

            var idleRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.Transparent,
                Location = new Point(22, 52),
                Margin = new Padding(0)
            };

            var lblIdleCaption = new Label
            {
                Text = "Auto-Lock Session on Inactivity:",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = UITheme.TextSecondary,
                BackColor = Color.Transparent,
                Margin = new Padding(0, 6, 10, 0),
                AutoSize = true
            };

            var cboIdleTimeout = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Size = new Size(160, 28),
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

            idleRow.Controls.Add(lblIdleCaption);
            idleRow.Controls.Add(cboIdleTimeout);

            _sessionCard.Controls.Add(lblSessionHeader);
            _sessionCard.Controls.Add(idleRow);
            root.Controls.Add(_sessionCard, 0, 4);

            Controls.Add(root);
        }

        public void RefreshData()
        {
            // Kept for navigation hook compatibility
        }

        private void BtnBackup_Click(object? sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Save Inventory Backup";
                sfd.Filter = "Password-Protected Backup (*.imsbak)|*.imsbak|Standard Backup (*.json)|*.json";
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
                    UITheme.ShowToast(this, "Backup saved successfully.");
                }
                else
                {
                    MessageBox.Show(msg, "Backup Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnRestore_Click(object? sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Select Backup File to Restore";
                ofd.Filter = "Backup Files (*.imsbak;*.json)|*.imsbak;*.json|Password-Protected Backup (*.imsbak)|*.imsbak|Standard Backup (*.json)|*.json";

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
                    MessageBox.Show($"Cannot restore from this file:\n\n{error}", "Invalid Backup File", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!ConfirmPasswordDialog.VerifyCurrentUser(FindForm(), "restore database records"))
                {
                    return;
                }

                string confirmText =
                    $"Backup file verified.\n\n" +
                    $"Saved: {preview.ExportedAt:MMM dd, yyyy h:mm tt}\n" +
                    $"Categories: {preview.Categories.Count}\n" +
                    $"Suppliers: {preview.Suppliers.Count}\n" +
                    $"Products: {preview.Products.Count}\n" +
                    $"Stock Transactions: {preview.StockTransactions.Count}\n\n" +
                    "Restoring will replace current inventory records. Continue?";

                if (MessageBox.Show(confirmText, "Confirm Restore", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    return;
                }

                bool ok = _backupService.RestoreBackup(ofd.FileName, out string msg, passphrase);
                if (ok)
                {
                    DataRestored?.Invoke();
                    UITheme.ShowToast(this, "Backup restored successfully.");
                }
                else
                {
                    MessageBox.Show(msg, "Restore Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnLoadSample_Click(object? sender, EventArgs e)
        {
            if (_sampleDataService.LoadSampleData(out string msg))
            {
                DataRestored?.Invoke();
                UITheme.ShowToast(this, msg);
            }
            else
            {
                MessageBox.Show(msg, "Sample Data Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnClearSample_Click(object? sender, EventArgs e)
        {
            if (!_sampleDataService.HasSampleData())
            {
                UITheme.ShowToast(this, "No sample data is currently loaded.", ToastKind.Info);
                return;
            }

            if (MessageBox.Show(
                "Remove all DEMO-* sample products and sample transactions?\n\nYour own products, categories, suppliers, and accounts will not be affected.",
                "Clear Sample Data",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            if (_sampleDataService.ClearSampleData(out string msg))
            {
                DataRestored?.Invoke();
                UITheme.ShowToast(this, msg, ToastKind.Info);
            }
            else
            {
                MessageBox.Show(msg, "Sample Data Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void ApplyTheme()
        {
            UITheme.ApplyThemeRecursive(this);
            Invalidate(true);
        }
    }
}
