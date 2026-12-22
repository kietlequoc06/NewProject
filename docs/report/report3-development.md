# Report 3: Core Feature Development Report (Development Phase)

## Development Progress Overview
- `T-000` (`FEAT-00`): Repository bootstrap, solution scaffolding, and GitHub Actions CI smoke test — **Done** (PR #1 merged).
- `T-001` & `T-002` (`FEAT-01`): Authentication, RBAC (`Admin`/`Cashier`), Staff Management (EF Core SQLite + Services + WPF MVVM UI) — **Done** (PR #2 merged).
- `T-003` & `T-004` (`FEAT-02`): Book & Category Management + Quick Counter Search (EF Core 1–N `Categories`–`Books`, `CategoryService`, `BookService`, `CatalogModuleFactory`, WPF Catalog MVVM tab) — **Done** (PR #3 merged).
- `T-005` & `T-006` (`FEAT-03`): POS Counter Sales, Atomic EF Core Stock Deduction Transaction, Order History RBAC & Receipt Export (`SaleOrders`/`SaleOrderItems`, `PosOrderService`, `EfPosOrderRepository`, `PosModuleFactory`, WPF POS & Order History MVVM tabs + `ReceiptWindow`) — **Done** (PR #4 merged).
- `T-007` & `T-008` (`FEAT-04`): Inventory Stock-In Transactions & Multithreaded Low-Stock Alert Monitoring (`StockReceipts`/`StockReceiptItems`, `InventoryService`, `EfInventoryRepository`, `LowStockMonitor`, `SqliteWriteLockRegistry`, `InventoryModuleFactory`, WPF header alert badge + Inventory & Alerts MVVM tab) — **Done** (PR #5 merged).
- `T-009` & `T-010` (`FEAT-05` & `FEAT-07`): AI Counter Book Recommendation Assistant & Smart Sales Trend Analysis (`AiAssistantService`, `AiResponseParser`, `EfAiDataRepository`, `EnvFileLoader`, `GeminiRestAiClient`, `AiModuleFactory`, Anti-Hallucination Guardrail, Hybrid Local Fallback, WPF POS AI panel + Admin AI Insights tab) — **Done** (PR #6 merged).
- `T-011` & `T-012` (`FEAT-06`): Customer Membership, Atomic Loyalty Points Redemption/Earning & Counter Purchase History (EF Core 9-table schema `Customers` + `CustomerOrderRecords`, `CustomerService`, `EfCustomerRepository`, `CustomerModuleFactory`, WPF **Khách hàng** MVVM tab & POS loyalty checkout) — **Done** (PR #7 merged).
- `T-013` (`CICD-01`): GitHub Actions CI/CD upgrade with `.trx` test artifact (`test-results`) and automated `win-x64` WPF desktop packaging (`publish-wpf` → `BookstorePOS-win-x64`), local `dotnet publish` verification, and Living Report completion — **Implemented & Verified (`in_review`)**.

## Implemented Features
### `FEAT-01`: Authentication, Role-Based Access Control (`Admin`/`Cashier`) & Staff Management
- **Database Initialization & Idempotent Seeding (`IBookstoreAuthEnvironment.InitializeAsync`):** Automatically creates SQLite schema (`StaffAccounts` with unique index `IX_StaffAccounts_NormalizedUsername`) and idempotently seeds default Admin (`admin` / `Admin@123`, stored strictly as salted PBKDF2-SHA256 hash).
- **Login & Session Management (`IAuthService.LoginAsync`):**
  - Trims leading/trailing spaces and matches `Username` case-insensitively via `NormalizedUsername`.
  - Verifies password case-sensitively without trimming using constant-time comparison (`CryptographicOperations.FixedTimeEquals`).
  - Blocks inactive accounts (`IsActive == false`) with a distinct error message.
- **Role-Based Permission Check (`IAuthService.HasPermission`):**
  - `Admin` satisfies both `UserRole.Admin` and `UserRole.Cashier`.
  - `Cashier` satisfies only `UserRole.Cashier` and is denied `UserRole.Admin`.
  - `null` session is denied all roles.
- **Staff Account Management (`IStaffService` — Admin-only):**
  - `CreateStaffAsync`: Enforces Admin role, validates username (3–50 chars after trim, no internal whitespace), password (≥ 6 chars), non-empty full name, valid `UserRole`, and case-insensitive uniqueness; persists to SQLite.
  - `GetAllStaffAsync`: Enforces Admin role and returns all staff ordered by `Id` ascending.
  - `SetStaffActiveAsync`: Enforces Admin role, prevents Admin self-deactivation (`actor.StaffId == staffId && !isActive`), rejects non-existent IDs, and toggles account active status.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - `LoginWindow`: Async login form with clear error banner and busy-state indicator.
  - `MainWindow`: Displays active staff full name, username, role badge, Logout button (returns cleanly to `LoginWindow`), POS Overview tab, and an Admin-only Staff Management tab (create staff + DataGrid with Lock/Unlock toggle).
  - `[CHÈN HÌNH 3.1: Màn hình Đăng nhập & Quản lý Nhân viên]`

### `FEAT-02`: Book & Category Management + Quick Counter Search
- **Database Schema & Backward-Compatible Initialization (`BookstoreDatabaseInitializer` + `IBookstoreCatalogEnvironment.InitializeAsync`):**
  - Extends `BookstoreDbContext` with `Categories` (`IX_Categories_NormalizedName` unique index) and `Books` (`IX_Books_NormalizedIsbn` unique index, `IX_Books_CategoryId` index, FK `Books.CategoryId -> Categories.Id` with `DeleteBehavior.Restrict`).
  - Idempotent DDL fallback (`CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS`) safely upgrades legacy `FEAT-01` local SQLite databases without losing existing `StaffAccounts` data, while fresh databases initialize with `0` categories and `0` books.
- **Category Management (`ICategoryService` / `CategoryService`):**
  - `CreateCategoryAsync` & `UpdateCategoryAsync` (Admin-only): Trims `Name` (2–100 chars), normalizes blank `Description` to `null`, enforces case-insensitive uniqueness via `NormalizedName` (including Unicode/Vietnamese), and supports self-casing updates (`Id != request.Id`).
  - `GetCategoriesAsync` (`Admin` & `Cashier`): Filters `IsActive` by default (`includeInactive = false`) and sorts ascending by `Name` (case-insensitive) then `Id`.
- **Book Management (`IBookService` / `BookService`):**
  - `CreateBookAsync` (Admin-only): Validates `Isbn` (3–32 chars, no internal whitespace, case-insensitive unique), `Title` (1–200), `Author` (1–150), optional `Publisher`, active existing `CategoryId`, `UnitPrice > 0`, `InitialStock >= 0`, `LowStockThreshold >= 0`; computes `IsLowStock = (StockQuantity <= LowStockThreshold)`.
  - `UpdateBookAsync` (Admin-only): Preserves `StockQuantity` intact (never overwrites inventory directly), recomputes `IsLowStock`, allows keeping the book's current category even if inactive while blocking switches to inactive/missing categories, and enforces ISBN uniqueness against other books.
  - `SetBookActiveAsync` (Admin-only): Soft-toggles selling status (`IsActive`) persistently.
- **Quick Counter Lookup & Search (`GetBookByIdAsync`, `GetBookByIsbnAsync`, `SearchBooksAsync` — `Admin` & `Cashier`):**
  - Supports case-insensitive trimmed ISBN lookup and combined search by keyword (`Isbn`, `Title`, or `Author`, Unicode case-insensitive), `CategoryId`, `IncludeInactive` (default `false`), and `LowStockOnly`, sorted by `Title` (case-insensitive) then `Id`.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - Migrated `App.xaml.cs` to `CatalogModuleFactory.CreateForSqlite` sharing the single local SQLite DB.
  - Added **Sách & Thể loại** tab on `MainWindow` backed by `CatalogViewModel`: quick search bar (keyword + Enter key binding, category filter, low-stock checkbox, inactive toggle), Books `DataGrid` with color-coded `IsLowStock` badge (`Sắp hết` / `Đủ hàng`), and an Admin-only right-hand management panel for Book & Category CRUD (`Cashier` sees read-only search & lookup only).
  - `[CHÈN HÌNH 3.2: Màn hình Quản lý Sách & Thể loại]`

### `FEAT-03`: POS Counter Sales, Atomic Stock Deduction Transaction, Order History & Receipt Export
- **Database Schema & Legacy Upgrade (`BookstoreDbContext` + `BookstoreDatabaseInitializer` + `PosModuleFactory`):**
  - Extended `BookstoreDbContext` with `SaleOrders` (`IX_SaleOrders_OrderCode` unique index, `IX_SaleOrders_StaffId`, `IX_SaleOrders_CreatedAtUtc`, FK `StaffId -> StaffAccounts.Id` with `DeleteBehavior.Restrict`) and `SaleOrderItems` (`IX_SaleOrderItems_SaleOrderId`, `IX_SaleOrderItems_BookId`, FK `SaleOrderId -> SaleOrders.Id` with `DeleteBehavior.Cascade`, FK `BookId -> Books.Id` with `DeleteBehavior.Restrict`).
  - Added idempotent DDL statements in `BookstoreDatabaseInitializer` so existing `FEAT-01`/`FEAT-02` local WPF SQLite databases upgrade safely without data loss while preserving 100% compatibility with `AuthModuleFactory` and `CatalogModuleFactory`.
- **POS Order Creation, Validation, Merging & Atomic Transaction (`IPosOrderService.CreateOrderAsync` / `PosOrderService` + `EfPosOrderRepository`):**
  - Enforces logged-in staff (`Admin` or `Cashier`) and verifies inside the transaction that the staff account still exists and is active (`IsActive == true`).
  - Validates cart items (`BookId > 0`, `Quantity > 0`), `DiscountPercent` in `[0, 100]`, valid `PaymentMethod`, `AmountPaid >= TotalAmount`, and merges duplicate `BookId` line items before stock validation and persistence.
  - Calculates `LineTotal = UnitPrice * Quantity`, `Subtotal`, `DiscountAmount = Math.Round(Subtotal * DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero)`, `TotalAmount`, and `ChangeAmount` via `PosPricingCalculator`.
  - Captures immutable book snapshots (`BookIsbnSnapshot`, `BookTitleSnapshot`, `UnitPriceSnapshot`) inside `SaleOrderItems` so later price/title/ISBN edits do not alter historical orders.
  - Executes stock deduction and order insertion inside a single EF Core transaction (`BeginTransactionAsync(IsolationLevel.Serializable)` + conditional atomic `ExecuteUpdateAsync` checking `IsActive && StockQuantity >= qty` in deterministic `BookId` order + per-database `SemaphoreSlim` write serialization), guaranteeing all-or-nothing rollback on any shortage/inactive item and zero overselling under `Task.WhenAll` concurrency.
  - Generates unique invoice codes (`INV-yyyyMMdd-XXXXXX`) verified against `SaleOrders`.
- **Order History RBAC & Receipt Formatting (`GetOrderByIdAsync`, `GetOrderByCodeAsync`, `GetOrdersAsync`, `FormatReceiptTextAsync`):**
  - `Admin` can view and filter all staff orders by `FromUtc`, `ToUtc`, `StaffId`, and case-insensitive `OrderCodeKeyword` (sorted by `CreatedAtUtc` desc, then `Id` desc).
  - `Cashier` can only query, view, and export receipts for orders created by themselves (`order.StaffId == actor.StaffId`); requests targeting another staff member are rejected.
  - `FormatReceiptTextAsync` outputs a structured text receipt containing `OrderCode`, UTC timestamp, `StaffName`, optional `CustomerName`, line items (`Title`, `Isbn`, `Quantity`, `UnitPrice`, `LineTotal`), `Subtotal`, discount, `TotalAmount`, `PaymentMethod`, `AmountPaid`, and `ChangeAmount`.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - Migrated `App.xaml.cs` to `PosModuleFactory.CreateForSqlite` on the shared local SQLite database.
  - Replaced placeholder overview tab with a full **Bán hàng POS** MVVM workspace (`PosViewModel`): quick counter book search, shopping cart with `+`/`-`/`X`/Clear controls, customer name, discount %, payment method selector, amount paid + "Đủ tiền" shortcut, real-time totals & change calculation, and async checkout that refreshes Catalog stock + Order History and opens `ReceiptWindow` (preview, Copy, Save `.txt`).
  - Added **Lịch sử Hóa đơn** tab (`OrderHistoryViewModel`) with OrderCode/Date filters, RBAC scope indicator, snapshot item detail grid, and **Xem / Lưu biên lai** action.
  - `[CHÈN HÌNH 3.3: Màn hình Bán hàng Quầy POS & Biên lai Hóa đơn]`

### `FEAT-04`: Inventory Stock-In Transactions & Multithreaded Low-Stock Alert Monitoring
- **Database Schema & Legacy Upgrade (`BookstoreDbContext` + `BookstoreDatabaseInitializer` + `InventoryModuleFactory`):**
  - Extended `BookstoreDbContext` to 7 tables by adding `StockReceipts` (`IX_StockReceipts_ReceiptCode` unique index, `IX_StockReceipts_StaffId`, `IX_StockReceipts_CreatedAtUtc`, FK `StaffId -> StaffAccounts.Id` `Restrict`) and `StockReceiptItems` (`IX_StockReceiptItems_StockReceiptId`, `IX_StockReceiptItems_BookId`, FK `StockReceiptId -> StockReceipts.Id` `Cascade`, FK `BookId -> Books.Id` `Restrict`).
  - Added idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS` DDL statements in `BookstoreDatabaseInitializer` so legacy `FEAT-01..03` SQLite databases upgrade cleanly with zero data loss while keeping `AuthModuleFactory`, `CatalogModuleFactory`, and `PosModuleFactory` 100% backward compatible.
- **Atomic Stock-In Receipt Service (`IInventoryService` / `InventoryService` + `EfInventoryRepository`):**
  - `CreateStockReceiptAsync` (Admin-only, verified both in service RBAC and inside the DB transaction that `StaffAccount` exists, has `UserRole.Admin`, and `IsActive == true`): validates `SupplierName` (trimmed 2–150 chars), normalizes `Notes`, enforces non-empty items (`BookId > 0`, `Quantity > 0`, `UnitCost > 0`), rejects duplicate `BookId` rows in the same receipt, verifies all books exist and `IsActive == true`, executes atomic `ExecuteUpdateAsync` stock increments (`StockQuantity = StockQuantity + qty`) in deterministic `BookId` order inside a `Serializable` EF Core transaction, generates unique `IMP-yyyyMMdd-XXXXXX` codes, and stores immutable `BookIsbnSnapshot`/`BookTitleSnapshot` rows.
  - Shared `SqliteWriteLockRegistry` (`ConcurrentDictionary<string, SemaphoreSlim>` keyed by canonical DB path) coordinates writes across both `EfPosOrderRepository` (POS sales) and `EfInventoryRepository` (stock-in receipts), ensuring zero lost updates and zero overselling under simultaneous `Task.WhenAll` workloads.
  - `GetStockReceiptByIdAsync` & `GetStockReceiptsAsync` (Admin-only): filters by `FromUtc`, `ToUtc`, case-insensitive `SupplierKeyword` and `ReceiptCodeKeyword`, sorted newest-first (`CreatedAtUtc` desc, `Id` desc).
  - `GetLowStockBooksAsync` (`Admin` & `Cashier`): returns books with `StockQuantity <= LowStockThreshold` (active-only by default, optional `includeInactive`), computes `Deficit = Math.Max(0, LowStockThreshold - StockQuantity)`, and sorts by urgency (`StockQuantity` asc → `Title` asc case-insensitive → `BookId` asc).
- **Multithreaded Background Low-Stock Monitor (`ILowStockMonitor` / `LowStockMonitor`):**
  - Runs an asynchronous background polling loop (`Task.Run` + `PeriodicTimer` + `CancellationTokenSource`) that scans active low-stock books periodically without blocking caller or UI threads.
  - Exposes thread-safe immutable snapshots (`LatestAlerts`, `LastCheckedAtUtc`, `IsRunning`) via `Volatile.Read`/`Volatile.Write` on a private `MonitorSnapshot` record and raises `AlertsUpdated` outside locks.
  - Enforces `interval > TimeSpan.Zero` (`ArgumentOutOfRangeException`), idempotent `Start(...)` and `StopAsync()`, and guarantees clean shutdown inside `BookstoreInventoryEnvironment.DisposeAsync()` before clearing SQLite pools so no events fire after stop/dispose.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - Migrated `App.xaml.cs` to `InventoryModuleFactory.CreateForSqlite`.
  - Starts `LowStockMonitor.Start(TimeSpan.FromSeconds(30))` upon opening `MainWindow` and stops cleanly on logout/close; binds a clickable header badge **"Sắp hết hàng (N)"** updated safely from background threads via `Dispatcher.InvokeAsync`.
  - Added **Nhập kho & Cảnh báo** tab (`InventoryViewModel`): real-time low-stock alert grid with **Quét lại ngay** (`Admin` & `Cashier`), plus Admin-only **Lập Phiếu nhập kho mới** (multi-line draft, quick-pick `+ Nhập` from alert rows, live cost summary) and **Lịch sử Phiếu nhập kho** (filters + snapshot detail grid), automatically refreshing Catalog, POS, and alerts after every stock receipt.
  - `[CHÈN HÌNH 3.4: Màn hình Nhập kho & Cảnh báo Sắp hết hàng]`

### `FEAT-06`: Customer Membership, Atomic Loyalty Points Redemption/Earning & Purchase History
- **Database Schema & Legacy Upgrade (`BookstoreDbContext` + `BookstoreDatabaseInitializer` + `CustomerModuleFactory`):**
  - Extended `BookstoreDbContext` to **9 tables** (3NF) by adding `Customers` (`IX_Customers_NormalizedPhoneNumber` unique index) and `CustomerOrderRecords` (`IX_CustomerOrderRecords_CustomerId`, `IX_CustomerOrderRecords_SaleOrderId` unique index enforcing 1–1 link per invoice, `DeleteBehavior.Restrict` FKs to `Customers` and `SaleOrders`) without altering legacy `SaleOrders`.
  - Added idempotent DDL statements in `BookstoreDatabaseInitializer` so legacy `FEAT-01..05` SQLite databases upgrade automatically with zero data loss while keeping all 5 earlier module factories (`Auth`, `Catalog`, `Pos`, `Inventory`, `Ai`) 100% backward compatible.
- **Customer Lifecycle & Phone Normalization (`ICustomerService` / `CustomerService`):**
  - `CustomerService.TryNormalizePhoneNumber`: trims display phone, strips spaces, `-`, and `.`, accepts optional leading `+` with `9..15` ASCII digits, rejecting malformed/duplicate numbers across formats (e.g., `"0901 234 567"` vs `"0901-234-567"`).
  - `CreateCustomerAsync` (`Admin` & `Cashier`): validates trimmed `FullName` (`2..150`), unique normalized phone, optional email (`<= 150`, valid `@`, no whitespace); initializes `LoyaltyPoints = 0`, `TotalSpent = 0m`, `IsActive = true`.
  - `UpdateCustomerAsync` & `SetCustomerActiveAsync` (**Admin-only**): enforces phone uniqueness excluding self (`Id != request.Id`), allows reformatting own phone, and executes targeted column updates (`ExecuteUpdateAsync`) so `LoyaltyPoints` and `TotalSpent` are always preserved.
  - `GetCustomerByIdAsync`, `GetCustomerByPhoneAsync` (normalizes lookup query), and `SearchCustomersAsync` (`IncludeInactive = false` default, case-insensitive substring match across `FullName`, `PhoneNumber`, `NormalizedPhoneNumber`, `Email`, sorted by `FullName` ASC then `Id` ASC).
- **Atomic Member POS Checkout & Concurrency Safety (`CreateMemberOrderAsync` / `EfCustomerRepository`):**
  - Shares `SqliteWriteLockRegistry` with `EfPosOrderRepository` and `EfInventoryRepository` and executes inside a single EF Core `IsolationLevel.Serializable` transaction: validates active staff, active customer, sufficient points, active books/stock, computes `PercentDiscountAmount` (`AwayFromZero`) + `LoyaltyDiscountAmount` (`1 point = 1,000 VNĐ`, capped by `AfterPercentDiscount`), `TotalAmount`, `ChangeAmount`, and `PointsEarned = Floor(TotalAmount / 10,000 VNĐ)`.
  - Performs deterministic `BookId`-ordered conditional `ExecuteUpdateAsync` stock deductions (`IsActive && StockQuantity >= qty`), conditional atomic `Customers` update (`IsActive && LoyaltyPoints >= pointsToRedeem`), and inserts `SaleOrder` (`CustomerName = customer.FullName`) + `SaleOrderItems` + `CustomerOrderRecord` atomically; any error triggers complete rollback across all tables, guaranteeing zero negative points under `Task.WhenAll` concurrency.
  - Member invoices remain 100% interoperable with `IPosOrderService` (`GetOrderByIdAsync`, `GetOrderByCodeAsync`, `FormatReceiptTextAsync`).
- **Member Purchase History (`GetCustomerPurchaseHistoryAsync`):**
  - Accessible to both `Admin` and `Cashier` for counter consultation; returns the target member's orders (including `Items` snapshots) sorted newest-first (`CreatedAtUtc` desc, then `Id` desc), excluding walk-in and other members' orders.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - Migrated `App.xaml.cs` to `CustomerModuleFactory.CreateForSqliteFromEnvironment(...)`.
  - Added **Khách hàng** tab (`CustomerViewModel`): search bar (keyword + include-inactive toggle), member list `DataGrid` with points/total spent/status, member registration card (`Admin` & `Cashier`), Admin-only edit & lock/unlock controls, and bottom master-detail **Lịch sử mua hàng** grids.
  - Extended **Bán hàng POS** (`PosViewModel`): phone lookup bar (`Tìm TV` / `Khách lẻ`), live member badge, points redemption input + `Tối đa` shortcut (`1 điểm = 1.000 ₫`), real-time loyalty discount & estimated points earned (`+N điểm`), automatic `CreateMemberOrderAsync` checkout when a member is attached (falling back to `CreateOrderAsync` for walk-in customers), receipt loyalty footer, and automatic **Khách hàng** tab refresh after checkout.
  - `[CHÈN HÌNH 3.5: Màn hình Khách hàng Thành viên & Tích điểm tại POS]`

## Technical Implementation
### OOP Principles
- **Clean Layered Architecture & Dependency Inversion (`Domain` ← `Application` ← `Infrastructure` ← `Wpf`):**
  - **Abstraction / Interfaces:** `IAuthService`, `IStaffService`, `IBookstoreAuthEnvironment`, `ICategoryService`, `IBookService`, `IBookstoreCatalogEnvironment`, `IPosOrderService`, `IBookstorePosEnvironment`, `IInventoryService`, `ILowStockMonitor`, `IBookstoreInventoryEnvironment`, `IAiAssistantService`, `IAiTextGenerationClient`, `IBookstoreAiEnvironment`, `ICustomerService`, `IBookstoreCustomerEnvironment` (in `Domain`), `IStaffRepository`, `ICategoryRepository`, `IBookRepository`, `IPosOrderRepository`, `IInventoryRepository`, `IAiDataRepository`, `ICustomerRepository`, `IPasswordHasher` (in `Application`) decouple business logic from EF Core, Gemini REST, and WPF.
  - **Encapsulation:** `AuthService`, `StaffService`, `CategoryService`, `BookService`, `PosOrderService`, `PosPricingCalculator`, `InventoryService`, `LowStockMonitor`, `AiAssistantService`, `CustomerService`, `Pbkdf2PasswordHasher`, `EfStaffRepository`, `EfCategoryRepository`, `EfBookRepository`, `EfPosOrderRepository`, `EfInventoryRepository`, `EfAiDataRepository`, `EfCustomerRepository`, `SqliteWriteLockRegistry`, and the Environment classes encapsulate validation, transaction boundaries, background polling state, AI guardrails, cryptographic hashing, and DB lifecycle details behind immutable record DTOs (`CustomerDto`, `MemberSaleOrderDto`, `StockReceiptDto`, `LowStockAlertDto`, `SaleOrderDto`, `BookDto`, `CategoryDto`, `StaffDto`, `OperationResult<T>`).
  - **Inheritance & Polymorphism:** `ViewModelBase` provides shared `INotifyPropertyChanged` infrastructure inherited by `LoginViewModel`, `MainViewModel`, `CatalogViewModel`, `PosViewModel`, `PosCartItemViewModel`, `OrderHistoryViewModel`, `CustomerViewModel`, `InventoryViewModel`, and `AiInsightsViewModel`; `RelayCommand` and `AsyncRelayCommand` implement WPF `ICommand`; custom `IValueConverter` classes (`AuthUiConverters`, `CatalogUiConverters`, `PosUiConverters`, `AiUiConverters`) and `BindingProxy` (`Freezable`) bridge domain types cleanly for XAML bindings.

### EF Core
- Package: `Microsoft.EntityFrameworkCore.Sqlite` `8.0.11` (`net8.0`).
- `BookstoreDbContext` configures all **9 tables** (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`, `Customers`, `CustomerOrderRecords`) via Fluent API (`ToTable`, `HasKey`, `HasMaxLength`, `HasPrecision`, `HasConversion<int>`, unique indexes `IX_StaffAccounts_NormalizedUsername`, `IX_Categories_NormalizedName`, `IX_Books_NormalizedIsbn`, `IX_SaleOrders_OrderCode`, `IX_StockReceipts_ReceiptCode`, `IX_Customers_NormalizedPhoneNumber`, `IX_CustomerOrderRecords_SaleOrderId`, foreign-key indexes, `DeleteBehavior.Restrict` for `Category -> Book`, `StaffAccount -> SaleOrder`, `Book -> SaleOrderItem`, `StaffAccount -> StockReceipt`, `Book -> StockReceiptItem`, `Customer -> CustomerOrderRecord`, `SaleOrder -> CustomerOrderRecord`, and `DeleteBehavior.Cascade` for `SaleOrder -> SaleOrderItem` and `StockReceipt -> StockReceiptItem`).
- `EfPosOrderRepository`, `EfInventoryRepository`, and `EfCustomerRepository` wrap atomic stock updates (`ExecuteUpdateAsync` decrement/increment in deterministic `BookId` order), atomic customer loyalty points updates (`WHERE IsActive = 1 AND LoyaltyPoints >= pointsToRedeem`), and parent/child persistence inside explicit EF Core transactions (`BeginTransactionAsync(IsolationLevel.Serializable)` / `CommitAsync` / `RollbackAsync`), guaranteeing all-or-nothing atomicity.
- `BookstoreDatabaseInitializer` centralizes thread-safe `EnsureCreatedAsync` + idempotent SQLite schema upgrade DDL + idempotent Admin seed for all 6 module factories (`Auth`, `Catalog`, `Pos`, `Inventory`, `Ai`, `Customer`), preserving full backward compatibility across phases.

### Security: Salted Password Hashing
- `Pbkdf2PasswordHasher` (`src/BookstorePOS.Application/Security/Pbkdf2PasswordHasher.cs`) derives 32-byte keys via `Rfc2898DeriveBytes.Pbkdf2` (HMAC-SHA256, 100,000 iterations) with a fresh cryptographically random 16-byte salt per password (`RandomNumberGenerator.GetBytes`).
- Stored format: `PBKDF2$SHA256$100000$<base64Salt>$<base64Hash>`.
- Verification uses `CryptographicOperations.FixedTimeEquals` to prevent timing attacks and safely returns `false` on malformed inputs.

### WPF for UI
- Strict **MVVM** separation in `src/BookstorePOS.Wpf`:
  - `Views/LoginWindow.xaml` ↔ `ViewModels/LoginViewModel.cs`
  - `Views/ReceiptWindow.xaml` (receipt preview, clipboard copy, `.txt` export via `SaveFileDialog`)
  - `MainWindow.xaml` ↔ `ViewModels/MainViewModel.cs`, `ViewModels/PosViewModel.cs`, `ViewModels/OrderHistoryViewModel.cs`, `ViewModels/CustomerViewModel.cs`, `ViewModels/CatalogViewModel.cs`, `ViewModels/InventoryViewModel.cs`, and `ViewModels/AiInsightsViewModel.cs`
  - `Commands/AsyncRelayCommand.cs`, `Commands/RelayCommand.cs`
  - `Converters/AuthUiConverters.cs`, `Converters/CatalogUiConverters.cs`, `Converters/PosUiConverters.cs`, `Converters/AiUiConverters.cs`, `Converters/BindingProxy.cs`
- Role-based UI visibility: the Staff Management tab, AI Insights tab, Catalog Admin side panel, Customer edit/lock controls, Stock Receipt creation form, Stock Receipt History sub-tab, and quick-import action column bind `Visibility` to `IsAdmin`; `Cashier` retains access to POS Counter (with Member lookup/loyalty redemption & AI Assistant), Own Order History, Member registration/lookup/purchase history, Book Lookup, and Real-Time Low-Stock Alerts.
- `App.xaml` uses `ShutdownMode="OnExplicitShutdown"` to orchestrate seamless `LoginWindow` ↔ `MainWindow` transitions on login and logout, storing local runtime DB in `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` initialized via `CustomerModuleFactory.CreateForSqliteFromEnvironment(...)`.

### Multithreading Techniques
- **Asynchronous I/O (`async/await` + `CancellationToken` + `ConfigureAwait(false)`):** All EF Core database queries, transactions, schema initialization, and Auth/Staff/Catalog/POS/Inventory service calls run asynchronously so neither worker threads nor the WPF UI Dispatcher thread block on I/O.
- **Background Periodic Polling (`PeriodicTimer` + `Task.Run` + `CancellationTokenSource`):** `LowStockMonitor` (`src/BookstorePOS.Application/Services/LowStockMonitor.cs`) spawns a single dedicated background polling loop via `Task.Run` driven by `.NET 8`'s non-overlapping `PeriodicTimer`. Lifecycle transitions (`Start`, `StopAsync`, `DisposeAsync`) are synchronized via `_lifecycleLock` to ensure `Start` and `StopAsync` are idempotent, `StopAsync` awaits full loop termination before returning, and no `AlertsUpdated` event can ever be raised after stop or disposal.
- **Lock-Free Thread-Safe Snapshot Publication (`Volatile.Read` / `Volatile.Write`):** `LowStockMonitor` publishes low-stock scan results as an immutable `MonitorSnapshot(IReadOnlyList<LowStockAlertDto> Alerts, DateTime? LastCheckedAtUtc)` record stored via `Volatile.Write` and read via `Volatile.Read`, preventing torn reads and avoiding lock-reentrancy deadlocks when event subscribers inspect `LatestAlerts` or `LastCheckedAtUtc`.
- **Cross-Thread WPF UI Marshaling (`Dispatcher.InvokeAsync`):** `MainViewModel` subscribes to `LowStockMonitor.AlertsUpdated` (invoked on thread-pool worker threads) and marshals updates to `LowStockAlertCount`, `LowStockBadgeText`, and `InventoryViewModel.LowStockAlerts` (`ObservableCollection`) back onto the WPF UI thread asynchronously via `_uiDispatcher.InvokeAsync(...)`, eliminating cross-thread `InvalidOperationException` crashes and avoiding shutdown deadlocks.
- **Shared SQLite Write Serialization (`ConcurrentDictionary<string, SemaphoreSlim>`):** `SqliteWriteLockRegistry` (`src/BookstorePOS.Infrastructure/Persistence/SqliteWriteLockRegistry.cs`) coordinates per-DB-file `SemaphoreSlim(1, 1)` locks across `EfPosOrderRepository` (walk-in POS sales), `EfInventoryRepository` (stock-in receipts), and `EfCustomerRepository` (member profile updates & atomic member POS loyalty checkouts), combined with EF Core `Serializable` transactions and atomic `ExecuteUpdateAsync` stock/loyalty updates. This prevents `SQLITE_BUSY` contention, lost updates, negative stock, and negative loyalty points even under concurrent `Task.WhenAll` workloads.
- **Thread-Safe Initialization & UI Command Throttling:** All environment classes guard `InitializeAsync` with `SemaphoreSlim(1, 1)`, and `AsyncRelayCommand` prevents duplicate UI submissions via `IsBusy`.

## Challenges and Solutions
- **Challenge 1 — SQLite file handle locking on Windows during test cleanup:** SQLite connection pooling can hold temporary `.db` files open after `DbContext` disposal.
  - **Solution:** Implemented `SqliteConnection.ClearPool(connection)` scoped to the environment's connection string inside `BookstoreAuthEnvironment`, `BookstoreCatalogEnvironment`, and `BookstorePosEnvironment` `DisposeAsync()`.
- **Challenge 2 — WPF `PasswordBox` data binding limitation:** WPF intentionally does not expose `PasswordBox.Password` as a bindable `DependencyProperty` for security reasons.
  - **Solution:** Synchronized `PasswordChanged` events cleanly to ViewModel properties (`LoginViewModel.Password`, `MainViewModel.NewPassword`) and raised `NewStaffFormCleared` event from `MainViewModel` to clear `PasswordBox` after successful staff creation.
- **Challenge 3 — EF Core `HasDefaultValue(5)` overwriting explicit `LowStockThreshold = 0` on insert:** Configuring a non-zero DB default on a non-nullable `int` property caused EF Core to omit `0` (CLR default) during `INSERT` and substitute `5`.
  - **Solution:** Configured `LowStockThreshold` with `.ValueGeneratedNever()` in `BookstoreDbContext` while retaining the CLR default `= 5` on `Book` and `CreateBookRequest`, ensuring explicit `0` persists accurately.
- **Challenge 4 — Upgrading legacy `FEAT-01`/`FEAT-02` local SQLite databases & Unicode case-insensitive search:** `EnsureCreatedAsync()` skips new tables when earlier tables already exist, and SQLite `LIKE` is ASCII-only case-insensitive.
  - **Solution:** Added idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE INDEX IF NOT EXISTS` statements for all 5 tables in `BookstoreDatabaseInitializer` (verified by dedicated legacy-DB upgrade unit tests) and performed Unicode `StringComparison.OrdinalIgnoreCase` keyword filtering and sorting in service layers.
- **Challenge 5 — Preventing overselling & SQLite `SQLITE_BUSY` under concurrent POS checkouts (`Task.WhenAll`):** Multiple concurrent cashiers buying the last copy of a book can race on read-then-write stock checks or trigger SQLite write-lock contention.
  - **Solution:** Extracted a shared `SqliteWriteLockRegistry` (`ConcurrentDictionary<string, SemaphoreSlim>`) used by both `EfPosOrderRepository` and `EfInventoryRepository`, paired with EF Core `Serializable` transactions and atomic SQL stock updates (`ExecuteUpdateAsync`), verified by Acceptance concurrency tests and mixed POS + Stock-In unit concurrency tests.
- **Challenge 6 — Background low-stock polling lifecycle & WPF UI thread safety:** Background polling timers can leak tasks on logout/shutdown, emit stale events after `StopAsync()`, or throw cross-thread exceptions when mutating WPF `ObservableCollection`.
  - **Solution:** Built `LowStockMonitor` with `PeriodicTimer` + `CancellationTokenSource` where `StopAsync()`/`DisposeAsync()` awaits loop exit before returning and checks `token.IsCancellationRequested` before publishing snapshots via `Volatile.Write`; `MainViewModel` marshals all `AlertsUpdated` UI mutations through `_uiDispatcher.InvokeAsync(...)` and unsubscribes/stops the monitor cleanly on logout and window close.
- **Challenge 7 — Preventing negative loyalty points & preserving exact decimal `TotalSpent` under concurrent member checkouts (`FEAT-06`):** SQLite stores `decimal` values as `TEXT` (making SQL-side `TotalSpent + @delta` arithmetic imprecise), while concurrent redemptions of the same point balance can race into negative points.
  - **Solution:** `EfCustomerRepository.CreateMemberOrderAtomicAsync` acquires the shared `SqliteWriteLockRegistry` lock and runs a single `IsolationLevel.Serializable` transaction combining conditional SQL `ExecuteUpdateAsync` (`WHERE Id = @id AND IsActive = 1 AND LoyaltyPoints >= @redeem` with integer delta `pointsEarned - pointsToRedeem`) and exact C# `decimal` `TotalSpent` calculation, verified under `Task.WhenAll` concurrency across both single and distinct environment instances.

## Git Commit History
Recorded directly from `git log` on repository `BookstorePOS` (all feature PRs merged into protected `main` after passing GitHub Actions CI):

| PR / Phase | Branch | Merge / Head Commit | Date | Key Commits & Milestones (from `git log`) |
|---|---|---|---|---|
| **Phase 0** | `main` | `475db55` | 2026-12-17 | `475db55` — Scaffold `.NET 8` solution (`BookstorePOS.sln`), docs, `.github/workflows/ci.yml`, role prompts, and `T-000` stub |
| **PR #1 (`FEAT-00`)** | `feat/FEAT-00-smoke-test` | `de0506a` | 2026-12-17 | `7b01709` (`T-000` Dev) — `SystemHealthChecker` smoke test (`5/5` unit tests) & initial CI verification |
| **PR #2 (`FEAT-01`)** | `feat/FEAT-01-auth-staff` | `f547bba` | 2026-12-17 | `20a0d6c` (Master spec/contracts) → `0b52a43` (`T-001` QA acceptance tests) → `69fabc3` → `9740799` (`T-002` Dev: Auth, PBKDF2-SHA256, Staff, EF Core SQLite, WPF MVVM; `75/75` pass) |
| **PR #3 (`FEAT-02`)** | `feat/FEAT-02-books-categories` | `4a3bb74` | 2026-12-18 | `8772e26` (Master) → `b31ee7e` (`T-003` QA) → `5446cd9` → `2963ec0` (`T-004` Dev: Categories & Books 1–N, quick search, WPF Catalog tab; `144/144` pass) |
| **PR #4 (`FEAT-03`)** | `feat/FEAT-03-pos-sales` | `bfc043a` | 2026-12-18 | `a1dece5` (Master) → `f230b95` (`T-005` QA) → `730f237` → `9b61b96` (`T-006` Dev: POS atomic stock-deduction transactions, order history RBAC, `ReceiptWindow`; `196/196` pass) |
| **PR #5 (`FEAT-04`)** | `feat/FEAT-04-inventory-alerts` | `641fe07` | 2026-12-18 | `16dcd41` (Master) → `9b6c3dd` (`T-007` QA) → `6453ee5` → `041baff` (`T-008` Dev: Stock-in transactions, `SqliteWriteLockRegistry`, multithreaded `LowStockMonitor`; `244/244` pass) |
| **PR #6 (`FEAT-05`/`07`)** | `feat/FEAT-05-ai-assistant` | `38ccf58` | 2026-12-18 | `5ec37d9` (Master) → `5ffea6d` (`T-009` QA) → `3616d9e` → `aa53aa7` (`T-010` Dev: `GeminiRestAiClient`, Anti-Hallucination Guardrail, 4-signal Local Fallback, AI Insights tab; `320/320` pass) |
| **PR #7 (`FEAT-06`)** | `feat/FEAT-06-customers-loyalty` | `f7260dc` | 2026-12-22 | `6186e86` (Master) → `0fff213` (`T-011` QA) → `7648f6d` → `96c5f7f` (`T-012` Dev: 9-table schema, phone normalization, atomic member loyalty checkout, WPF Customer tab; `391/391` pass) |
| **In Progress (`CICD-01`)** | `feat/CICD-01-publish-artifact` | `d8fc7cf` (+ `T-013`) | 2026-12-22 | `d8fc7cf` (Master spec & `T-013`) → Dev upgrade of `.github/workflows/ci.yml` (`build-and-test` `.trx` + `publish-wpf` `BookstorePOS-win-x64`), `.gitignore`, and Living Reports |

- `[TODO: Bổ sung bảng đóng góp commit / phân công chi tiết của 5 thành viên theo MSSV khi hoàn tất bản nộp cuối]`

## Code Quality and Documentation
- **Zero-Warning Release Build:** `dotnet build BookstorePOS.sln --configuration Release --no-restore` passes with **`0 Warning(s)` and `0 Error(s)`** across all 6 projects (`Domain`, `Application`, `Infrastructure`, `Wpf`, `AcceptanceTests`, `UnitTests`).
- **Strict Clean Architecture & Dependency Inversion:** Unidirectional dependencies (`Domain` ← `Application` ← `Infrastructure` ← `Wpf`) keep business rules independent of EF Core, SQLite, Gemini HTTP transport, and WPF UI classes.
- **Nullable Safety & Async Discipline:** `<Nullable>enable</Nullable>` is enforced across every `.csproj`; all database operations, background low-stock polling, and AI HTTP calls use `async/await` with `CancellationToken` and `ConfigureAwait(false)` so the WPF UI thread never blocks.
- **Strict MVVM Separation:** Views (`LoginWindow.xaml`, `MainWindow.xaml`, `ReceiptWindow.xaml`) bind cleanly to ViewModels inheriting `ViewModelBase`, using `AsyncRelayCommand` / `RelayCommand` and value converters without leaking business logic into code-behind.
- **Maker–Checker Verification & Secret Hygiene:** QA authored all `310` acceptance tests strictly from Specs & Contracts (`T-001`, `T-003`, `T-005`, `T-007`, `T-009`, `T-011`); Dev implemented production code and `81` unit tests (`T-002`, `T-004`, `T-006`, `T-008`, `T-010`, `T-012`) without modifying any acceptance tests. `.gitignore` excludes `.env`, `*.db*`, `bin/`, `obj/`, `out/`, `publish/`, and `TestResults/`.
- **Living Documentation:** Architecture specs (`docs/specs/`), task audit trails (`docs/tasks/T-000..T-013.md`), technical context (`docs/CONTEXT.md`), and the 4 course report markdown sources (`docs/report/report1..4.md`) are updated continuously with each PR.

## Testing Activities
Verified on Release build (`dotnet restore` → `dotnet build --configuration Release --no-restore` → `dotnet test --configuration Release --no-build`):

| Test Project | Scope | Passed | Failed | Skipped | Total |
|---|---|---:|---:|---:|---:|
| `tests/BookstorePOS.AcceptanceTests` | `FEAT-01` Auth & Staff (`54`, QA `T-001`) + `FEAT-02` Books & Categories (`65`, QA `T-003`) + `FEAT-03` POS Sales (`44`, QA `T-005`) + `FEAT-04` Inventory & Low-Stock Monitor (`43`, QA `T-007`) + `FEAT-05` AI Assistant & Sales Trend (`56`, QA `T-009`) + `FEAT-06` Customers & Loyalty (`48`, QA `T-011`) End-to-End on SQLite | **310** | 0 | 0 | **310** |
| `tests/BookstorePOS.UnitTests` | `SystemHealthCheckerTests` (5) + `Pbkdf2PasswordHasherTests` (16) + `CatalogInfrastructureAndServiceTests` (4) + `PosInfrastructureAndServiceTests` (8) + `InventoryInfrastructureAndMonitorTests` (5) + `AiInfrastructureAndParserTests` (20) + `CustomerInfrastructureAndServiceTests` (23) | **81** | 0 | 0 | **81** |
| **Total Automated Tests** | **All xUnit Suites (`BookstorePOS.sln`, Release)** | **391** | **0** | **0** | **391** |

- `[TODO: Ghi nhận kết quả kiểm thử thủ công giao diện WPF LoginWindow & MainWindow (Tab POS kèm Tích điểm & AI, Lịch sử Hóa đơn, Khách hàng, Sách/Thể loại, Nhập kho & Cảnh báo, Phân tích AI, Nhân viên) kèm ảnh chụp màn hình 3.1–3.5]`

## Next Steps
- Open and merge the PR for `feat/CICD-01-publish-artifact` (`T-013`) into `main` once GitHub Actions confirms both `build-and-test` (`391/391` tests + `test-results` artifact) and `publish-wpf` (`BookstorePOS-win-x64` artifact) pass.
- Download and smoke-test the packaged `BookstorePOS-win-x64` desktop artifact on Windows to capture UI screenshots (`3.1–3.5`, `4.1`) and GitHub Actions workflow/artifact screenshots (`4.2–4.3`).
- Fill in the 5 team members' real student IDs (MSSV) and individual contribution tables, then export and format the 4 final `.docx` course reports mapped from `docs/report/report1..4.md`.
