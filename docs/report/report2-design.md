# Report 2: System Analysis & Architectural Design Report (Design Phase)

## System Overview
- **Application Type:** Windows Desktop Point-of-Sale (POS) & Bookstore Management Application built on C# / .NET 8, WPF (MVVM), and Entity Framework Core 8 (SQLite).
- **Target Users (RBAC — implemented in `FEAT-01`, extended in `FEAT-02`):**
  - **Admin (`UserRole.Admin = 1`):** Full system access, including staff account lifecycle management (`FEAT-01`), category & book catalog CRUD with stock-preservation safeguards (`FEAT-02`), and all POS operations.
  - **Cashier (`UserRole.Cashier = 2`):** Counter operations (quick book lookup/search by ISBN/Title/Author/Category/Low-Stock in `FEAT-02`, POS sales, member lookup); restricted from administrative staff and catalog write operations.
- `[TODO: Bổ sung tổng quan luồng nghiệp vụ bán hàng POS, nhập kho và AI sau FEAT-03..05]`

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

#### Book & Category Catalog Management (`FEAT-02`)
```mermaid
flowchart LR
    Admin([Admin])
    Cashier([Cashier])

    subgraph CatalogModule["Book & Category Catalog (FEAT-02)"]
        UC6["UC-06: Create / Update Categories"]
        UC7["UC-07: View Category List"]
        UC8["UC-08: Create / Update / Toggle Active Books"]
        UC9["UC-09: Quick Search Books (ISBN / Title / Author / Category / Low-Stock)"]
        UC10["UC-10: Lookup Book by ID / ISBN"]
    end

    Admin --> UC6
    Admin --> UC7
    Admin --> UC8
    Admin --> UC9
    Admin --> UC10

    Cashier --> UC7
    Cashier --> UC9
    Cashier --> UC10
```
- `[TODO: Mở rộng Use Case Diagram cho FEAT-03..07 + CHÈN HÌNH 2.1]`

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

#### Book & Category Catalog Module (`FEAT-02`)
```mermaid
classDiagram
    class Category {
        +int Id
        +string Name
        +string NormalizedName
        +string? Description
        +bool IsActive
        +DateTime CreatedAtUtc
        +ICollection~Book~ Books
    }

    class Book {
        +int Id
        +string Isbn
        +string NormalizedIsbn
        +string Title
        +string Author
        +string? Publisher
        +int CategoryId
        +Category? Category
        +decimal UnitPrice
        +int StockQuantity
        +int LowStockThreshold
        +bool IsActive
        +DateTime CreatedAtUtc
        +DateTime UpdatedAtUtc
    }

    class ICategoryService {
        <<interface>>
        +CreateCategoryAsync(AuthSession?, CreateCategoryRequest, CancellationToken) Task~OperationResult~CategoryDto~~
        +UpdateCategoryAsync(AuthSession?, UpdateCategoryRequest, CancellationToken) Task~OperationResult~CategoryDto~~
        +GetCategoriesAsync(AuthSession?, bool, CancellationToken) Task~OperationResult~IReadOnlyList~CategoryDto~~~
    }

    class IBookService {
        <<interface>>
        +CreateBookAsync(AuthSession?, CreateBookRequest, CancellationToken) Task~OperationResult~BookDto~~
        +UpdateBookAsync(AuthSession?, UpdateBookRequest, CancellationToken) Task~OperationResult~BookDto~~
        +GetBookByIdAsync(AuthSession?, int, CancellationToken) Task~OperationResult~BookDto~~
        +GetBookByIsbnAsync(AuthSession?, string, CancellationToken) Task~OperationResult~BookDto~~
        +SearchBooksAsync(AuthSession?, BookSearchFilter?, CancellationToken) Task~OperationResult~IReadOnlyList~BookDto~~~
        +SetBookActiveAsync(AuthSession?, int, bool, CancellationToken) Task~OperationResult~
    }

    class ICategoryRepository {
        <<interface>>
        +FindByIdAsync(int, CancellationToken) Task~Category?~
        +GetAllAsync(bool, CancellationToken) Task~IReadOnlyList~Category~~
        +ExistsByNormalizedNameAsync(string, int?, CancellationToken) Task~bool~
        +AddAsync(Category, CancellationToken) Task~Category~
        +UpdateAsync(Category, CancellationToken) Task
    }

    class IBookRepository {
        <<interface>>
        +FindByIdAsync(int, CancellationToken) Task~Book?~
        +FindByNormalizedIsbnAsync(string, CancellationToken) Task~Book?~
        +ExistsByNormalizedIsbnAsync(string, int?, CancellationToken) Task~bool~
        +SearchAsync(int?, bool, bool, CancellationToken) Task~IReadOnlyList~Book~~
        +AddAsync(Book, CancellationToken) Task~Book~
        +UpdateAsync(Book, CancellationToken) Task
    }

    class CategoryService
    class BookService
    class EfCategoryRepository
    class EfBookRepository
    class BookstoreDbContext
    class CatalogModuleFactory {
        +CreateForSqlite(string)$ IBookstoreCatalogEnvironment
    }

    Category "1" --> "0..*" Book : contains
    CategoryService ..|> ICategoryService
    BookService ..|> IBookService
    EfCategoryRepository ..|> ICategoryRepository
    EfBookRepository ..|> IBookRepository
    CategoryService --> ICategoryRepository
    CategoryService --> IAuthService
    BookService --> IBookRepository
    BookService --> ICategoryRepository
    BookService --> IAuthService
    EfCategoryRepository --> BookstoreDbContext
    EfBookRepository --> BookstoreDbContext
    BookstoreDbContext --> Category
    BookstoreDbContext --> Book
    CatalogModuleFactory ..> CategoryService : composes
    CatalogModuleFactory ..> BookService : composes
```
- `[TODO: Mở rộng Class Diagram cho Order, Inventory, AI + CHÈN HÌNH 2.2]`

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

