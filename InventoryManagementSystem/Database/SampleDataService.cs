using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using InventoryManagementSystem.Security;

namespace InventoryManagementSystem.Database
{
    /// <summary>
    /// Seeds and removes isolated, realistic sample inventory data (tagged with DEMO-* SKUs)
    /// for instant product demonstrations without ever modifying or deleting user-created records.
    /// </summary>
    public class SampleDataService
    {
        public const string DemoSkuPrefix = "DEMO-";
        private const string DemoEmailDomain = "@demo.inventorypro.local";
        private const string DemoCategoryMarker = "[Sample]";

        private sealed record SeedCategory(string Name, string Description);
        private sealed record SeedSupplier(string Name, string Contact, string Phone, string Email, string Address);
        private sealed record SeedProduct(
            string Sku,
            string Name,
            string Description,
            string CategoryName,
            string SupplierName,
            decimal PurchasePrice,
            decimal UnitPrice,
            int InitialInQty,
            int OutQty,
            int ReorderLevel,
            int DaysAgoIn,
            int DaysAgoOut);

        private static readonly SeedCategory[] Categories =
        {
            new("Electronics", "Monitors, barcode scanners, and workstation hardware [Sample]"),
            new("Accessories", "Keyboards, mice, headsets, and USB hubs [Sample]"),
            new("Networking", "Routers, gigabit switches, and Cat6 cabling [Sample]"),
            new("Office Supplies", "Thermal labels, printer paper, and packaging tape [Sample]"),
            new("Storage & Media", "External SSDs, flash drives, and backup media [Sample]")
        };

        private static readonly SeedSupplier[] Suppliers =
        {
            new("Apex Tech Distribution", "Marco Santos", "+63 917 555 0142", "sales" + DemoEmailDomain, "Makati Business Park, Metro Manila"),
            new("Pacific Peripherals Co.", "Elena Reyes", "+63 918 555 0198", "orders" + DemoEmailDomain, "Ortigas Center, Pasig City"),
            new("Metro Office & Packaging", "Daniel Cruz", "+63 919 555 0234", "supply" + DemoEmailDomain, "Quezon Avenue, Quezon City"),
            new("Vertex Network Systems", "Sophia Lim", "+63 920 555 0311", "dispatch" + DemoEmailDomain, "Cebu IT Park, Cebu City")
        };

        // 15 balanced sample products: 10 In Stock, 3 Low Stock, 2 Out of Stock
        private static readonly SeedProduct[] Products =
        {
            new("DEMO-101", "27\" IPS Business Monitor", "27-inch QHD 75Hz anti-glare monitor", "Electronics", "Apex Tech Distribution", 8900m, 12450m, 24, 6, 6, 12, 2),
            new("DEMO-102", "Wireless 2D Barcode Scanner", "USB & 2.4GHz handheld QR/1D scanner", "Electronics", "Apex Tech Distribution", 1850m, 2790m, 20, 5, 5, 10, 0),
            new("DEMO-103", "Thermal Receipt & Label Printer", "Direct thermal desktop shipping printer", "Electronics", "Metro Office & Packaging", 3400m, 4950m, 12, 9, 5, 11, 1), // Low Stock (3 <= 5)
            new("DEMO-104", "Mechanical Tactile Keyboard", "Full-size hot-swappable office keyboard", "Accessories", "Pacific Peripherals Co.", 1650m, 2490m, 30, 8, 8, 9, 3),
            new("DEMO-105", "Ergonomic Wireless Mouse", "Silent-click multi-device optical mouse", "Accessories", "Pacific Peripherals Co.", 620m, 995m, 45, 11, 10, 8, 0),
            new("DEMO-106", "USB-C 7-in-1 Docking Hub", "100W PD pass-through + 4K HDMI hub", "Accessories", "Pacific Peripherals Co.", 1150m, 1790m, 10, 10, 6, 13, 2), // Out of Stock (0)
            new("DEMO-107", "Noise-Canceling USB Headset", "Dual-mic stereo call center headset", "Accessories", "Pacific Peripherals Co.", 1280m, 1950m, 18, 4, 5, 7, 1),
            new("DEMO-108", "24-Port Gigabit Unmanaged Switch", "Rackmount metal fanless gigabit switch", "Networking", "Vertex Network Systems", 3900m, 5650m, 14, 3, 4, 14, 4),
            new("DEMO-109", "Dual-Band Wi-Fi 6 Access Point", "Ceiling-mount PoE enterprise access point", "Networking", "Vertex Network Systems", 4600m, 6800m, 10, 7, 4, 9, 1), // Low Stock (3 <= 4)
            new("DEMO-110", "Cat6 UTP Patch Cable Box (305m)", "Pure copper 23AWG gigabit pull box", "Networking", "Vertex Network Systems", 3100m, 4450m, 16, 4, 5, 6, 2),
            new("DEMO-111", "4x6 Direct Thermal Labels (500/roll)", "Perforated smudge-free shipping roll", "Office Supplies", "Metro Office & Packaging", 210m, 360m, 80, 20, 15, 5, 0),
            new("DEMO-112", "A4 Multi-Purpose Copy Paper (Box/5)", "80gsm bright white laser/inkjet reams", "Office Supplies", "Metro Office & Packaging", 920m, 1350m, 25, 19, 8, 8, 1), // Low Stock (6 <= 8)
            new("DEMO-113", "Heavy-Duty Acrylic Packing Tape (6pk)", "48mm x 100m industrial carton sealing", "Office Supplies", "Metro Office & Packaging", 260m, 420m, 40, 10, 12, 7, 3),
            new("DEMO-114", "1TB Portable NVMe USB-C SSD", "1050MB/s shock-resistant backup drive", "Storage & Media", "Apex Tech Distribution", 3650m, 5290m, 15, 3, 4, 10, 2),
            new("DEMO-115", "128GB High-Speed USB 3.2 Flash Drive", "Metal casing plug-and-play thumb drive", "Storage & Media", "Apex Tech Distribution", 390m, 650m, 12, 12, 6, 11, 1) // Out of Stock (0)
        };

