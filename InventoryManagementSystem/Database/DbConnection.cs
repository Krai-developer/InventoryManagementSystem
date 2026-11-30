using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Data.SqlClient;

namespace InventoryManagementSystem.Database
{
    /// <summary>
    /// Manages SQL Server connection strings and provides SqlConnection instances for ADO.NET operations.
    /// Automatically detects SQL Server instances (persisted custom server, LocalDB with auto-start, SQLEXPRESS, or localhost).
    /// </summary>
    public static class DbConnection
    {
        public const string DatabaseName = "InventoryManagementDB";

        private static string? _resolvedServer;
        private static string? _connectionString;
        private static bool _attemptedLocalDbStart = false;

        private static readonly string[] ServerCandidates = new[]
        {
            @"(localdb)\MSSQLLocalDB",
            @".\SQLEXPRESS",
            @"localhost\SQLEXPRESS",
            @"localhost",
            @"(local)"
        };

        public static string ActiveServer => _resolvedServer ?? AppSettings.Current.CustomSqlServer ?? ServerCandidates[0];

        public static string GetMasterConnectionString()
        {
            EnsureServerResolved();
            return $"Server={_resolvedServer};Database=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=5;";
        }

        public static string GetConnectionString()
        {
            EnsureServerResolved();
            if (!string.IsNullOrEmpty(_connectionString))
            {
                return _connectionString;
            }

            _connectionString = $"Server={_resolvedServer};Database={DatabaseName};Integrated Security=True;TrustServerCertificate=True;Connect Timeout=10;";
            return _connectionString;
        }

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(GetConnectionString());
        }

        public static void SetCustomServer(string serverName, bool persist = true)
        {
            _resolvedServer = serverName.Trim();
            _connectionString = null;

            if (persist)
            {
                AppSettings.Current.CustomSqlServer = _resolvedServer;
                AppSettings.Save();
            }
        }

        public static void ResetResolution()
        {
            _resolvedServer = null;
            _connectionString = null;
        }

        public static bool TryStartLocalDbInstance(out string infoMessage)
        {
            try
            {
                string? exePath = FindSqlLocalDbExecutable();
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    infoMessage = "SqlLocalDB.exe was not found on this PC. Install SQL Server Express LocalDB or enter a SQL Server instance name.";
                    return false;
                }

                RunProcessSilent(exePath, "create MSSQLLocalDB -s", 8000);
                RunProcessSilent(exePath, "start MSSQLLocalDB", 8000);
                infoMessage = "SQL Server LocalDB (MSSQLLocalDB) started successfully.";
                return true;
            }
            catch (Exception ex)
            {
                infoMessage = $"Could not start LocalDB automatically: {ex.Message}";
                return false;
            }
        }

        private static void EnsureServerResolved()
        {
            if (!string.IsNullOrEmpty(_resolvedServer))
                return;

            // 1. Try user-configured custom server first if saved
            string? savedCustom = AppSettings.Current.CustomSqlServer;
            if (!string.IsNullOrWhiteSpace(savedCustom) && CanOpenMaster(savedCustom))
            {
                _resolvedServer = savedCustom;
                return;
            }

            // 2. Probe standard SQL Server candidates
            foreach (string candidate in ServerCandidates)
            {
                if (CanOpenMaster(candidate))
                {
                    _resolvedServer = candidate;
                    return;
                }
            }

            // 3. Auto-start LocalDB once if installed but stopped, then re-probe LocalDB
            if (!_attemptedLocalDbStart)
            {
                _attemptedLocalDbStart = true;
                if (TryStartLocalDbInstance(out _) && CanOpenMaster(ServerCandidates[0]))
                {
                    _resolvedServer = ServerCandidates[0];
                    return;
                }
            }

            _resolvedServer = !string.IsNullOrWhiteSpace(savedCustom) ? savedCustom : ServerCandidates[0];
        }

        public static bool CanOpenMaster(string serverName)
        {
            try
            {
                string testConnStr = $"Server={serverName};Database=master;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=3;";
                using var conn = new SqlConnection(testConnStr);
                conn.Open();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string? FindSqlLocalDbExecutable()
        {
            try
            {
                string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string toolsRoot = Path.Combine(programFiles, "Microsoft SQL Server");
                if (Directory.Exists(toolsRoot))
                {
                    string[] matches = Directory.GetFiles(toolsRoot, "SqlLocalDB.exe", SearchOption.AllDirectories);
                    if (matches.Length > 0)
                        return matches[^1];
                }
            }
            catch { }
            return "SqlLocalDB.exe";
        }

        private static void RunProcessSilent(string fileName, string arguments, int timeoutMs)
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            proc.Start();
            proc.WaitForExit(timeoutMs);
        }
    }
}
