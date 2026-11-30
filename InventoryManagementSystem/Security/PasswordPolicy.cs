using System;
using System.Drawing;
using System.Linq;
using InventoryManagementSystem.Theme;

namespace InventoryManagementSystem.Security
{
    public readonly struct PasswordStrengthResult
    {
        public int Score { get; }          // 0 (Empty) .. 4 (Strong)
        public string Label { get; }
        public Color Color { get; }
        public string Hint { get; }

        public PasswordStrengthResult(int score, string label, Color color, string hint)
        {
            Score = score;
            Label = label;
            Color = color;
            Hint = hint;
        }
    }

    /// <summary>
    /// Enforces enterprise password complexity rules (8+ chars, uppercase, lowercase, number,
    /// weak-password blacklist, username-inclusion block) and computes live strength scores.
    /// </summary>
    public static class PasswordPolicy
    {
        public const int MinLength = 8;

        private static readonly string[] WeakBlacklist =
        {
            "password", "password1", "password123", "admin123", "qwerty123",
            "12345678", "123456789", "welcome1", "letmein1", "inventory1"
        };

        public static PasswordStrengthResult Evaluate(string? password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return new PasswordStrengthResult(
                    0,
                    "Min 8 chars, A-z, 0-9",
                    UITheme.TextMuted,
                    "Use 8+ characters with uppercase, lowercase, and numbers.");
            }

            bool hasUpper = password.Any(char.IsUpper);
            bool hasLower = password.Any(char.IsLower);
            bool hasDigit = password.Any(char.IsDigit);
            bool hasSymbol = password.Any(ch => !char.IsLetterOrDigit(ch));
            bool isBlacklisted = WeakBlacklist.Any(w => string.Equals(w, password.Trim(), StringComparison.OrdinalIgnoreCase));

            if (isBlacklisted || password.Length < 6)
            {
                return new PasswordStrengthResult(
                    1,
                    "Weak",
                    Color.FromArgb(248, 113, 113),
                    "Too easy to guess — add mixed case, numbers, and length.");
            }

            int points = 0;
            if (password.Length >= MinLength) points++;
            if (hasUpper && hasLower) points++;
            if (hasDigit) points++;
            if (hasSymbol || password.Length >= 12) points++;

            return points switch
            {
                <= 1 => new PasswordStrengthResult(1, "Weak", Color.FromArgb(248, 113, 113), "Add uppercase, lowercase, and numbers."),
                2    => new PasswordStrengthResult(2, "Fair", Color.FromArgb(251, 191, 36), "Almost there — meet all 8+ char, A-z, 0-9 rules."),
                3    => new PasswordStrengthResult(3, "Good", UITheme.ElectricBlue, "Meets security requirements. Add a symbol for Strong."),
                _    => new PasswordStrengthResult(4, "Strong", UITheme.TealGlow, "Strong password.")
            };
        }

        public static bool Validate(
            string? password,
            string? confirmPassword,
            out string error,
            string? usernameToDisallow = null)
        {
            error = string.Empty;

            if (string.IsNullOrEmpty(password) || password.Length < MinLength)
            {
                error = $"Password must be at least {MinLength} characters long.";
                return false;
            }

            if (!password.Any(char.IsUpper))
            {
                error = "Password must include at least one uppercase letter (A–Z).";
                return false;
            }

            if (!password.Any(char.IsLower))
            {
                error = "Password must include at least one lowercase letter (a–z).";
                return false;
            }

            if (!password.Any(char.IsDigit))
            {
                error = "Password must include at least one number (0–9).";
                return false;
            }

            if (WeakBlacklist.Any(w => string.Equals(w, password.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                password.Distinct().Count() <= 2)
            {
                error = "That password is too common or predictable. Please choose a stronger password.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(usernameToDisallow) &&
                usernameToDisallow.Trim().Length >= 3 &&
                password.Contains(usernameToDisallow.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                error = "Password must not contain your username.";
                return false;
            }

            if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                error = "Password and Confirm Password do not match.";
                return false;
            }

            return true;
        }
    }
}
