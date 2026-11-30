using System;
using Microsoft.Data.SqlClient;
using InventoryManagementSystem.Database;
using InventoryManagementSystem.Models;

namespace InventoryManagementSystem.Security
{
    /// <summary>
    /// Tracks the active authenticated user session, idle activity timestamps, live DB account validity,
    /// and role-based permissions across application logic and repositories.
    /// </summary>
    public static class SessionManager
    {
        private static DateTime _lastDbCheckUtc = DateTime.MinValue;

        public static UserAccount? CurrentUser { get; private set; }
        public static DateTime LastActivityUtc { get; private set; } = DateTime.UtcNow;

        public static TimeSpan IdleDuration => DateTime.UtcNow - LastActivityUtc;

        public static bool IsAuthenticated => CurrentUser != null && CurrentUser.IsActive;
        public static bool IsAdmin => IsAuthenticated && CurrentUser!.IsAdmin;
        public static bool IsStandardUser => IsAuthenticated && !CurrentUser!.IsAdmin;

        public static bool CanManageProducts => IsAdmin;
        public static bool CanDeleteProducts => IsAdmin;
        public static bool CanManageCategories => IsAdmin;
        public static bool CanManageSuppliers => IsAdmin;
        public static bool CanAdjustStock => IsAdmin;
        public static bool CanManageUsers => IsAdmin;
        public static bool CanViewActivityHistory => IsAdmin;
        public static bool CanViewValuationReport => IsAdmin;
        public static bool CanAccessBackupRestore => IsAdmin;
        public static bool CanManageSettings => IsAdmin;

        public static string CurrentActorLabel => CurrentUser != null
            ? $"{CurrentUser.Username} ({CurrentUser.Role})"
            : "System";

        public static event Action? SessionChanged;

        public static void TouchActivity()
        {
            LastActivityUtc = DateTime.UtcNow;
        }

        public static void StartSession(UserAccount user)
        {
            if (user == null)
                throw new ArgumentNullException(nameof(user));
            if (!user.IsActive)
                throw new UnauthorizedAccessException("Cannot start a session for a disabled account.");

            CurrentUser = user;
            LastActivityUtc = DateTime.UtcNow;
            _lastDbCheckUtc = DateTime.UtcNow;
            SessionChanged?.Invoke();
        }

        public static void Logout()
        {
            CurrentUser = null;
            _lastDbCheckUtc = DateTime.MinValue;
            SessionChanged?.Invoke();
        }

        public static void RequireAuthenticated(string actionDescription)
        {
            if (!IsAuthenticated)
            {
                throw new UnauthorizedAccessException($"Authentication required to {actionDescription}. Please log in.");
            }

            VerifyAccountStillActiveInDb();
        }

        public static void RequireAdmin(string actionDescription)
        {
            RequireAuthenticated(actionDescription);
            if (!IsAdmin)
            {
                throw new UnauthorizedAccessException($"Access denied: Administrator privileges are required to {actionDescription}.");
            }
        }

        /// <summary>
        /// Periodically re-verifies against SQL Server that the signed-in account has not been
        /// deactivated, deleted, or locked while the session was open.
        /// </summary>
        private static void VerifyAccountStillActiveInDb()
        {
            if (CurrentUser == null || CurrentUser.UserID <= 0)
                return;

            if ((DateTime.UtcNow - _lastDbCheckUtc).TotalSeconds < 8)
                return;

            try
            {
                using SqlConnection conn = DbConnection.GetConnection();
                using SqlCommand cmd = new SqlCommand(
                    "SELECT IsActive, LockoutUntil, Role FROM dbo.Users WHERE UserID = @ID;", conn);
                cmd.Parameters.AddWithValue("@ID", CurrentUser.UserID);
                conn.Open();
                using SqlDataReader r = cmd.ExecuteReader();
                if (!r.Read())
                {
                    Logout();
                    throw new UnauthorizedAccessException("Session ended because this user account no longer exists.");
                }

                bool active = r.GetBoolean(0);
                DateTime? lockUntil = r.IsDBNull(1) ? null : r.GetDateTime(1);
                string dbRole = r.GetString(2);

                if (!active || (lockUntil.HasValue && lockUntil.Value > DateTime.Now))
                {
                    Logout();
                    throw new UnauthorizedAccessException("Session ended because this account was deactivated or locked.");
                }

                CurrentUser.Role = dbRole;
                _lastDbCheckUtc = DateTime.UtcNow;
            }
            catch (UnauthorizedAccessException)
            {
                throw;
            }
            catch
            {
                // Transient SQL blip should not crash read checks; repository commands will surface DB errors normally
            }
        }
    }
}
