using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Security;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Forms
{
    /// <summary>
    /// Security modal used for:
    /// 1. Re-authenticating the signed-in Administrator before destructive operations
    ///    (Clear All Inventory, Restore Backup, Delete User Account).
    /// 2. Entering or creating an AES-256 passphrase for encrypted .imsbak backups.
    /// </summary>
    public class ConfirmPasswordDialog : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        private readonly bool _isBackupPassphraseMode;
        private readonly bool _requireConfirmation;

        private TextBox _txtPassword = null!;
        private TextBox? _txtConfirm;
        private Label _lblError = null!;

        public string EnteredSecret { get; private set; } = string.Empty;

        private ConfirmPasswordDialog(
            string title,
            string subtitle,
            string confirmButtonText,
            bool isBackupPassphraseMode,
            bool requireConfirmation)
        {
            _isBackupPassphraseMode = isBackupPassphraseMode;
            _requireConfirmation = requireConfirmation;

            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(440, requireConfirmation ? 364 : 302);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UITheme.CanvasBg;
            Font = UITheme.FontRegular;
            DoubleBuffered = true;

            Paint += (s, e) =>
            {
                UITheme.PaintAmbientBackground(e.Graphics, ClientRectangle);
                UITheme.PaintFramelessWindowBorder(e.Graphics, ClientRectangle);
            };
            MouseDown += DragWindow;

            InitializeControls(title, subtitle, confirmButtonText);
        }

        private void DragWindow(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        private void InitializeControls(string title, string subtitle, string confirmButtonText)
        {
            var card = new GlassCardPanel
            {
                Location = new Point(18, 18),
                Size = new Size(Width - 36, Height - 36),
                GlowAccent = _isBackupPassphraseMode ? UITheme.ElectricBlue : UITheme.WarningAmber,
                ShowTopGlowTint = true,
                Padding = new Padding(22, 18, 22, 18)
            };

            int x = 20;
            int w = card.Width - 40;
            int y = 16;

            var lblTitle = new Label
            {
                Text = title,
                UseMnemonic = false,
                Font = UITheme.FontSectionHeader,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                Size = new Size(w, 26),
                AutoEllipsis = true
            };
            lblTitle.MouseDown += DragWindow;
            card.Controls.Add(lblTitle);
            y += 28;

            var lblSub = new Label
            {
                Text = subtitle,
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.SidebarTextMuted,
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                MaximumSize = new Size(w, 0),
                AutoSize = true
            };
            card.Controls.Add(lblSub);
            y += 42;

            card.Controls.Add(new Label
            {
                Text = _isBackupPassphraseMode ? "Encryption Passphrase *" : "Confirm Your Account Password *",
                UseMnemonic = false,
                Font = UITheme.FontBold,
                ForeColor = Color.FromArgb(219, 234, 254),
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                AutoSize = true
            });
            y += 23;

            _txtPassword = new TextBox
            {
                Location = new Point(x, y),
                Size = new Size(w, 28),
                UseSystemPasswordChar = true,
                PlaceholderText = _isBackupPassphraseMode ? "Minimum 6 characters" : "Enter your current password"
            };
            UITheme.StyleTextBox(_txtPassword);
            card.Controls.Add(_txtPassword);
            y += 36;

            if (_requireConfirmation)
            {
                card.Controls.Add(new Label
                {
                    Text = "Confirm Passphrase *",
                    UseMnemonic = false,
                    Font = UITheme.FontBold,
                    ForeColor = Color.FromArgb(219, 234, 254),
                    BackColor = Color.Transparent,
                    Location = new Point(x, y),
                    AutoSize = true
                });
                y += 23;

                _txtConfirm = new TextBox
                {
                    Location = new Point(x, y),
                    Size = new Size(w, 28),
                    UseSystemPasswordChar = true,
                    PlaceholderText = "Re-enter passphrase"
                };
                UITheme.StyleTextBox(_txtConfirm);
                card.Controls.Add(_txtConfirm);
                y += 36;
            }

            _lblError = new Label
            {
                Text = string.Empty,
                UseMnemonic = false,
                Font = UITheme.FontSmall,
                ForeColor = Color.FromArgb(248, 113, 113),
                BackColor = Color.Transparent,
                Location = new Point(x, y),
                Size = new Size(w, 22),
                Visible = false
            };
            card.Controls.Add(_lblError);
            y += 26;

            var btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(x, y),
                Size = new Size(120, 36)
            };
            UITheme.StyleSecondaryButton(btnCancel);
            btnCancel.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            var btnConfirm = new GradientButton
            {
                Text = confirmButtonText,
                Location = new Point(x + 132, y),
                Size = new Size(w - 132, 36),
                CornerRadius = 9,
                GradientStart = _isBackupPassphraseMode ? UITheme.ElectricBlue : Color.FromArgb(245, 158, 11),
                GradientEnd = _isBackupPassphraseMode ? UITheme.PrimaryBlue : UITheme.WarningAmber
            };
            btnConfirm.Click += BtnConfirm_Click;

            card.Controls.Add(btnCancel);
            card.Controls.Add(btnConfirm);

            Controls.Add(card);
            AcceptButton = btnConfirm;
            CancelButton = btnCancel;
        }

        private void BtnConfirm_Click(object? sender, EventArgs e)
        {
            _lblError.Visible = false;
            string secret = _txtPassword.Text;

            if (string.IsNullOrEmpty(secret))
            {
                _lblError.Text = _isBackupPassphraseMode
                    ? "Please enter an encryption passphrase."
                    : "Please enter your password to continue.";
                _lblError.Visible = true;
                _txtPassword.Focus();
                return;
            }

            if (_isBackupPassphraseMode)
            {
                if (_requireConfirmation && secret.Length < 6)
                {
                    _lblError.Text = "Passphrase must be at least 6 characters.";
                    _lblError.Visible = true;
                    return;
                }

                if (_requireConfirmation && _txtConfirm != null && !string.Equals(secret, _txtConfirm.Text, StringComparison.Ordinal))
                {
                    _lblError.Text = "Passphrases do not match.";
                    _lblError.Visible = true;
                    return;
                }

                EnteredSecret = secret;
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            var repo = new UserRepository();
            if (!repo.VerifyCurrentSessionPassword(secret, out string err))
            {
                _lblError.Text = err;
                _lblError.Visible = true;
                _txtPassword.SelectAll();
                _txtPassword.Focus();
                return;
            }

            EnteredSecret = "[VERIFIED]";
            DialogResult = DialogResult.OK;
            Close();
        }

        public static bool VerifyCurrentUser(IWin32Window? owner, string actionDescription)
        {
            if (!SessionManager.IsAuthenticated || SessionManager.CurrentUser == null)
                return false;

            string subtitle = $"Security check: Re-enter password for '{SessionManager.CurrentUser.Username}' to {actionDescription}.";
            using var dlg = new ConfirmPasswordDialog(
                "Security Verification Required",
                subtitle,
                "Verify & Continue",
                isBackupPassphraseMode: false,
                requireConfirmation: false);

            return dlg.ShowDialog(owner) == DialogResult.OK;
        }

        public static bool PromptBackupPassphrase(IWin32Window? owner, bool creatingNewBackup, out string passphrase)
        {
            passphrase = string.Empty;
            string title = creatingNewBackup ? "Encrypt Backup (AES-256)" : "Decrypt Encrypted Backup";
            string sub = creatingNewBackup
                ? "Enter a passphrase to encrypt this .imsbak backup with AES-256-GCM."
                : "This backup is AES-256 encrypted. Enter its passphrase to unlock.";

            using var dlg = new ConfirmPasswordDialog(
                title,
                sub,
                creatingNewBackup ? "Encrypt & Save" : "Unlock Backup",
                isBackupPassphraseMode: true,
                requireConfirmation: creatingNewBackup);

            if (dlg.ShowDialog(owner) == DialogResult.OK)
            {
                passphrase = dlg.EnteredSecret;
                return true;
            }
            return false;
        }
    }
}
