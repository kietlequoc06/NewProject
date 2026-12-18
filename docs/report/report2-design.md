# Report 2: System Analysis & Architectural Design Report (Design Phase)

## System Overview
- **Application Type:** Windows Desktop Point-of-Sale (POS) & Bookstore Management Application built on C# / .NET 8, WPF (MVVM), and Entity Framework Core 8 (SQLite).
- **Target Users (RBAC — implemented in `FEAT-01`, extended in `FEAT-02`, `FEAT-03` & `FEAT-04`):**
  - **Admin (`UserRole.Admin = 1`):** Full system access, including staff account lifecycle management (`FEAT-01`), category & book catalog CRUD with stock-preservation safeguards (`FEAT-02`), POS sales counter, full order history across all staff, and receipt export (`FEAT-03`), atomic stock-in receipt creation, stock receipt history querying, and real-time low-stock monitoring (`FEAT-04`).
  - **Cashier (`UserRole.Cashier = 2`):** Counter operations (quick book lookup/search in `FEAT-02`, POS sales checkout with atomic stock deduction, viewing & exporting receipts for own orders only in `FEAT-03`, and viewing real-time low-stock alerts with manual re-scan in `FEAT-04`); restricted from administrative staff, catalog write operations, stock receipt creation/history, and other staff members' order history.
- `[TODO: Bổ sung tổng quan luồng nghiệp vụ AI sau FEAT-05]`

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

#### POS Sales & Order History (`FEAT-03`)
```mermaid
flowchart LR
    Admin([Admin])
    Cashier([Cashier])

    subgraph PosModule["POS Sales & Order History (FEAT-03)"]
        UC11["UC-11: Create Sale Order (Cart, Merge Duplicates, Discount, Payment, Atomic Stock Deduction)"]
        UC12["UC-12: View & Filter All Staff Order History"]
        UC13["UC-13: View & Filter Own Order History"]
        UC14["UC-14: Format & Export Receipt (.txt)"]
    end

    Admin --> UC11
    Admin --> UC12
    Admin --> UC14

    Cashier --> UC11
    Cashier --> UC13
    Cashier --> UC14
```

#### Inventory Stock-In & Background Low-Stock Monitoring (`FEAT-04`)
```mermaid
flowchart LR
    Admin([Admin])
    Cashier([Cashier])

    subgraph InventoryModule["Inventory & Low-Stock Alerts (FEAT-04)"]
        UC15["UC-15: Create Stock Receipt (Multi-Item Atomic Stock-In Transaction)"]
        UC16["UC-16: Query & Filter Stock Receipt History"]
        UC17["UC-17: View Low-Stock Alerts & Trigger Manual Re-Scan"]
        UC18["UC-18: Automatic Background Low-Stock Polling (PeriodicTimer)"]
    end

    Admin --> UC15
    Admin --> UC16
    Admin --> UC17
    Admin --> UC18

    Cashier --> UC17
    Cashier --> UC18
```
- `[TODO: Mở rộng Use Case Diagram cho FEAT-05..07 + CHÈN HÌNH 2.1]`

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

