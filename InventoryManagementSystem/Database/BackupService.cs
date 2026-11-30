using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using InventoryManagementSystem.Security;

namespace InventoryManagementSystem.Database
{
    public class EncryptedBackupEnvelope
    {
        public string EnvelopeFormat { get; set; } = "IMS-AES256-GCM-V1";
        public string SaltBase64 { get; set; } = string.Empty;
        public string NonceBase64 { get; set; } = string.Empty;
        public string TagBase64 { get; set; } = string.Empty;
        public string CiphertextBase64 { get; set; } = string.Empty;
    }

    public class InventoryBackupData
    {
        public string FormatVersion { get; set; } = "2.0";
        public string ApplicationName { get; set; } = "InventoryManagementSystem";
        public DateTime ExportedAt { get; set; } = DateTime.Now;
        public string? IntegrityHash { get; set; }
        public List<CategoryBackupRow> Categories { get; set; } = new List<CategoryBackupRow>();
        public List<SupplierBackupRow> Suppliers { get; set; } = new List<SupplierBackupRow>();
        public List<ProductBackupRow> Products { get; set; } = new List<ProductBackupRow>();
        public List<StockTransactionBackupRow> StockTransactions { get; set; } = new List<StockTransactionBackupRow>();
        public List<ActivityLogBackupRow> ActivityLogs { get; set; } = new List<ActivityLogBackupRow>();
    }

