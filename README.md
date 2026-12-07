# Inventory Pro — Inventory and Stock Management System

A desktop **Inventory and Stock Management System** built with **C# Windows Forms (`.NET 9.0-windows`)**, **ADO.NET (`Microsoft.Data.SqlClient`)**, and **Microsoft SQL Server**.

---

## Core Features

1. **Dashboard**
   - Live KPI summary cards with smooth 60 FPS count-up easing (Total Products, Total Stock, Low Stock Items, Total Inventory Value), animated Stock Overview donut chart, paginated Inventory List with status badges, Quick Actions, sliding sidebar indicator, non-blocking slide-in toast notifications, and recent activity feed.
   - Supports live **Dark Mode / Light Mode** switching.
2. **Product Management**
   - Full CRUD operations, portable product photo import (`%LocalAppData%\InventoryPro\ProductImages`), multi-filter search (ID, SKU, name, category, stock status), product details inspector, and transactional **Bulk CSV Import**.
3. **Category & Supplier Management**
   - Create, search, update, and delete categories and vendor profiles with foreign-key protection so categories/suppliers still linked to products cannot be orphaned.
4. **Stock In, Stock Out & Adjustments**
   - Atomic SQL transaction (`SqlTransaction`) stock updates with **Quick SKU Lookup / Continuous Barcode Scan** (repeat scans auto-increment quantity), insufficient-stock prevention on Stock Out, and Administrator controlled stock adjustments.
5. **Low-Stock Alerts**
   - Automatic detection of items at or below reorder level with 1-click quick restocking.
6. **Reports, CSV Export & Print / PDF Preview**
   - 7 built-in reports (Current Inventory, Low-Stock, Out-of-Stock, Stock-In, Stock-Out, Stock Movement History, and Inventory Value Summary) with **Export CSV** and landscape **Print / Save as PDF** preview.
7. **Role-Based Access Control & Security**
   - **Single Administrator + Standard Staff (`User`) roles** enforced in both the application layer and SQL Server (`UX_Users_SingleAdmin` filtered unique index).
   - **PBKDF2-HMAC-SHA256** salted password hashing, password complexity & live strength meter, temporary lockout after repeated failed logins, 1-click Admin account unlock, idle session auto-lock (`Ctrl+L` quick lock), and Admin password re-verification on destructive actions.
   - **Verified Backups & Sample Data Seeder**: Standard SHA-256 signed `.json` backups, password-protected AES-256 `.imsbak` backups, automatic rolling backups on exit, and 1-click **Load / Clear Sample Data** (`DEMO-*` tagged items that preserve user-created records).

---

## SQL Server Database Schema (`InventoryManagementDB`)

| Table | Purpose |
| :--- | :--- |
| `dbo.Categories` | Product categories (`CategoryID`, `CategoryName`, `Description`) |
| `dbo.Suppliers` | Vendor directory (`SupplierID`, `SupplierName`, `ContactPerson`, `PhoneNumber`, `EmailAddress`, `BusinessAddress`) |
| `dbo.Products` | Master inventory catalog (`ProductID`, `SKU`, `ProductName`, `CategoryID`, `SupplierID`, `PurchasePrice`, `UnitPrice`, `QuantityInStock`, `ReorderLevel`, `ImagePath`) |
| `dbo.StockTransactions` | Immutable ledger of `IN`, `OUT`, and `ADJUST` stock movements with `PreviousStock`, `NewStock`, and `PerformedBy` |
| `dbo.ActivityLogs` | System and security audit trail (`User Login`, `Failed Login`, `Product Added`, `Stock Received`, `Backup Created`, etc.) |
| `dbo.Users` | Registered accounts with salted PBKDF2 hashes, lockout tracking, and `UX_Users_SingleAdmin` unique constraint |

---

## How to Run

1. Open `InventoryManagementSystem.sln` in **Visual Studio 2022+** and press **`F5`**, or run from PowerShell:
   ```powershell
   dotnet run --project InventoryManagementSystem/InventoryManagementSystem.csproj
   ```
2. On first launch:
   - `DatabaseInitializer` automatically connects to `(localdb)\MSSQLLocalDB` or `.\SQLEXPRESS` (or opens the guided SQL Server Connection Setup dialog if needed) and creates `InventoryManagementDB` with all 6 tables and indexes.
   - If no Administrator account exists yet, the **Initial Administrator Setup** window prompts you to create the single Admin account.
3. To create the schema manually in **SQL Server Management Studio (SSMS)**, run `InventoryManagementSystem/Database/DatabaseSetup.sql`.