#### POS Sales & Order History Module (`FEAT-03`)
```mermaid
classDiagram
    class PaymentMethod {
        <<enumeration>>
        Cash = 1
        BankTransfer = 2
        Card = 3
    }

    class SaleOrder {
        +int Id
        +string OrderCode
        +int StaffId
        +StaffAccount? Staff
        +string? CustomerName
        +decimal Subtotal
        +decimal DiscountPercent
        +decimal DiscountAmount
        +decimal TotalAmount
        +PaymentMethod PaymentMethod
        +decimal AmountPaid
        +decimal ChangeAmount
        +DateTime CreatedAtUtc
        +ICollection~SaleOrderItem~ Items
    }

    class SaleOrderItem {
        +int Id
        +int SaleOrderId
        +SaleOrder? SaleOrder
        +int BookId
        +Book? Book
        +string BookIsbnSnapshot
        +string BookTitleSnapshot
        +decimal UnitPriceSnapshot
        +int Quantity
        +decimal LineTotal
    }

    class IPosOrderService {
        <<interface>>
        +CreateOrderAsync(AuthSession?, CreateSaleOrderRequest, CancellationToken) Task~OperationResult~SaleOrderDto~~
        +GetOrderByIdAsync(AuthSession?, int, CancellationToken) Task~OperationResult~SaleOrderDto~~
        +GetOrderByCodeAsync(AuthSession?, string, CancellationToken) Task~OperationResult~SaleOrderDto~~
        +GetOrdersAsync(AuthSession?, OrderQueryFilter?, CancellationToken) Task~OperationResult~IReadOnlyList~SaleOrderDto~~~
        +FormatReceiptTextAsync(AuthSession?, int, CancellationToken) Task~OperationResult~string~~
    }

    class IPosOrderRepository {
        <<interface>>
        +CreateOrderAtomicAsync(CreateOrderTransactionCommand, CancellationToken) Task~OperationResult~SaleOrder~~
        +FindByIdAsync(int, CancellationToken) Task~SaleOrder?~
        +FindByOrderCodeAsync(string, CancellationToken) Task~SaleOrder?~
        +GetOrdersAsync(int?, CancellationToken) Task~IReadOnlyList~SaleOrder~~
    }

    class PosPricingCalculator {
        +CalculateLineTotal(decimal, int)$ decimal
        +CalculateDiscountAmount(decimal, decimal)$ decimal
        +CalculateTotals(decimal, decimal, decimal)$ OrderTotalsCalculation
    }

    class PosOrderService
    class EfPosOrderRepository
    class BookstoreDbContext
    class PosModuleFactory {
        +CreateForSqlite(string)$ IBookstorePosEnvironment
    }

    SaleOrder --> PaymentMethod
    SaleOrder "1" *-- "1..*" SaleOrderItem : contains snapshots
    SaleOrder "0..*" --> "1" StaffAccount : created by
    SaleOrderItem "0..*" --> "1" Book : references
    PosOrderService ..|> IPosOrderService
    EfPosOrderRepository ..|> IPosOrderRepository
    PosOrderService --> IPosOrderRepository
    PosOrderService --> IAuthService
    EfPosOrderRepository --> BookstoreDbContext
    EfPosOrderRepository ..> PosPricingCalculator : uses
    BookstoreDbContext --> SaleOrder
    BookstoreDbContext --> SaleOrderItem
    PosModuleFactory ..> PosOrderService : composes
```