        public bool HasSampleData()
        {
            try
            {
                using SqlConnection conn = DbConnection.GetConnection();
                conn.Open();
                using SqlCommand cmd = new SqlCommand(
                    "SELECT COUNT(1) FROM dbo.Products WHERE SKU LIKE @Prefix;", conn);
                cmd.Parameters.AddWithValue("@Prefix", DemoSkuPrefix + "%");
                int count = Convert.ToInt32(cmd.ExecuteScalar());
                return count > 0;
            }
            catch
            {
                return false;
            }
        }

        public bool LoadSampleData(out string message)
        {
            if (!SessionManager.IsAdmin)
            {
                message = "Access denied: Administrator privileges are required to load sample data.";
                return false;
            }

            int? userId = SessionManager.CurrentUser?.UserID;
            string actor = SessionManager.CurrentUser?.Username ?? "Admin";

            try
            {
                using SqlConnection conn = DbConnection.GetConnection();
                conn.Open();
                using SqlTransaction tx = conn.BeginTransaction();

                var categoryIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var c in Categories)
                {
                    int id = EnsureCategory(conn, tx, c.Name, c.Description);
                    categoryIds[c.Name] = id;
                }

                var supplierIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in Suppliers)
                {
                    int id = EnsureSupplier(conn, tx, s);
                    supplierIds[s.Name] = id;
                }

                int addedProducts = 0;
                int addedTransactions = 0;