    public class CategoryBackupRow
    {
        public int CategoryID { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class SupplierBackupRow
    {
        public int SupplierID { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public string? ContactPerson { get; set; }
        public string? PhoneNumber { get; set; }
        public string? EmailAddress { get; set; }
        public string? BusinessAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ProductBackupRow
    {
        public int ProductID { get; set; }
        public string SKU { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int CategoryID { get; set; }
        public int? SupplierID { get; set; }
        public decimal PurchasePrice { get; set; }
        public decimal UnitPrice { get; set; }
        public int QuantityInStock { get; set; }
        public int ReorderLevel { get; set; }
        public string? SupplierName { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageBase64 { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class StockTransactionBackupRow
    {
        public int TransactionID { get; set; }
        public int ProductID { get; set; }
        public int? SupplierID { get; set; }
        public string TransactionType { get; set; } = "IN";
        public int Quantity { get; set; }
        public int PreviousStock { get; set; }
        public int NewStock { get; set; }
        public string? ReferenceNo { get; set; }
        public string? Remarks { get; set; }
        public string? PerformedBy { get; set; }
        public DateTime TransactionDate { get; set; }
    }

    public class ActivityLogBackupRow
    {
        public int ActivityID { get; set; }
        public string Action { get; set; } = string.Empty;
        public string RelatedRecord { get; set; } = string.Empty;
        public string? Details { get; set; }
        public string? PerformedBy { get; set; }
        public DateTime ActivityDate { get; set; }
    }

    /// <summary>
    /// Handles full database backup, SHA-256 tamper-detection verification, optional AES-256-GCM
    /// authenticated encryption (.imsbak), and ACID-protected restore for InventoryManagementDB.
    /// </summary>
    public class BackupService
    {
        private const int AesKeySizeBytes = 32;      // AES-256
        private const int AesSaltSizeBytes = 16;     // 128-bit salt
        private const int AesNonceSizeBytes = 12;    // 96-bit GCM nonce
        private const int AesTagSizeBytes = 16;      // 128-bit authentication tag
        private const int KdfIterations = 120_000;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private static readonly JsonSerializerOptions CanonicalHashJsonOptions = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNameCaseInsensitive = false
        };

        public static bool IsEncryptedBackupFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;

            if (filePath.EndsWith(".imsbak", StringComparison.OrdinalIgnoreCase))
                return true;

            if (!File.Exists(filePath))
                return false;

            try
            {
                string head = File.ReadAllText(filePath);
                return head.Contains("\"IMS-AES256-GCM-V1\"", StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        public bool CreateBackup(string filePath, out string message, string? encryptionPassphrase = null)
        {
            SessionManager.RequireAdmin("create database backups");

            if (string.IsNullOrWhiteSpace(filePath))
            {
                message = "Please specify a valid backup file path.";
                return false;
            }

            try
            {
                InventoryBackupData backup = ExportAllTables();

                string? dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string plainJson = JsonSerializer.Serialize(backup, JsonOptions);
                bool isEncrypted = !string.IsNullOrEmpty(encryptionPassphrase);

                if (isEncrypted)
                {
                    string envelopeJson = EncryptPayload(plainJson, encryptionPassphrase!);
                    File.WriteAllText(filePath, envelopeJson);
                }
                else
                {
                    File.WriteAllText(filePath, plainJson);
                }

                // Immediately verify written archive (including AES-256 decryption & SHA-256 integrity hash)
                if (!ValidateBackupFile(filePath, out InventoryBackupData? verified, out string verifyErr, encryptionPassphrase) || verified == null)
                {
                    message = $"Backup file was written but failed verification: {verifyErr}";
                    return false;
                }

                if (verified.Categories.Count != backup.Categories.Count ||
                    verified.Suppliers.Count != backup.Suppliers.Count ||
                    verified.Products.Count != backup.Products.Count ||
                    verified.StockTransactions.Count != backup.StockTransactions.Count ||
                    verified.ActivityLogs.Count != backup.ActivityLogs.Count)
                {
                    message = "Backup verification failed: record counts did not match exported data.";
                    return false;
                }

                string modeLabel = isEncrypted ? "AES-256 Encrypted + SHA-256 Signed" : "SHA-256 Signed";
                ActivityLogRepository.LogSafe(
                    "Backup Created",
                    Path.GetFileName(filePath),
                    $"[{modeLabel}] Exported {backup.Products.Count} products, {backup.Categories.Count} categories, {backup.Suppliers.Count} suppliers, {backup.StockTransactions.Count} transactions.");

                message = $"Backup created and verified successfully ({modeLabel}).\n" +
                          $"File: {filePath}\n" +
                          $"Records: {backup.Categories.Count} categories, {backup.Suppliers.Count} suppliers, " +
                          $"{backup.Products.Count} products, {backup.StockTransactions.Count} stock transactions, " +
                          $"{backup.ActivityLogs.Count} activity logs.";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Failed to create backup: {ex.Message}";
                return false;
            }
        }

        /// <summary>
        /// Creates a silent SHA-256 signed rolling automatic backup on application exit
        /// and retains only the N most recent AutoBackup_*.json files.
        /// </summary>
        public bool CreateRollingAutoBackup(out string savedFilePath)
        {
            savedFilePath = string.Empty;
            if (!SessionManager.IsAdmin)
                return false;

            try
            {
                string folder = AppSettings.RollingBackupDirectory;
                savedFilePath = Path.Combine(folder, $"AutoBackup_{DateTime.Now:yyyyMMdd_HHmmss}.json");

                InventoryBackupData backup = ExportAllTables();
                string json = JsonSerializer.Serialize(backup, JsonOptions);
                File.WriteAllText(savedFilePath, json);

                int keep = Math.Max(1, AppSettings.Current.MaxRollingBackups);
                var existing = new DirectoryInfo(folder)
                    .GetFiles("AutoBackup_*.json")
                    .OrderByDescending(f => f.CreationTimeUtc)
                    .ToList();

                for (int i = keep; i < existing.Count; i++)
                {
                    try { existing[i].Delete(); } catch { }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool ValidateBackupFile(
            string filePath,
            out InventoryBackupData? data,
            out string errorMessage,
            string? decryptionPassphrase = null)
        {
            data = null;
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                errorMessage = "Backup file does not exist.";
                return false;
            }

            try
            {
                FileInfo fi = new FileInfo(filePath);
                if (fi.Length == 0)
                {
                    errorMessage = "Backup file is empty.";
                    return false;
                }

                string rawText = File.ReadAllText(filePath);
                string json = rawText;

                if (rawText.Contains("\"IMS-AES256-GCM-V1\"", StringComparison.Ordinal))
                {
                    if (string.IsNullOrEmpty(decryptionPassphrase))
                    {
                        errorMessage = "This backup file is AES-256 encrypted. Please provide its decryption passphrase.";
                        return false;
                    }

                    if (!TryDecryptPayload(rawText, decryptionPassphrase, out json, out errorMessage))
                    {
                        return false;
                    }
                }

                InventoryBackupData? parsed = JsonSerializer.Deserialize<InventoryBackupData>(json, JsonOptions);
                if (parsed == null)
                {
                    errorMessage = "Backup file could not be parsed as valid inventory backup data.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(parsed.FormatVersion) ||
                    !string.Equals(parsed.ApplicationName, "InventoryManagementSystem", StringComparison.OrdinalIgnoreCase))
                {
                    errorMessage = "Selected file is not a recognized Inventory Management System backup.";
                    return false;
                }

                if (parsed.Categories == null || parsed.Suppliers == null || parsed.Products == null ||
                    parsed.StockTransactions == null || parsed.ActivityLogs == null)
                {
                    errorMessage = "Backup file is missing one or more required data sections.";
                    return false;
                }

                // Verify cryptographic SHA-256 tamper-detection signature (present on FormatVersion >= 2.0)
                if (!string.IsNullOrWhiteSpace(parsed.IntegrityHash))
                {
                    string expectedHex = ComputeCanonicalHash(parsed);
                    byte[] actualBytes = Encoding.ASCII.GetBytes(parsed.IntegrityHash.Trim().ToUpperInvariant());
                    byte[] expectedBytes = Encoding.ASCII.GetBytes(expectedHex.ToUpperInvariant());

                    if (actualBytes.Length != expectedBytes.Length ||
                        !CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes))
                    {
                        errorMessage = "Backup integrity signature mismatch (SHA-256). The backup file has been modified or corrupted.";
                        return false;
                    }
                }
                else if (!string.Equals(parsed.FormatVersion, "1.0", StringComparison.Ordinal))
                {
                    errorMessage = "Backup file is missing its required SHA-256 integrity signature.";
                    return false;
                }

                var categoryIds = new HashSet<int>(parsed.Categories.Select(c => c.CategoryID));
                var supplierIds = new HashSet<int>(parsed.Suppliers.Select(s => s.SupplierID));
                var productIds = new HashSet<int>(parsed.Products.Select(p => p.ProductID));

                foreach (var p in parsed.Products)
                {
                    if (string.IsNullOrWhiteSpace(p.SKU) || string.IsNullOrWhiteSpace(p.ProductName))
                    {
                        errorMessage = $"Backup contains an invalid product record (ID {p.ProductID}).";
                        return false;
                    }
                    if (!categoryIds.Contains(p.CategoryID))
                    {
                        errorMessage = $"Backup integrity error: Product '{p.SKU}' references missing CategoryID {p.CategoryID}.";
                        return false;
                    }
                    if (p.SupplierID.HasValue && !supplierIds.Contains(p.SupplierID.Value))
                    {
                        errorMessage = $"Backup integrity error: Product '{p.SKU}' references missing SupplierID {p.SupplierID.Value}.";
                        return false;
                    }
                    if (p.PurchasePrice < 0 || p.UnitPrice < 0 || p.QuantityInStock < 0 || p.ReorderLevel < 0)
                    {
                        errorMessage = $"Backup integrity error: Product '{p.SKU}' has negative price or stock values.";
                        return false;
                    }
                }

                foreach (var tx in parsed.StockTransactions)
                {
                    if (!productIds.Contains(tx.ProductID))
                    {
                        errorMessage = $"Backup integrity error: Stock transaction #{tx.TransactionID} references missing ProductID {tx.ProductID}.";
                        return false;
                    }
                    if (tx.SupplierID.HasValue && !supplierIds.Contains(tx.SupplierID.Value))
                    {
                        errorMessage = $"Backup integrity error: Stock transaction #{tx.TransactionID} references missing SupplierID {tx.SupplierID.Value}.";
                        return false;
                    }
                    if (tx.TransactionType != "IN" && tx.TransactionType != "OUT" && tx.TransactionType != "ADJUST")
                    {
                        errorMessage = $"Backup integrity error: Stock transaction #{tx.TransactionID} has invalid type '{tx.TransactionType}'.";
                        return false;
                    }
                    if (tx.TransactionType == "ADJUST" ? tx.Quantity < 0 : tx.Quantity <= 0)
                    {
                        errorMessage = $"Backup integrity error: Stock transaction #{tx.TransactionID} has invalid quantity.";
                        return false;
                    }
                }

                data = parsed;
                return true;
            }
            catch (JsonException jex)
            {
                errorMessage = $"Invalid format in backup file: {jex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = $"Unable to read backup file: {ex.Message}";
                return false;
            }
        }

        public bool RestoreBackup(string filePath, out string message, string? decryptionPassphrase = null)
        {
            SessionManager.RequireAdmin("restore database backups");

            if (!ValidateBackupFile(filePath, out InventoryBackupData? backup, out string error, decryptionPassphrase) || backup == null)
            {
                message = $"Restore aborted. {error}";
                return false;
            }

            using (SqlConnection conn = DbConnection.GetConnection())
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        ExecuteNonQuery(conn, tx, "DELETE FROM dbo.StockTransactions;");
                        ExecuteNonQuery(conn, tx, "DELETE FROM dbo.Products;");
                        ExecuteNonQuery(conn, tx, "DELETE FROM dbo.Suppliers;");
                        ExecuteNonQuery(conn, tx, "DELETE FROM dbo.Categories;");
                        ExecuteNonQuery(conn, tx, "DELETE FROM dbo.ActivityLogs;");

                        if (backup.Categories.Count > 0)
                        {
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.Categories ON;");
                            foreach (var c in backup.Categories)
                            {
                                using (SqlCommand cmd = new SqlCommand(@"
                                    INSERT INTO dbo.Categories (CategoryID, CategoryName, Description, CreatedAt)
                                    VALUES (@CategoryID, @CategoryName, @Description, @CreatedAt);", conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@CategoryID", c.CategoryID);
                                    cmd.Parameters.AddWithValue("@CategoryName", c.CategoryName);
                                    cmd.Parameters.AddWithValue("@Description", (object?)c.Description ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@CreatedAt", c.CreatedAt);
                                    cmd.ExecuteNonQuery();
                                }
                            }
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.Categories OFF;");
                        }

                        if (backup.Suppliers.Count > 0)
                        {
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.Suppliers ON;");
                            foreach (var s in backup.Suppliers)
                            {
                                using (SqlCommand cmd = new SqlCommand(@"
                                    INSERT INTO dbo.Suppliers (SupplierID, SupplierName, ContactPerson, PhoneNumber, EmailAddress, BusinessAddress, CreatedAt)
                                    VALUES (@SupplierID, @SupplierName, @ContactPerson, @PhoneNumber, @EmailAddress, @BusinessAddress, @CreatedAt);", conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@SupplierID", s.SupplierID);
                                    cmd.Parameters.AddWithValue("@SupplierName", s.SupplierName);
                                    cmd.Parameters.AddWithValue("@ContactPerson", (object?)s.ContactPerson ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@PhoneNumber", (object?)s.PhoneNumber ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@EmailAddress", (object?)s.EmailAddress ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@BusinessAddress", (object?)s.BusinessAddress ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@CreatedAt", s.CreatedAt);
                                    cmd.ExecuteNonQuery();
                                }
                            }
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.Suppliers OFF;");
                        }

                        if (backup.Products.Count > 0)
                        {
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.Products ON;");
                            foreach (var p in backup.Products)
                            {
                                string? restoredImgPath = ImageStorageHelper.RestoreImageFromBase64(p.ImagePath, p.ImageBase64);
                                using (SqlCommand cmd = new SqlCommand(@"
                                    INSERT INTO dbo.Products (ProductID, SKU, ProductName, Description, CategoryID, SupplierID, PurchasePrice, UnitPrice, QuantityInStock, ReorderLevel, SupplierName, ImagePath, IsActive, CreatedAt)
                                    VALUES (@ProductID, @SKU, @ProductName, @Description, @CategoryID, @SupplierID, @PurchasePrice, @UnitPrice, @QuantityInStock, @ReorderLevel, @SupplierName, @ImagePath, @IsActive, @CreatedAt);", conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@ProductID", p.ProductID);
                                    cmd.Parameters.AddWithValue("@SKU", p.SKU);
                                    cmd.Parameters.AddWithValue("@ProductName", p.ProductName);
                                    cmd.Parameters.AddWithValue("@Description", (object?)p.Description ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@CategoryID", p.CategoryID);
                                    cmd.Parameters.AddWithValue("@SupplierID", p.SupplierID.HasValue ? p.SupplierID.Value : DBNull.Value);
                                    cmd.Parameters.AddWithValue("@PurchasePrice", p.PurchasePrice);
                                    cmd.Parameters.AddWithValue("@UnitPrice", p.UnitPrice);
                                    cmd.Parameters.AddWithValue("@QuantityInStock", p.QuantityInStock);
                                    cmd.Parameters.AddWithValue("@ReorderLevel", p.ReorderLevel);
                                    cmd.Parameters.AddWithValue("@SupplierName", (object?)p.SupplierName ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@ImagePath", (object?)restoredImgPath ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@IsActive", p.IsActive);
                                    cmd.Parameters.AddWithValue("@CreatedAt", p.CreatedAt);
                                    cmd.ExecuteNonQuery();
                                }
                            }
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.Products OFF;");
                        }

                        if (backup.StockTransactions.Count > 0)
                        {
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.StockTransactions ON;");
                            foreach (var st in backup.StockTransactions)
                            {
                                using (SqlCommand cmd = new SqlCommand(@"
                                    INSERT INTO dbo.StockTransactions (TransactionID, ProductID, SupplierID, TransactionType, Quantity, PreviousStock, NewStock, ReferenceNo, Remarks, PerformedBy, TransactionDate)
                                    VALUES (@TransactionID, @ProductID, @SupplierID, @TransactionType, @Quantity, @PreviousStock, @NewStock, @ReferenceNo, @Remarks, @PerformedBy, @TransactionDate);", conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@TransactionID", st.TransactionID);
                                    cmd.Parameters.AddWithValue("@ProductID", st.ProductID);
                                    cmd.Parameters.AddWithValue("@SupplierID", st.SupplierID.HasValue ? st.SupplierID.Value : DBNull.Value);
                                    cmd.Parameters.AddWithValue("@TransactionType", st.TransactionType);
                                    cmd.Parameters.AddWithValue("@Quantity", st.Quantity);
                                    cmd.Parameters.AddWithValue("@PreviousStock", st.PreviousStock);
                                    cmd.Parameters.AddWithValue("@NewStock", st.NewStock);
                                    cmd.Parameters.AddWithValue("@ReferenceNo", (object?)st.ReferenceNo ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@Remarks", (object?)st.Remarks ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@PerformedBy", (object?)st.PerformedBy ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@TransactionDate", st.TransactionDate);
                                    cmd.ExecuteNonQuery();
                                }
                            }
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.StockTransactions OFF;");
                        }

                        if (backup.ActivityLogs.Count > 0)
                        {
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.ActivityLogs ON;");
                            foreach (var al in backup.ActivityLogs)
                            {
                                using (SqlCommand cmd = new SqlCommand(@"
                                    INSERT INTO dbo.ActivityLogs (ActivityID, Action, RelatedRecord, Details, PerformedBy, ActivityDate)
                                    VALUES (@ActivityID, @Action, @RelatedRecord, @Details, @PerformedBy, @ActivityDate);", conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@ActivityID", al.ActivityID);
                                    cmd.Parameters.AddWithValue("@Action", al.Action);
                                    cmd.Parameters.AddWithValue("@RelatedRecord", al.RelatedRecord);
                                    cmd.Parameters.AddWithValue("@Details", (object?)al.Details ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@PerformedBy", (object?)al.PerformedBy ?? DBNull.Value);
                                    cmd.Parameters.AddWithValue("@ActivityDate", al.ActivityDate);
                                    cmd.ExecuteNonQuery();
                                }
                            }
                            ExecuteNonQuery(conn, tx, "SET IDENTITY_INSERT dbo.ActivityLogs OFF;");
                        }

                        ReseedTable(conn, tx, "dbo.Categories", backup.Categories.Count > 0 ? backup.Categories.Max(x => x.CategoryID) : 0);
                        ReseedTable(conn, tx, "dbo.Suppliers", backup.Suppliers.Count > 0 ? backup.Suppliers.Max(x => x.SupplierID) : 0);
                        ReseedTable(conn, tx, "dbo.Products", backup.Products.Count > 0 ? backup.Products.Max(x => x.ProductID) : 0);
                        ReseedTable(conn, tx, "dbo.StockTransactions", backup.StockTransactions.Count > 0 ? backup.StockTransactions.Max(x => x.TransactionID) : 0);
                        ReseedTable(conn, tx, "dbo.ActivityLogs", backup.ActivityLogs.Count > 0 ? backup.ActivityLogs.Max(x => x.ActivityID) : 0);

                        tx.Commit();
                    }
                    catch (Exception ex)
                    {
                        try { tx.Rollback(); } catch { }
                        message = $"Restore failed and was rolled back so existing data remains intact.\nError: {ex.Message}";
                        return false;
                    }
                }
            }

            ActivityLogRepository.LogSafe(
                "Data Restored",
                Path.GetFileName(filePath),
                $"Restored {backup.Products.Count} products, {backup.Categories.Count} categories, {backup.Suppliers.Count} suppliers, {backup.StockTransactions.Count} transactions.");

            message = $"Backup restored successfully.\n" +
                      $"Restored {backup.Categories.Count} categories, {backup.Suppliers.Count} suppliers, " +
                      $"{backup.Products.Count} products, {backup.StockTransactions.Count} stock transactions, and " +
                      $"{backup.ActivityLogs.Count} activity logs.";
            return true;
        }

        private InventoryBackupData ExportAllTables()
        {
            var data = new InventoryBackupData
            {
                FormatVersion = "2.0",
                ApplicationName = "InventoryManagementSystem",
                ExportedAt = DateTime.Now
            };

            using (SqlConnection conn = DbConnection.GetConnection())
            {
                conn.Open();

                using (SqlCommand cmd = new SqlCommand("SELECT CategoryID, CategoryName, Description, CreatedAt FROM dbo.Categories ORDER BY CategoryID;", conn))
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        data.Categories.Add(new CategoryBackupRow
                        {
                            CategoryID = r.GetInt32(0),
                            CategoryName = r.GetString(1),
                            Description = r.IsDBNull(2) ? null : r.GetString(2),
                            CreatedAt = r.GetDateTime(3)
                        });
                    }
                }

                using (SqlCommand cmd = new SqlCommand("SELECT SupplierID, SupplierName, ContactPerson, PhoneNumber, EmailAddress, BusinessAddress, CreatedAt FROM dbo.Suppliers ORDER BY SupplierID;", conn))
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        data.Suppliers.Add(new SupplierBackupRow
                        {
                            SupplierID = r.GetInt32(0),
                            SupplierName = r.GetString(1),
                            ContactPerson = r.IsDBNull(2) ? null : r.GetString(2),
                            PhoneNumber = r.IsDBNull(3) ? null : r.GetString(3),
                            EmailAddress = r.IsDBNull(4) ? null : r.GetString(4),
                            BusinessAddress = r.IsDBNull(5) ? null : r.GetString(5),
                            CreatedAt = r.GetDateTime(6)
                        });
                    }
                }

                using (SqlCommand cmd = new SqlCommand("SELECT ProductID, SKU, ProductName, Description, CategoryID, SupplierID, PurchasePrice, UnitPrice, QuantityInStock, ReorderLevel, SupplierName, ImagePath, IsActive, CreatedAt FROM dbo.Products ORDER BY ProductID;", conn))
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string? imgPath = r.IsDBNull(11) ? null : r.GetString(11);
                        data.Products.Add(new ProductBackupRow
                        {
                            ProductID = r.GetInt32(0),
                            SKU = r.GetString(1),
                            ProductName = r.GetString(2),
                            Description = r.IsDBNull(3) ? null : r.GetString(3),
                            CategoryID = r.GetInt32(4),
                            SupplierID = r.IsDBNull(5) ? null : r.GetInt32(5),
                            PurchasePrice = r.GetDecimal(6),
                            UnitPrice = r.GetDecimal(7),
                            QuantityInStock = r.GetInt32(8),
                            ReorderLevel = r.GetInt32(9),
                            SupplierName = r.IsDBNull(10) ? null : r.GetString(10),
                            ImagePath = imgPath,
                            ImageBase64 = ImageStorageHelper.ReadImageAsBase64(imgPath),
                            IsActive = r.GetBoolean(12),
                            CreatedAt = r.GetDateTime(13)
                        });
                    }
                }

                using (SqlCommand cmd = new SqlCommand("SELECT TransactionID, ProductID, SupplierID, TransactionType, Quantity, PreviousStock, NewStock, ReferenceNo, Remarks, PerformedBy, TransactionDate FROM dbo.StockTransactions ORDER BY TransactionID;", conn))
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        data.StockTransactions.Add(new StockTransactionBackupRow
                        {
                            TransactionID = r.GetInt32(0),
                            ProductID = r.GetInt32(1),
                            SupplierID = r.IsDBNull(2) ? null : r.GetInt32(2),
                            TransactionType = r.GetString(3),
                            Quantity = r.GetInt32(4),
                            PreviousStock = r.GetInt32(5),
                            NewStock = r.GetInt32(6),
                            ReferenceNo = r.IsDBNull(7) ? null : r.GetString(7),
                            Remarks = r.IsDBNull(8) ? null : r.GetString(8),
                            PerformedBy = r.IsDBNull(9) ? null : r.GetString(9),
                            TransactionDate = r.GetDateTime(10)
                        });
                    }
                }

                using (SqlCommand cmd = new SqlCommand("SELECT ActivityID, Action, RelatedRecord, Details, PerformedBy, ActivityDate FROM dbo.ActivityLogs ORDER BY ActivityID;", conn))
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        data.ActivityLogs.Add(new ActivityLogBackupRow
                        {
                            ActivityID = r.GetInt32(0),
                            Action = r.GetString(1),
                            RelatedRecord = r.GetString(2),
                            Details = r.IsDBNull(3) ? null : r.GetString(3),
                            PerformedBy = r.IsDBNull(4) ? null : r.GetString(4),
                            ActivityDate = r.GetDateTime(5)
                        });
                    }
                }
            }

            data.IntegrityHash = ComputeCanonicalHash(data);
            return data;
        }

        private static string ComputeCanonicalHash(InventoryBackupData source)
        {
            var payload = new
            {
                source.ApplicationName,
                source.FormatVersion,
                source.Categories,
                source.Suppliers,
                source.Products,
                source.StockTransactions,
                source.ActivityLogs
            };

            byte[] utf8 = JsonSerializer.SerializeToUtf8Bytes(payload, CanonicalHashJsonOptions);
            byte[] digest = SHA256.HashData(utf8);
            return Convert.ToHexString(digest);
        }

        private static string EncryptPayload(string plainJson, string passphrase)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(AesSaltSizeBytes);
            byte[] nonce = RandomNumberGenerator.GetBytes(AesNonceSizeBytes);
            byte[] key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, KdfIterations, HashAlgorithmName.SHA256, AesKeySizeBytes);