### Entity-Relationship Diagram (ERD — `FEAT-01` & `FEAT-02`)
```mermaid
erDiagram
    StaffAccounts {
        int Id PK
        string Username
        string NormalizedUsername UK
        string PasswordHash
        string FullName
        int Role
        bool IsActive
        datetime CreatedAtUtc
    }

    Categories {
        int Id PK
        string Name
        string NormalizedName UK
        string Description
        bool IsActive
        datetime CreatedAtUtc
    }

    Books {
        int Id PK
        string Isbn
        string NormalizedIsbn UK
        string Title
        string Author
        string Publisher
        int CategoryId FK
        decimal UnitPrice
        int StockQuantity
        int LowStockThreshold
        bool IsActive
        datetime CreatedAtUtc
        datetime UpdatedAtUtc
    }

    Categories ||--o{ Books : "categorizes (ON DELETE RESTRICT)"
```

### Table: `Categories` (`FEAT-02`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `Name` | `string` | `NOT NULL`, `MaxLength(100)` | Display category name (trimmed, 2–100 chars) |
| `NormalizedName` | `string` | `NOT NULL`, `MaxLength(100)`, `UNIQUE INDEX` (`IX_Categories_NormalizedName`) | Upper-invariant name enforcing case-insensitive uniqueness |
| `Description` | `string?` | `NULL` | Optional trimmed description (`null` if empty/whitespace) |
| `IsActive` | `bool` | `NOT NULL`, default `true` | Active flag; inactive categories cannot accept new books |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC creation timestamp |

### Table: `Books` (`FEAT-02`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `Isbn` | `string` | `NOT NULL`, `MaxLength(32)` | Display ISBN (trimmed, 3–32 chars, no internal whitespace) |
| `NormalizedIsbn` | `string` | `NOT NULL`, `MaxLength(32)`, `UNIQUE INDEX` (`IX_Books_NormalizedIsbn`) | Upper-invariant ISBN enforcing case-insensitive uniqueness |
| `Title` | `string` | `NOT NULL`, `MaxLength(200)` | Book title (trimmed, 1–200 chars) |
| `Author` | `string` | `NOT NULL`, `MaxLength(150)` | Book author (trimmed, 1–150 chars) |
| `Publisher` | `string?` | `NULL` | Optional publisher name (`null` if empty/whitespace) |
| `CategoryId` | `int` | `NOT NULL`, `FOREIGN KEY` → `Categories(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_Books_CategoryId`) | 1–N relationship to parent category |
| `UnitPrice` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Unit selling price (`> 0`) |
| `StockQuantity` | `int` | `NOT NULL` | Current on-hand inventory (`>= 0`; preserved on `UpdateBookAsync`) |
| `LowStockThreshold` | `int` | `NOT NULL`, `ValueGeneratedNever()` (CLR default `5`) | Low-stock alert threshold (`>= 0`; `IsLowStock = StockQuantity <= LowStockThreshold`) |
| `IsActive` | `bool` | `NOT NULL`, default `true` | Active selling status; inactive books hidden by default in search |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC creation timestamp |
| `UpdatedAtUtc` | `DateTime` | `NOT NULL` | UTC last-modified timestamp |

- **Schema Initialization & Backward Compatibility (`BookstoreDatabaseInitializer`):** Runs `EnsureCreatedAsync` followed by idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS` DDL statements so existing local WPF SQLite databases from `FEAT-01` (containing only `StaffAccounts`) automatically receive `Categories` and `Books` without data loss. Fresh databases start with `0` categories and `0` books.
- `[TODO: Bổ sung ERD và schema các bảng Orders, OrderItems, StockReceipts, Customers sau FEAT-03..06 + CHÈN HÌNH 2.4]`

## User Interface (UI) Mockups
`[TODO: Mockup màn hình Đăng nhập, Quầy POS, Quản lý Sách, Nhập kho, AI gợi ý + CHÈN HÌNH 2.5]`

## CI/CD Planning
`[TODO: Mô tả GitHub Actions workflow, Branch Protection, luồng PR]`

## Team Contributions
`[TODO: Phân công thiết kế của 5 thành viên]`