                foreach (var p in Products)
                {
                    using (SqlCommand existsCmd = new SqlCommand(
                        "SELECT COUNT(1) FROM dbo.Products WHERE SKU = @SKU;", conn, tx))
                    {
                        existsCmd.Parameters.AddWithValue("@SKU", p.Sku);
                        if (Convert.ToInt32(existsCmd.ExecuteScalar()) > 0)
                            continue;
                    }

                    int catId = categoryIds[p.CategoryName];
                    int supId = supplierIds[p.SupplierName];
                    int finalQty = Math.Max(0, p.InitialInQty - p.OutQty);

                    int productId;
                    const string insertProductSql = @"
                        INSERT INTO dbo.Products
                            (SKU, ProductName, Description, CategoryID, SupplierID, PurchasePrice, UnitPrice, QuantityInStock, ReorderLevel, SupplierName, IsActive, CreatedAt)
                        VALUES
                            (@SKU, @Name, @Desc, @CatID, @SupID, @PurchasePrice, @UnitPrice, @Qty, @Reorder, @SupName, 1, @CreatedAt);
                        SELECT CAST(SCOPE_IDENTITY() AS INT);";

                    DateTime createdDate = DateTime.Now.AddDays(-Math.Max(p.DaysAgoIn, 1)).AddHours(-2);
                    using (SqlCommand prodCmd = new SqlCommand(insertProductSql, conn, tx))
                    {
                        prodCmd.Parameters.AddWithValue("@SKU", p.Sku);
                        prodCmd.Parameters.AddWithValue("@Name", p.Name);
                        prodCmd.Parameters.AddWithValue("@Desc", p.Description);
                        prodCmd.Parameters.AddWithValue("@CatID", catId);
                        prodCmd.Parameters.AddWithValue("@SupID", supId);
                        prodCmd.Parameters.AddWithValue("@PurchasePrice", p.PurchasePrice);
                        prodCmd.Parameters.AddWithValue("@UnitPrice", p.UnitPrice);
                        prodCmd.Parameters.AddWithValue("@Qty", finalQty);
                        prodCmd.Parameters.AddWithValue("@Reorder", p.ReorderLevel);
                        prodCmd.Parameters.AddWithValue("@SupName", p.SupplierName);
                        prodCmd.Parameters.AddWithValue("@CreatedAt", createdDate);
                        productId = Convert.ToInt32(prodCmd.ExecuteScalar());
                    }
                    addedProducts++;

                    // Initial Stock In delivery
                    DateTime inDate = DateTime.Now.AddDays(-p.DaysAgoIn).AddMinutes(-45);
                    InsertTransaction(
                        conn, tx, productId, supId, userId, "IN",
                        p.InitialInQty, 0, p.InitialInQty,
                        $"PO-DEMO-{1000 + addedProducts}",
                        "Initial sample warehouse delivery",
                        actor, inDate);
                    addedTransactions++;

                    // Follow-up Stock Out dispatch
                    if (p.OutQty > 0)
                    {
                        DateTime outDate = p.DaysAgoOut == 0
                            ? DateTime.Now.AddMinutes(-15)
                            : DateTime.Now.AddDays(-p.DaysAgoOut).AddHours(-1);
                        InsertTransaction(
                            conn, tx, productId, null, userId, "OUT",
                            p.OutQty, p.InitialInQty, finalQty,
                            $"SO-DEMO-{2000 + addedProducts}",
                            "Sample customer order fulfillment",
                            actor, outDate);
                        addedTransactions++;
                    }
                }

                tx.Commit();

                if (addedProducts == 0)
                {
                    message = "Sample inventory data is already loaded.";
                    return true;
                }

                ActivityLogRepository.LogSafe(
                    "Sample Data Loaded",
                    $"{addedProducts} DEMO Products",
                    $"Seeded {addedProducts} sample products and {addedTransactions} stock movements.");