#### Inventory Stock-In & Low-Stock Monitor Module (`FEAT-04`)
```mermaid
classDiagram
    class StockReceipt {
        +int Id
        +string ReceiptCode
        +int StaffId
        +StaffAccount? Staff
        +string SupplierName
        +string? Notes
        +decimal TotalCost
        +DateTime CreatedAtUtc
        +ICollection~StockReceiptItem~ Items
    }

    class StockReceiptItem {
        +int Id
        +int StockReceiptId
        +StockReceipt? StockReceipt
        +int BookId
        +Book? Book
        +string BookIsbnSnapshot
        +string BookTitleSnapshot
        +int Quantity
        +decimal UnitCost
        +decimal LineTotal
    }

    class IInventoryService {
        <<interface>>
        +CreateStockReceiptAsync(AuthSession?, CreateStockReceiptRequest, CancellationToken) Task~OperationResult~StockReceiptDto~~
        +GetStockReceiptByIdAsync(AuthSession?, int, CancellationToken) Task~OperationResult~StockReceiptDto~~
        +GetStockReceiptsAsync(AuthSession?, StockReceiptQueryFilter?, CancellationToken) Task~OperationResult~IReadOnlyList~StockReceiptDto~~~
        +GetLowStockBooksAsync(AuthSession?, bool, CancellationToken) Task~OperationResult~IReadOnlyList~LowStockAlertDto~~~
    }

    class ILowStockMonitor {
        <<interface>>
        +IReadOnlyList~LowStockAlertDto~ LatestAlerts
        +DateTime? LastCheckedAtUtc
        +bool IsRunning
        +AlertsUpdated EventHandler~IReadOnlyList~LowStockAlertDto~~
        +RefreshNowAsync(CancellationToken) Task~IReadOnlyList~LowStockAlertDto~~
        +Start(TimeSpan) void
        +StopAsync(CancellationToken) Task
    }

    class IInventoryRepository {
        <<interface>>
        +CreateStockReceiptAtomicAsync(CreateStockReceiptTransactionCommand, CancellationToken) Task~OperationResult~StockReceipt~~
        +FindByIdAsync(int, CancellationToken) Task~StockReceipt?~
        +GetStockReceiptsAsync(CancellationToken) Task~IReadOnlyList~StockReceipt~~
        +GetLowStockBooksAsync(bool, CancellationToken) Task~IReadOnlyList~Book~~
    }

    class SqliteWriteLockRegistry {
        +GetLock(string)$ SemaphoreSlim
    }

    class InventoryService
    class LowStockMonitor
    class EfInventoryRepository
    class BookstoreDbContext
    class InventoryModuleFactory {
        +CreateForSqlite(string)$ IBookstoreInventoryEnvironment
    }

    StockReceipt "1" *-- "1..*" StockReceiptItem : contains snapshots
    StockReceipt "0..*" --> "1" StaffAccount : created by
    StockReceiptItem "0..*" --> "1" Book : references
    InventoryService ..|> IInventoryService
    LowStockMonitor ..|> ILowStockMonitor
    EfInventoryRepository ..|> IInventoryRepository
    InventoryService --> IInventoryRepository
    InventoryService --> IAuthService
    LowStockMonitor --> IInventoryRepository
    EfInventoryRepository --> BookstoreDbContext
    EfInventoryRepository ..> SqliteWriteLockRegistry : shares write lock
    BookstoreDbContext --> StockReceipt
    BookstoreDbContext --> StockReceiptItem
    InventoryModuleFactory ..> InventoryService : composes
    InventoryModuleFactory ..> LowStockMonitor : composes
```
- `[TODO: Mở rộng Class Diagram cho AI sau FEAT-05 + CHÈN HÌNH 2.2]`

### Sequence Diagram
#### POS Sales Checkout & Atomic Stock Deduction Transaction (`FEAT-03`)
```mermaid
sequenceDiagram
    actor Staff as Staff (Admin / Cashier)
    participant UI as PosViewModel (WPF)
    participant Svc as PosOrderService
    participant Repo as EfPosOrderRepository
    participant Lock as Per-DB SemaphoreSlim
    participant DB as SQLite (BookstoreDbContext)

    Staff->>UI: Add books, enter discount/payment, click Checkout
    UI->>Svc: CreateOrderAsync(actor, CreateSaleOrderRequest)
    Svc->>Svc: Check AuthSession, validate Discount [0..100], PaymentMethod, Items
    Svc->>Svc: Merge duplicate BookId quantities & normalize CustomerName
    Svc->>Repo: CreateOrderAtomicAsync(CreateOrderTransactionCommand)
    Repo->>Lock: WaitAsync() (serialize concurrent writers on same DB)
    Repo->>DB: BeginTransactionAsync(IsolationLevel.Serializable)
    Repo->>DB: Verify StaffAccount exists & IsActive == true
    Repo->>DB: Load distinct Books (verify exists, IsActive == true, StockQuantity >= qty)
    Repo->>Repo: Compute LineTotal, Subtotal, Discount (AwayFromZero), Total, Change & verify AmountPaid >= Total
    loop Each merged item ordered by BookId
        Repo->>DB: UPDATE Books SET StockQuantity = StockQuantity - qty WHERE Id = @id AND IsActive = 1 AND StockQuantity >= @qty
        alt affectedRows != 1 (insufficient stock / inactive)
            Repo->>DB: RollbackAsync()
            Repo-->>Svc: OperationResult.Fail(...)
            Svc-->>UI: OperationResult.Fail(...)
            UI-->>Staff: Display error banner (stock untouched)
        end
    end
    Repo->>DB: Generate unique OrderCode (INV-yyyyMMdd-XXXXXX) & INSERT SaleOrder + SaleOrderItems snapshots
    Repo->>DB: CommitAsync()
    Repo->>Lock: Release()
    Repo-->>Svc: OperationResult.Ok(SaleOrder)
    Svc-->>UI: OperationResult.Ok(SaleOrderDto)
    UI->>Svc: FormatReceiptTextAsync(actor, order.Id)
    Svc-->>UI: Formatted receipt text
    UI-->>Staff: Clear cart, refresh Catalog/History, open ReceiptWindow (Save .txt)
```
- `[CHÈN HÌNH 2.3: Sequence Diagram luồng bán hàng POS & trừ tồn kho transaction]`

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