            byte[] plaintext = Encoding.UTF8.GetBytes(plainJson);
            byte[] ciphertext = new byte[plaintext.Length];
            byte[] tag = new byte[AesTagSizeBytes];

            using (var aes = new AesGcm(key, AesTagSizeBytes))
            {
                aes.Encrypt(nonce, plaintext, ciphertext, tag);
            }

            CryptographicOperations.ZeroMemory(key);

            var env = new EncryptedBackupEnvelope
            {
                EnvelopeFormat = "IMS-AES256-GCM-V1",
                SaltBase64 = Convert.ToBase64String(salt),
                NonceBase64 = Convert.ToBase64String(nonce),
                TagBase64 = Convert.ToBase64String(tag),
                CiphertextBase64 = Convert.ToBase64String(ciphertext)
            };

            return JsonSerializer.Serialize(env, JsonOptions);
        }

        private static bool TryDecryptPayload(string envelopeJson, string passphrase, out string plainJson, out string error)
        {
            plainJson = string.Empty;
            error = string.Empty;

            try
            {
                EncryptedBackupEnvelope? env = JsonSerializer.Deserialize<EncryptedBackupEnvelope>(envelopeJson, JsonOptions);
                if (env == null ||
                    string.IsNullOrWhiteSpace(env.SaltBase64) ||
                    string.IsNullOrWhiteSpace(env.NonceBase64) ||
                    string.IsNullOrWhiteSpace(env.TagBase64) ||
                    string.IsNullOrWhiteSpace(env.CiphertextBase64))
                {
                    error = "Encrypted backup header is incomplete or corrupted.";
                    return false;
                }

                byte[] salt = Convert.FromBase64String(env.SaltBase64);
                byte[] nonce = Convert.FromBase64String(env.NonceBase64);
                byte[] tag = Convert.FromBase64String(env.TagBase64);
                byte[] ciphertext = Convert.FromBase64String(env.CiphertextBase64);

                byte[] key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, KdfIterations, HashAlgorithmName.SHA256, AesKeySizeBytes);
                byte[] plaintext = new byte[ciphertext.Length];

                try
                {
                    using var aes = new AesGcm(key, AesTagSizeBytes);
                    aes.Decrypt(nonce, ciphertext, tag, plaintext);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(key);
                }

                plainJson = Encoding.UTF8.GetString(plaintext);
                return true;
            }
            catch (AuthenticationTagMismatchException)
            {
                error = "Incorrect backup passphrase or tampered encrypted backup file.";
                return false;
            }
            catch (Exception ex)
            {
                error = $"Failed to decrypt backup: {ex.Message}";
                return false;
            }
        }

        private static void ExecuteNonQuery(SqlConnection conn, SqlTransaction tx, string sql)
        {
            using (SqlCommand cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.ExecuteNonQuery();
            }
        }

        private static void ReseedTable(SqlConnection conn, SqlTransaction tx, string tableName, int seedValue)
        {
            using (SqlCommand cmd = new SqlCommand($"DBCC CHECKIDENT ('{tableName}', RESEED, {seedValue});", conn, tx))
            {
                cmd.ExecuteNonQuery();
            }
        }
    }
}
