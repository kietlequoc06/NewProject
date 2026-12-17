# Report 3: Core Feature Development Report (Development Phase)

## Development Progress Overview
- `T-000` (`FEAT-00`): Repository bootstrap, solution scaffolding, and GitHub Actions CI smoke test — **Done** (PR #1 merged).
- `T-001` & `T-002` (`FEAT-01`): Authentication, RBAC (`Admin`/`Cashier`), Staff Management (EF Core SQLite + Services + WPF MVVM UI) — **Implemented & Verified (`in_review`)**.
- `[TODO: Cập nhật tiến độ FEAT-02..04, FEAT-06..07 trong các tuần tiếp theo]`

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

`[TODO: Bổ sung FEAT-02..04, FEAT-06..07 sau khi triển khai]`

## Technical Implementation
### OOP Principles
- **Clean Layered Architecture & Dependency Inversion (`Domain` ← `Application` ← `Infrastructure` ← `Wpf`):**
  - **Abstraction / Interfaces:** `IAuthService`, `IStaffService`, `IBookstoreAuthEnvironment` (in `Domain`), `IStaffRepository`, `IPasswordHasher` (in `Application`) decouple business logic from EF Core and WPF.
  - **Encapsulation:** `AuthService`, `StaffService`, `Pbkdf2PasswordHasher`, `EfStaffRepository`, and `BookstoreAuthEnvironment` encapsulate validation, cryptographic hashing, and DB lifecycle details behind immutable record DTOs (`AuthSession`, `AuthResult`, `StaffDto`, `OperationResult<T>`).
  - **Inheritance & Polymorphism:** `ViewModelBase` provides shared `INotifyPropertyChanged` infrastructure inherited by `LoginViewModel` and `MainViewModel`; `RelayCommand` and `AsyncRelayCommand` implement WPF `ICommand`; custom `IValueConverter` classes transform domain types (`UserRole`, `bool`) for XAML bindings.

### EF Core
- Package: `Microsoft.EntityFrameworkCore.Sqlite` `8.0.11` (`net8.0`).
- `BookstoreDbContext` configures `StaffAccounts` via Fluent API (`ToTable`, `HasKey`, `HasMaxLength`, `HasConversion<int>`, unique index `IX_StaffAccounts_NormalizedUsername`).
- `EfStaffRepository` creates short-lived `BookstoreDbContext` instances per async operation with `AsNoTracking()` on read queries to avoid stale tracking state and concurrent DbContext access issues.
- `BookstoreAuthEnvironment` acts as the Composition Root (`AuthModuleFactory.CreateForSqlite`), manages `EnsureCreatedAsync` + idempotent default Admin seed guarded by `SemaphoreSlim`, and releases SQLite connection pool handles on `DisposeAsync`.

### Security: Salted Password Hashing
- `Pbkdf2PasswordHasher` (`src/BookstorePOS.Application/Security/Pbkdf2PasswordHasher.cs`) derives 32-byte keys via `Rfc2898DeriveBytes.Pbkdf2` (HMAC-SHA256, 100,000 iterations) with a fresh cryptographically random 16-byte salt per password (`RandomNumberGenerator.GetBytes`).
- Stored format: `PBKDF2$SHA256$100000$<base64Salt>$<base64Hash>`.
- Verification uses `CryptographicOperations.FixedTimeEquals` to prevent timing attacks and safely returns `false` on malformed inputs.

### WPF for UI
- Strict **MVVM** separation in `src/BookstorePOS.Wpf`:
  - `Views/LoginWindow.xaml` ↔ `ViewModels/LoginViewModel.cs`
  - `MainWindow.xaml` ↔ `ViewModels/MainViewModel.cs`
  - `Commands/AsyncRelayCommand.cs`, `Commands/RelayCommand.cs`
  - `Converters/AuthUiConverters.cs` (`InverseBooleanConverter`, `StringNotEmptyToVisibilityConverter`, `RoleToDisplayNameConverter`, `ActiveStatusToTextConverter`, `ActiveStatusToActionTextConverter`)
- Role-based UI visibility: the Staff Management tab binds `Visibility` to `MainViewModel.IsAdmin` (evaluated via `IAuthService.HasPermission(session, UserRole.Admin)`), hiding administrative controls completely for `Cashier` sessions.
- `App.xaml` uses `ShutdownMode="OnExplicitShutdown"` to orchestrate seamless `LoginWindow` ↔ `MainWindow` transitions on login and logout, storing local runtime DB in `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db`.

### Multithreading Techniques
- All EF Core database queries, schema initialization, and authentication/staff service calls are asynchronous (`async/await` with `CancellationToken` propagation and `ConfigureAwait(false)` in non-UI layers).
- `AsyncRelayCommand` invokes `LoginAsync`, `LoadStaffAsync`, `CreateStaffAsync`, and `ToggleStaffActiveAsync` asynchronously on WPF UI events without blocking the Dispatcher thread, disabling duplicate submissions via `IsBusy` while work is in progress.
- `BookstoreAuthEnvironment.InitializeAsync` uses `SemaphoreSlim` to guarantee thread-safe idempotent initialization.

## Challenges and Solutions
- **Challenge 1 — SQLite file handle locking on Windows during test cleanup:** SQLite connection pooling can hold temporary `.db` files open after `DbContext` disposal.
  - **Solution:** Implemented `SqliteConnection.ClearPool(connection)` scoped to the environment's connection string inside `BookstoreAuthEnvironment.DisposeAsync()`, allowing clean teardown without affecting parallel tests.
- **Challenge 2 — WPF `PasswordBox` data binding limitation:** WPF intentionally does not expose `PasswordBox.Password` as a bindable `DependencyProperty` for security reasons.
  - **Solution:** Synchronized `PasswordChanged` events cleanly to ViewModel properties (`LoginViewModel.Password`, `MainViewModel.NewPassword`) and raised `NewStaffFormCleared` event from `MainViewModel` to clear `PasswordBox` after successful staff creation.

## Git Commit History
- Branch `feat/FEAT-01-auth-staff` (`T-001` QA Acceptance Tests → `T-002` Dev Implementation).
- `[TODO: Bổ sung bằng chứng commit / PR đầy đủ của từng thành viên cuối Tuần 3]`

## Code Quality and Documentation
- Clean build in `Release` configuration (`0 Warning(s)`, `0 Error(s)` across all 6 projects including `BookstorePOS.Wpf`).
- Nullable reference types (`<Nullable>enable</Nullable>`) enabled across all projects.
- Maker–Checker separation enforced: QA authored acceptance tests strictly from Spec/Contracts (`T-001`), Dev implemented production code without modifying acceptance tests (`T-002`).

## Testing Activities
Verified on Release build (`dotnet restore` → `dotnet build --configuration Release --no-restore` → `dotnet test --configuration Release --no-build`):

| Test Project | Scope | Passed | Failed | Skipped | Total |
|---|---|---:|---:|---:|---:|
| `tests/BookstorePOS.AcceptanceTests` | `FEAT-01` End-to-End Acceptance Tests on SQLite (QA `T-001`, AC-01 → AC-06 + Factory validation) | **54** | 0 | 0 | **54** |
| `tests/BookstorePOS.UnitTests` | `SystemHealthCheckerTests` (5) + `Pbkdf2PasswordHasherTests` (16) | **21** | 0 | 0 | **21** |
| **Total Automated Tests** | **All xUnit Suites** | **75** | **0** | **0** | **75** |

- `[TODO: Ghi nhận kết quả kiểm thử thủ công giao diện WPF LoginWindow & MainWindow kèm ảnh chụp màn hình 3.1]`

## Next Steps
- Complete Reviewer sign-off and merge `feat/FEAT-01-auth-staff` into `main`.
- Proceed to `FEAT-02` (Book & Category Management) and `FEAT-03` (POS Sales Checkout).
`[TODO: Cập nhật kế hoạch chuyển sang Pha Tích hợp AI & CI/CD cuối Tuần 3]`