### Entity-Relationship Diagram (ERD — 7 Tables: `FEAT-01` through `FEAT-04`)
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

    SaleOrders {
        int Id PK
        string OrderCode UK
        int StaffId FK
        string CustomerName
        decimal Subtotal
        decimal DiscountPercent
        decimal DiscountAmount
        decimal TotalAmount
        int PaymentMethod
        decimal AmountPaid
        decimal ChangeAmount
        datetime CreatedAtUtc
    }

    SaleOrderItems {
        int Id PK
        int SaleOrderId FK
        int BookId FK
        string BookIsbnSnapshot
        string BookTitleSnapshot
        decimal UnitPriceSnapshot
        int Quantity
        decimal LineTotal
    }

    StockReceipts {
        int Id PK
        string ReceiptCode UK
        int StaffId FK
        string SupplierName
        string Notes
        decimal TotalCost
        datetime CreatedAtUtc
    }

    StockReceiptItems {
        int Id PK
        int StockReceiptId FK
        int BookId FK
        string BookIsbnSnapshot
        string BookTitleSnapshot
        int Quantity
        decimal UnitCost
        decimal LineTotal
    }

    Categories ||--o{ Books : "categorizes (ON DELETE RESTRICT)"
    StaffAccounts ||--o{ SaleOrders : "processes (ON DELETE RESTRICT)"
    SaleOrders ||--|{ SaleOrderItems : "contains (ON DELETE CASCADE)"
    Books ||--o{ SaleOrderItems : "referenced by (ON DELETE RESTRICT)"
    StaffAccounts ||--o{ StockReceipts : "creates (ON DELETE RESTRICT)"
    StockReceipts ||--|{ StockReceiptItems : "contains (ON DELETE CASCADE)"
    Books ||--o{ StockReceiptItems : "restocked by (ON DELETE RESTRICT)"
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

### Table: `SaleOrders` (`FEAT-03`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `OrderCode` | `string` | `NOT NULL`, `MaxLength(40)`, `UNIQUE INDEX` (`IX_SaleOrders_OrderCode`) | Unique invoice code (e.g., `INV-yyyyMMdd-XXXXXX`) |
| `StaffId` | `int` | `NOT NULL`, `FOREIGN KEY` → `StaffAccounts(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_SaleOrders_StaffId`) | Staff member who processed the sale |
| `CustomerName` | `string?` | `NULL`, `MaxLength(150)` | Optional trimmed walk-in customer name (`null` if blank) |
| `Subtotal` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Sum of all `SaleOrderItems.LineTotal` |
| `DiscountPercent` | `decimal` | `NOT NULL`, `Precision(5, 2)` | Percentage discount applied in `[0, 100]` |
| `DiscountAmount` | `decimal` | `NOT NULL`, `Precision(18, 2)` | `Math.Round(Subtotal * DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero)` |
| `TotalAmount` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Final payable amount (`Subtotal - DiscountAmount`) |
| `PaymentMethod` | `PaymentMethod` (`int`) | `NOT NULL`, integer conversion (`Cash = 1`, `BankTransfer = 2`, `Card = 3`) | Counter payment method |
| `AmountPaid` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Cash/payment tendered by customer (`>= TotalAmount`) |
| `ChangeAmount` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Change returned to customer (`AmountPaid - TotalAmount`) |
| `CreatedAtUtc` | `DateTime` | `NOT NULL`, `INDEX` (`IX_SaleOrders_CreatedAtUtc`) | UTC timestamp when order was committed |

### Table: `SaleOrderItems` (`FEAT-03`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `SaleOrderId` | `int` | `NOT NULL`, `FOREIGN KEY` → `SaleOrders(Id)` (`DeleteBehavior.Cascade`), `INDEX` (`IX_SaleOrderItems_SaleOrderId`) | Parent sale order |
| `BookId` | `int` | `NOT NULL`, `FOREIGN KEY` → `Books(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_SaleOrderItems_BookId`) | Reference to catalog book |
| `BookIsbnSnapshot` | `string` | `NOT NULL`, `MaxLength(32)` | Immutable snapshot of book ISBN at sale time |
| `BookTitleSnapshot` | `string` | `NOT NULL`, `MaxLength(200)` | Immutable snapshot of book title at sale time |
| `UnitPriceSnapshot` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Immutable snapshot of unit price at sale time |
| `Quantity` | `int` | `NOT NULL` | Merged quantity purchased (`> 0`) |
| `LineTotal` | `decimal` | `NOT NULL`, `Precision(18, 2)` | `UnitPriceSnapshot * Quantity` |

### Table: `StockReceipts` (`FEAT-04`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `ReceiptCode` | `string` | `NOT NULL`, `MaxLength(40)`, `UNIQUE INDEX` (`IX_StockReceipts_ReceiptCode`) | Unique stock receipt code (`IMP-yyyyMMdd-XXXXXX`) |
| `StaffId` | `int` | `NOT NULL`, `FOREIGN KEY` → `StaffAccounts(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_StockReceipts_StaffId`) | Admin who created the stock receipt |
| `SupplierName` | `string` | `NOT NULL`, `MaxLength(150)` | Trimmed supplier name (2–150 chars) |
| `Notes` | `string?` | `NULL` | Optional trimmed notes (`null` if blank) |
| `TotalCost` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Total procurement cost (`Sum(Quantity * UnitCost)`) |
| `CreatedAtUtc` | `DateTime` | `NOT NULL`, `INDEX` (`IX_StockReceipts_CreatedAtUtc`) | UTC timestamp when stock receipt was committed |

### Table: `StockReceiptItems` (`FEAT-04`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `StockReceiptId` | `int` | `NOT NULL`, `FOREIGN KEY` → `StockReceipts(Id)` (`DeleteBehavior.Cascade`), `INDEX` (`IX_StockReceiptItems_StockReceiptId`) | Parent stock receipt |
| `BookId` | `int` | `NOT NULL`, `FOREIGN KEY` → `Books(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_StockReceiptItems_BookId`) | Reference to catalog book |
| `BookIsbnSnapshot` | `string` | `NOT NULL`, `MaxLength(32)` | Immutable snapshot of book ISBN at stock-in time |
| `BookTitleSnapshot` | `string` | `NOT NULL`, `MaxLength(200)` | Immutable snapshot of book title at stock-in time |
| `Quantity` | `int` | `NOT NULL` | Quantity received (`> 0`) |
| `UnitCost` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Unit procurement cost (`> 0`) |
| `LineTotal` | `decimal` | `NOT NULL`, `Precision(18, 2)` | `Quantity * UnitCost` |

- **Schema Initialization & Backward Compatibility (`BookstoreDatabaseInitializer`):** Runs `EnsureCreatedAsync` followed by idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS` DDL statements across all **7 tables** (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`), so existing local WPF SQLite databases from `FEAT-01..03` automatically upgrade without data loss. Fresh databases start with `0` categories, `0` books, `0` sale orders, and `0` stock receipts.
- `[CHÈN HÌNH 2.4: Sơ đồ ERD 7 bảng BookstorePOS]`

## User Interface (UI) Mockups
`[TODO: Mockup màn hình Đăng nhập, Quầy POS, Quản lý Sách, Nhập kho, AI gợi ý + CHÈN HÌNH 2.5]`

## CI/CD Planning
`[TODO: Mô tả GitHub Actions workflow, Branch Protection, luồng PR]`

## Team Contributions
`[TODO: Phân công thiết kế của 5 thành viên]`
