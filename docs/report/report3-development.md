# Report 3: Core Feature Development Report (Development Phase)

## Development Progress Overview
- `T-000` (`FEAT-00`): Repository bootstrap, solution scaffolding, and GitHub Actions CI smoke test — **Done** (PR #1 merged).
- `T-001` & `T-002` (`FEAT-01`): Authentication, RBAC (`Admin`/`Cashier`), Staff Management (EF Core SQLite + Services + WPF MVVM UI) — **Done** (PR #2 merged).
- `T-003` & `T-004` (`FEAT-02`): Book & Category Management + Quick Counter Search (EF Core 1–N `Categories`–`Books`, `CategoryService`, `BookService`, `CatalogModuleFactory`, WPF Catalog MVVM tab) — **Implemented & Verified (`in_review`)**.
- `[TODO: Cập nhật tiến độ FEAT-03..04, FEAT-06..07 trong các tuần tiếp theo]`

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

`[TODO: Bổ sung FEAT-03..04, FEAT-06..07 sau khi triển khai]`

## Technical Implementation
### OOP Principles
- **Clean Layered Architecture & Dependency Inversion (`Domain` ← `Application` ← `Infrastructure` ← `Wpf`):**
  - **Abstraction / Interfaces:** `IAuthService`, `IStaffService`, `IBookstoreAuthEnvironment`, `ICategoryService`, `IBookService`, `IBookstoreCatalogEnvironment` (in `Domain`), `IStaffRepository`, `ICategoryRepository`, `IBookRepository`, `IPasswordHasher` (in `Application`) decouple business logic from EF Core and WPF.
  - **Encapsulation:** `AuthService`, `StaffService`, `CategoryService`, `BookService`, `Pbkdf2PasswordHasher`, `EfStaffRepository`, `EfCategoryRepository`, `EfBookRepository`, `BookstoreAuthEnvironment`, and `BookstoreCatalogEnvironment` encapsulate validation, cryptographic hashing, and DB lifecycle details behind immutable record DTOs (`AuthSession`, `AuthResult`, `StaffDto`, `CategoryDto`, `BookDto`, `BookSearchFilter`, `OperationResult<T>`).
  - **Inheritance & Polymorphism:** `ViewModelBase` provides shared `INotifyPropertyChanged` infrastructure inherited by `LoginViewModel`, `MainViewModel`, and `CatalogViewModel`; `RelayCommand` and `AsyncRelayCommand` implement WPF `ICommand`; custom `IValueConverter` classes and `BindingProxy` (`Freezable`) bridge domain types and DataGrid column visibility cleanly for XAML bindings.

### EF Core
- Package: `Microsoft.EntityFrameworkCore.Sqlite` `8.0.11` (`net8.0`).
- `BookstoreDbContext` configures `StaffAccounts`, `Categories`, and `Books` via Fluent API (`ToTable`, `HasKey`, `HasMaxLength`, `HasPrecision(18, 2)`, `HasConversion<int>`, unique indexes `IX_StaffAccounts_NormalizedUsername`, `IX_Categories_NormalizedName`, `IX_Books_NormalizedIsbn`, index `IX_Books_CategoryId`, and 1–N relationship `HasOne(b => b.Category).WithMany(c => c.Books).HasForeignKey(b => b.CategoryId).OnDelete(DeleteBehavior.Restrict)`).
- `EfBookRepository` eagerly loads parent category metadata via `.Include(b => b.Category).AsNoTracking()` on read queries and uses `EntityState.Modified` with detached navigation (`book.Category = null`) on writes to prevent unintended updates to `Categories`.
- `BookstoreDatabaseInitializer` centralizes thread-safe `EnsureCreatedAsync` + idempotent SQLite schema upgrade DDL + idempotent Admin seed for both `AuthModuleFactory` and `CatalogModuleFactory`, keeping full backward compatibility across phases.

### Security: Salted Password Hashing
- `Pbkdf2PasswordHasher` (`src/BookstorePOS.Application/Security/Pbkdf2PasswordHasher.cs`) derives 32-byte keys via `Rfc2898DeriveBytes.Pbkdf2` (HMAC-SHA256, 100,000 iterations) with a fresh cryptographically random 16-byte salt per password (`RandomNumberGenerator.GetBytes`).
- Stored format: `PBKDF2$SHA256$100000$<base64Salt>$<base64Hash>`.
- Verification uses `CryptographicOperations.FixedTimeEquals` to prevent timing attacks and safely returns `false` on malformed inputs.

### WPF for UI
- Strict **MVVM** separation in `src/BookstorePOS.Wpf`:
  - `Views/LoginWindow.xaml` ↔ `ViewModels/LoginViewModel.cs`
  - `MainWindow.xaml` ↔ `ViewModels/MainViewModel.cs` & `ViewModels/CatalogViewModel.cs`
  - `Commands/AsyncRelayCommand.cs`, `Commands/RelayCommand.cs`
  - `Converters/AuthUiConverters.cs`, `Converters/CatalogUiConverters.cs`, `Converters/BindingProxy.cs`
- Role-based UI visibility: the Staff Management tab, Catalog Admin side panel, and Books `DataGrid` action column bind `Visibility` to `IsAdmin` (evaluated via `IAuthService.HasPermission(session, UserRole.Admin)`, using `BindingProxy` for non-visual-tree `DataGridTemplateColumn`), restricting `Cashier` sessions to read-only counter lookup.
- `App.xaml` uses `ShutdownMode="OnExplicitShutdown"` to orchestrate seamless `LoginWindow` ↔ `MainWindow` transitions on login and logout, storing local runtime DB in `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` initialized via `CatalogModuleFactory`.

### Multithreading Techniques
- All EF Core database queries, schema initialization, and authentication/staff/catalog service calls are asynchronous (`async/await` with `CancellationToken` propagation and `ConfigureAwait(false)` in non-UI layers).
- `AsyncRelayCommand` invokes `LoginAsync`, `LoadStaffAsync`, `CreateStaffAsync`, `ToggleStaffActiveAsync`, `SearchBooksAsync`, `SaveBookAsync`, `ToggleBookActiveAsync`, and `SaveCategoryAsync` asynchronously on WPF UI events without blocking the Dispatcher thread, disabling duplicate submissions via `IsBusy` while work is in progress.
- `BookstoreAuthEnvironment` and `BookstoreCatalogEnvironment` guard `InitializeAsync` with `SemaphoreSlim` to guarantee thread-safe idempotent initialization.

## Challenges and Solutions
- **Challenge 1 — SQLite file handle locking on Windows during test cleanup:** SQLite connection pooling can hold temporary `.db` files open after `DbContext` disposal.
  - **Solution:** Implemented `SqliteConnection.ClearPool(connection)` scoped to the environment's connection string inside `BookstoreAuthEnvironment.DisposeAsync()` and `BookstoreCatalogEnvironment.DisposeAsync()`, allowing clean teardown without affecting parallel tests.
- **Challenge 2 — WPF `PasswordBox` data binding limitation:** WPF intentionally does not expose `PasswordBox.Password` as a bindable `DependencyProperty` for security reasons.
  - **Solution:** Synchronized `PasswordChanged` events cleanly to ViewModel properties (`LoginViewModel.Password`, `MainViewModel.NewPassword`) and raised `NewStaffFormCleared` event from `MainViewModel` to clear `PasswordBox` after successful staff creation.
- **Challenge 3 — EF Core `HasDefaultValue(5)` overwriting explicit `LowStockThreshold = 0` on insert:** Configuring a non-zero DB default on a non-nullable `int` property caused EF Core to omit `0` (CLR default) during `INSERT` and substitute `5`.
  - **Solution:** Configured `LowStockThreshold` with `.ValueGeneratedNever()` in `BookstoreDbContext` while retaining the CLR default `= 5` on `Book` and `CreateBookRequest`, ensuring explicit `0` persists accurately.
- **Challenge 4 — Upgrading legacy `FEAT-01` local SQLite databases & Unicode case-insensitive search:** `EnsureCreatedAsync()` skips table creation when `StaffAccounts` already exists, and SQLite `LIKE` is ASCII-only case-insensitive.
  - **Solution:** Added idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE INDEX IF NOT EXISTS` statements in `BookstoreDatabaseInitializer` (verified by a dedicated legacy-DB upgrade unit test) and performed Unicode `StringComparison.OrdinalIgnoreCase` keyword filtering and sorting in `BookService` / `CategoryService`.

## Git Commit History
- Branch `feat/FEAT-01-auth-staff` (`T-001` QA Acceptance Tests → `T-002` Dev Implementation → PR #2 merged).
- Branch `feat/FEAT-02-books-categories` (`T-003` QA Acceptance Tests → `T-004` Dev Implementation).
- `[TODO: Bổ sung bằng chứng commit / PR đầy đủ của từng thành viên cuối Tuần 3]`

## Code Quality and Documentation
- Clean build in `Release` configuration (`0 Warning(s)`, `0 Error(s)` across all 6 projects including `BookstorePOS.Wpf`).
- Nullable reference types (`<Nullable>enable</Nullable>`) enabled across all projects.
- Maker–Checker separation enforced: QA authored acceptance tests strictly from Spec/Contracts (`T-001`, `T-003`), Dev implemented production code without modifying acceptance tests (`T-002`, `T-004`).

## Testing Activities
Verified on Release build (`dotnet restore` → `dotnet build --configuration Release --no-restore` → `dotnet test --configuration Release --no-build`):

| Test Project | Scope | Passed | Failed | Skipped | Total |
|---|---|---:|---:|---:|---:|
| `tests/BookstorePOS.AcceptanceTests` | `FEAT-01` Auth & Staff (`54`, QA `T-001`) + `FEAT-02` Books & Categories (`65`, QA `T-003`) End-to-End on SQLite | **119** | 0 | 0 | **119** |
| `tests/BookstorePOS.UnitTests` | `SystemHealthCheckerTests` (5) + `Pbkdf2PasswordHasherTests` (16) + `CatalogInfrastructureAndServiceTests` (4) | **25** | 0 | 0 | **25** |
| **Total Automated Tests** | **All xUnit Suites** | **144** | **0** | **0** | **144** |

- `[TODO: Ghi nhận kết quả kiểm thử thủ công giao diện WPF LoginWindow & MainWindow (Tab Nhân viên & Tab Sách/Thể loại) kèm ảnh chụp màn hình 3.1 và 3.2]`

## Next Steps
- Complete Reviewer sign-off and merge `feat/FEAT-02-books-categories` into `main`.
- Proceed to `FEAT-03` (POS Sales Checkout & Stock Deduction) and `FEAT-04` (Inventory Stock-In).
`[TODO: Cập nhật kế hoạch chuyển sang Pha Tích hợp AI & CI/CD cuối Tuần 3]`