                message = $"Loaded {addedProducts} sample products and {addedTransactions} stock movements.";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Failed to load sample data: {ex.Message}";
                return false;
            }
        }

        public bool ClearSampleData(out string message)
        {
            if (!SessionManager.IsAdmin)
            {
                message = "Access denied: Administrator privileges are required to clear sample data.";
                return false;
            }

            try
            {
                using SqlConnection conn = DbConnection.GetConnection();
                conn.Open();
                using SqlTransaction tx = conn.BeginTransaction();

                const string cleanupSql = @"
                    DELETE st
                    FROM dbo.StockTransactions st
                    INNER JOIN dbo.Products p ON st.ProductID = p.ProductID
                    WHERE p.SKU LIKE @SkuPrefix;

                    DELETE FROM dbo.Products
                    WHERE SKU LIKE @SkuPrefix;

                    SELECT @@ROWCOUNT;";

                int removedProducts;
                using (SqlCommand cmd = new SqlCommand(cleanupSql, conn, tx))
                {
                    cmd.Parameters.AddWithValue("@SkuPrefix", DemoSkuPrefix + "%");
                    removedProducts = Convert.ToInt32(cmd.ExecuteScalar());
                }

                // Remove sample suppliers ONLY if no remaining real products/transactions reference them
                const string deleteSuppliersSql = @"
                    DELETE s
                    FROM dbo.Suppliers s
                    WHERE s.EmailAddress LIKE @EmailSuffix
                      AND NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.SupplierID = s.SupplierID)
                      AND NOT EXISTS (SELECT 1 FROM dbo.StockTransactions st WHERE st.SupplierID = s.SupplierID);";
                using (SqlCommand supCmd = new SqlCommand(deleteSuppliersSql, conn, tx))
                {
                    supCmd.Parameters.AddWithValue("@EmailSuffix", "%" + DemoEmailDomain);
                    supCmd.ExecuteNonQuery();
                }

                // Remove sample-created categories ONLY if marked [Sample] and completely unused by real products
                const string deleteCategoriesSql = @"
                    DELETE c
                    FROM dbo.Categories c
                    WHERE c.Description LIKE @CatMarker
                      AND NOT EXISTS (SELECT 1 FROM dbo.Products p WHERE p.CategoryID = c.CategoryID);";
                using (SqlCommand catCmd = new SqlCommand(deleteCategoriesSql, conn, tx))
                {
                    catCmd.Parameters.AddWithValue("@CatMarker", "%" + DemoCategoryMarker + "%");
                    catCmd.ExecuteNonQuery();
                }

                tx.Commit();

                if (removedProducts == 0)
                {
                    message = "No sample products were found to clear.";
                    return true;
                }

                ActivityLogRepository.LogSafe(
                    "Sample Data Cleared",
                    $"{removedProducts} DEMO Products",
                    "Removed DEMO-* sample products while preserving all user-created records.");

                message = $"Cleared {removedProducts} sample products (your own records were preserved).";
                return true;
            }
            catch (Exception ex)
            {
                message = $"Failed to clear sample data: {ex.Message}";
                return false;
            }
        }

        private static int EnsureCategory(SqlConnection conn, SqlTransaction tx, string name, string description)
        {
            using (SqlCommand findCmd = new SqlCommand(
                "SELECT TOP 1 CategoryID FROM dbo.Categories WHERE CategoryName = @Name;", conn, tx))
            {
                findCmd.Parameters.AddWithValue("@Name", name);
                object? existing = findCmd.ExecuteScalar();
                if (existing != null && existing != DBNull.Value)
                    return Convert.ToInt32(existing);
            }

            using SqlCommand insCmd = new SqlCommand(@"
                INSERT INTO dbo.Categories (CategoryName, Description)
                VALUES (@Name, @Desc);
                SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tx);
            insCmd.Parameters.AddWithValue("@Name", name);
            insCmd.Parameters.AddWithValue("@Desc", description);
            return Convert.ToInt32(insCmd.ExecuteScalar());
        }

        private static int EnsureSupplier(SqlConnection conn, SqlTransaction tx, SeedSupplier s)
        {
            using (SqlCommand findCmd = new SqlCommand(
                "SELECT TOP 1 SupplierID FROM dbo.Suppliers WHERE SupplierName = @Name;", conn, tx))
            {
                findCmd.Parameters.AddWithValue("@Name", s.Name);
                object? existing = findCmd.ExecuteScalar();
                if (existing != null && existing != DBNull.Value)
                    return Convert.ToInt32(existing);
            }

            using SqlCommand insCmd = new SqlCommand(@"
                INSERT INTO dbo.Suppliers (SupplierName, ContactPerson, PhoneNumber, EmailAddress, BusinessAddress)
                VALUES (@Name, @Contact, @Phone, @Email, @Addr);
                SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tx);
            insCmd.Parameters.AddWithValue("@Name", s.Name);
            insCmd.Parameters.AddWithValue("@Contact", s.Contact);
            insCmd.Parameters.AddWithValue("@Phone", s.Phone);
            insCmd.Parameters.AddWithValue("@Email", s.Email);
            insCmd.Parameters.AddWithValue("@Addr", s.Address);
            return Convert.ToInt32(insCmd.ExecuteScalar());
        }

        private static void InsertTransaction(
            SqlConnection conn,
            SqlTransaction tx,
            int productId,
            int? supplierId,
            int? userId,
            string txType,
            int qty,
            int prevStock,
            int newStock,
            string refNo,
            string remarks,
            string actor,
            DateTime txDate)
        {
            using SqlCommand cmd = new SqlCommand(@"
                INSERT INTO dbo.StockTransactions
                    (ProductID, SupplierID, UserID, TransactionType, Quantity, PreviousStock, NewStock, ReferenceNo, Remarks, PerformedBy, TransactionDate)
                VALUES
                    (@ProdID, @SupID, @UserID, @Type, @Qty, @Prev, @New, @Ref, @Remarks, @Actor, @TxDate);", conn, tx);
            cmd.Parameters.AddWithValue("@ProdID", productId);
            cmd.Parameters.AddWithValue("@SupID", (object?)supplierId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@UserID", (object?)userId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@Type", txType);
            cmd.Parameters.AddWithValue("@Qty", qty);
            cmd.Parameters.AddWithValue("@Prev", prevStock);
            cmd.Parameters.AddWithValue("@New", newStock);
            cmd.Parameters.AddWithValue("@Ref", refNo);
            cmd.Parameters.AddWithValue("@Remarks", remarks);
            cmd.Parameters.AddWithValue("@Actor", actor);
            cmd.Parameters.AddWithValue("@TxDate", txDate);
            cmd.ExecuteNonQuery();
        }
    }
}
