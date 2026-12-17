# Report 2: System Analysis & Architectural Design Report (Design Phase)

## System Overview
- **Application Type:** Windows Desktop Point-of-Sale (POS) & Bookstore Management Application built on C# / .NET 8, WPF (MVVM), and Entity Framework Core 8 (SQLite).
- **Target Users (RBAC — implemented in `FEAT-01`):**
  - **Admin (`UserRole.Admin = 1`):** Full system access, including staff account lifecycle management (create accounts, view staff list, lock/unlock staff accounts with self-lock protection) and all POS operations.
  - **Cashier (`UserRole.Cashier = 2`):** Counter operations (POS sales, lookup, member lookup); restricted from administrative staff management features.
- `[TODO: Bổ sung tổng quan luồng nghiệp vụ sách, bán hàng POS, nhập kho và AI sau FEAT-02..05]`

## UML Diagrams
### Use Case Diagram
#### Authentication & Staff Management (`FEAT-01`)
```mermaid
flowchart LR
    Admin([Admin])
    Cashier([Cashier])

    subgraph AuthModule["Authentication & Staff Management (FEAT-01)"]
        UC1["UC-01: Login (Username / Password)"]
        UC2["UC-02: Logout"]
        UC3["UC-03: Create Staff Account"]
        UC4["UC-04: View Staff Account List"]
        UC5["UC-05: Lock / Unlock Staff Account"]
    end

    Admin --> UC1
    Admin --> UC2
    Admin --> UC3
    Admin --> UC4
    Admin --> UC5

    Cashier --> UC1
    Cashier --> UC2
```
- `[TODO: Mở rộng Use Case Diagram cho FEAT-02..07 + CHÈN HÌNH 2.1]`

### Class Diagram
#### Authentication & Staff Module (`FEAT-01`)
```mermaid
classDiagram
    class UserRole {
        <<enumeration>>
        Admin = 1
        Cashier = 2
    }

    class StaffAccount {
        +int Id
        +string Username
        +string NormalizedUsername
        +string PasswordHash
        +string FullName
        +UserRole Role
        +bool IsActive
        +DateTime CreatedAtUtc
    }

    class IAuthService {
        <<interface>>
        +LoginAsync(LoginRequest, CancellationToken) Task~AuthResult~
        +HasPermission(AuthSession?, UserRole) bool
    }

    class IStaffService {
        <<interface>>
        +CreateStaffAsync(AuthSession?, CreateStaffRequest, CancellationToken) Task~OperationResult~StaffDto~~
        +GetAllStaffAsync(AuthSession?, CancellationToken) Task~OperationResult~IReadOnlyList~StaffDto~~~
        +SetStaffActiveAsync(AuthSession?, int, bool, CancellationToken) Task~OperationResult~
    }

    class IStaffRepository {
        <<interface>>
        +FindByNormalizedUsernameAsync(string, CancellationToken) Task~StaffAccount?~
        +FindByIdAsync(int, CancellationToken) Task~StaffAccount?~
        +GetAllOrderedByIdAsync(CancellationToken) Task~IReadOnlyList~StaffAccount~~
        +ExistsByNormalizedUsernameAsync(string, CancellationToken) Task~bool~
        +AddAsync(StaffAccount, CancellationToken) Task~StaffAccount~
        +UpdateAsync(StaffAccount, CancellationToken) Task
    }

    class IPasswordHasher {
        <<interface>>
        +HashPassword(string) string
        +VerifyPassword(string, string) bool
    }

    class AuthService
    class StaffService
    class Pbkdf2PasswordHasher
    class EfStaffRepository
    class BookstoreDbContext
    class AuthModuleFactory {
        +CreateForSqlite(string)$ IBookstoreAuthEnvironment
    }

    StaffAccount --> UserRole
    AuthService ..|> IAuthService
    StaffService ..|> IStaffService
    Pbkdf2PasswordHasher ..|> IPasswordHasher
    EfStaffRepository ..|> IStaffRepository
    AuthService --> IStaffRepository
    AuthService --> IPasswordHasher
    StaffService --> IStaffRepository
    StaffService --> IPasswordHasher
    StaffService --> IAuthService
    EfStaffRepository --> BookstoreDbContext
    BookstoreDbContext --> StaffAccount
    AuthModuleFactory ..> AuthService : composes
    AuthModuleFactory ..> StaffService : composes
```
- `[TODO: Mở rộng Class Diagram cho Book, Category, Order, Inventory, AI + CHÈN HÌNH 2.2]`

### Sequence Diagram
`[TODO: Mermaid / sơ đồ Sequence cho luồng POS bán hàng + CHÈN HÌNH 2.3]`

## Database Design
### Table: `StaffAccounts` (`FEAT-01`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Unique surrogate identifier for each staff account |
| `Username` | `string` | `NOT NULL`, `MaxLength(50)` | Display username (trimmed on creation, 3–50 chars, no whitespace) |
| `NormalizedUsername` | `string` | `NOT NULL`, `MaxLength(50)`, `UNIQUE INDEX` (`IX_StaffAccounts_NormalizedUsername`) | Upper-invariant normalized username for case-insensitive lookup & uniqueness |
| `PasswordHash` | `string` | `NOT NULL`, `MaxLength(256)` | Salted PBKDF2-SHA256 hash (`PBKDF2$SHA256$<iterations>$<salt>$<hash>`); plaintext is never stored |
| `FullName` | `string` | `NOT NULL`, `MaxLength(100)` | Staff member's full display name |
| `Role` | `UserRole` (`int`) | `NOT NULL`, integer conversion (`Admin = 1`, `Cashier = 2`) | Role-based access control level |
| `IsActive` | `bool` | `NOT NULL`, default `true` | Active flag; `false` blocks login while preserving audit history |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC timestamp when the staff account was created |

- **Default Seed Data (Idempotent via `InitializeAsync`):** `admin` / `Admin@123` (hashed with PBKDF2-SHA256 + random 16-byte salt), `FullName = "System Administrator"`, `Role = UserRole.Admin`, `IsActive = true`.
- `[TODO: Bổ sung ERD và schema các bảng Books, Categories, Orders, OrderItems, StockReceipts, Customers sau FEAT-02..06 + CHÈN HÌNH 2.4]`

## User Interface (UI) Mockups
`[TODO: Mockup màn hình Đăng nhập, Quầy POS, Quản lý Sách, Nhập kho, AI gợi ý + CHÈN HÌNH 2.5]`

## CI/CD Planning
`[TODO: Mô tả GitHub Actions workflow, Branch Protection, luồng PR]`

## Team Contributions
`[TODO: Phân công thiết kế của 5 thành viên]`
