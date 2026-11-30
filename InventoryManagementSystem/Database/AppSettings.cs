using System;
using System.IO;
using System.Text.Json;

namespace InventoryManagementSystem.Database
{
    /// <summary>
    /// Persists lightweight per-machine user preferences (custom SQL Server instance,
    /// rolling auto-backup toggle, and theme mode) in %LocalAppData%\InventoryPro\app_settings.json.
    /// </summary>
    public class AppSettingsData
    {
        public string? CustomSqlServer { get; set; }
        public bool AutoBackupOnClose { get; set; } = true;
        public int MaxRollingBackups { get; set; } = 5;
        public bool DarkMode { get; set; } = true;
        public int IdleTimeoutMinutes { get; set; } = 15;
    }

    public static class AppSettings
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string AppDataDirectory
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "InventoryPro");
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }

        public static string RollingBackupDirectory
        {
            get
            {
                try
                {
                    string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    if (!string.IsNullOrWhiteSpace(docs) && Directory.Exists(docs))
                    {
                        string docsDir = Path.Combine(docs, "InventoryPro", "Backups");
                        Directory.CreateDirectory(docsDir);
                        return docsDir;
                    }
                }
                catch
                {
                    // Fall back to %LocalAppData%\InventoryPro\Backups if OneDrive Documents is unlinked/protected
                }

                string localDir = Path.Combine(AppDataDirectory, "Backups");
                if (!Directory.Exists(localDir))
                {
                    Directory.CreateDirectory(localDir);
                }
                return localDir;
            }
        }

        public static string SettingsFilePath => Path.Combine(AppDataDirectory, "app_settings.json");

        public static AppSettingsData Current { get; private set; } = Load();

        public static AppSettingsData Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    var parsed = JsonSerializer.Deserialize<AppSettingsData>(json, JsonOptions);
                    if (parsed != null)
                    {
                        Current = parsed;
                        return parsed;
                    }
                }
            }
            catch
            {
                // Fall back to safe defaults if settings file is unreadable
            }

            Current = new AppSettingsData();
            return Current;
        }

        public static void Save()
        {
            try
            {
                string json = JsonSerializer.Serialize(Current, JsonOptions);
                File.WriteAllText(SettingsFilePath, json);
            }
            catch
            {
                // Non-critical if disk is read-only
            }
        }
    }
}
