# Report 2: System Analysis & Architectural Design Report (Design Phase)

## System Overview
- **Application Type:** Windows Desktop Point-of-Sale (POS) & Bookstore Management Application built on C# / .NET 8, WPF (MVVM), and Entity Framework Core 8 (SQLite).
- **Target Users (RBAC — implemented in `FEAT-01`, extended in `FEAT-02`, `FEAT-03`, `FEAT-04`, `FEAT-05` & `FEAT-06`):**
  - **Admin (`UserRole.Admin = 1`):** Full system access, including staff account lifecycle management (`FEAT-01`), category & book catalog CRUD with stock-preservation safeguards (`FEAT-02`), POS sales counter, full order history across all staff, and receipt export (`FEAT-03`), atomic stock-in receipt creation, stock receipt history querying, and real-time low-stock monitoring (`FEAT-04`), AI recommendation assistant & sales trend analysis (`FEAT-05`/`FEAT-07`), and full customer membership management (register, update profile preserving loyalty points/total spent, lock/unlock, member loyalty checkout & purchase history in `FEAT-06`).
  - **Cashier (`UserRole.Cashier = 2`):** Counter operations (quick book lookup/search in `FEAT-02`, POS sales checkout with atomic stock deduction, viewing & exporting receipts for own orders only in `FEAT-03`, viewing real-time low-stock alerts with manual re-scan in `FEAT-04`, AI counter book recommendation assistant in `FEAT-05`, and registering new members at the counter, looking up members by phone, redeeming/earning loyalty points during POS checkout, and viewing member purchase history for counter consultation in `FEAT-06`); restricted from administrative staff, catalog write operations, customer profile editing/locking, stock receipt creation/history, AI sales trend analytics, and other staff members' order history.
- **AI Counter Assistant & Analytics Flow (`FEAT-05` / `FEAT-07`):** Both `Admin` and `Cashier` can invoke `IAiAssistantService.RecommendBooksAsync` directly from the POS counter using current cart items and/or customer interest text; the service calls `GeminiRestAiClient` (when `GEMINI_API_KEY` is configured), filters outputs through an Anti-Hallucination Guardrail against real active inventory, and transparently falls back to a deterministic 4-signal local recommender when offline or timed out. `Admin` can additionally run `GetSalesTrendSummaryAsync` to inspect DB-verified revenue/top-seller KPIs paired with AI/fallback trend insights.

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

#### Customer Membership, Loyalty Points & Purchase History (`FEAT-06`)
```mermaid
flowchart LR
    Admin([Admin])
    Cashier([Cashier])

    subgraph CustomerModule["Customer Membership & Loyalty (FEAT-06)"]
        UC19["UC-19: Register New Member at Counter (Normalized Unique Phone)"]
        UC20["UC-20: Search & Lookup Member by Phone / Name / Email"]
        UC21["UC-21: Update Member Profile & Lock/Unlock Member (Preserving Points)"]
        UC22["UC-22: Member POS Checkout (Atomic Stock Deduction + Redeem/Earn Points)"]
        UC23["UC-23: View Member Purchase History"]
    end

    Admin --> UC19
    Admin --> UC20
    Admin --> UC21
    Admin --> UC22
    Admin --> UC23

    Cashier --> UC19
    Cashier --> UC20
    Cashier --> UC22
    Cashier --> UC23
```
- `[CHÈN HÌNH 2.1: Sơ đồ Use Case tổng thể hệ thống BookstorePOS]`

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

#### Customer Membership & Loyalty Module (`FEAT-06`)
```mermaid
classDiagram
    class Customer {
        +int Id
        +string FullName
        +string PhoneNumber
        +string NormalizedPhoneNumber
        +string? Email
        +int LoyaltyPoints
        +decimal TotalSpent
        +bool IsActive
        +DateTime CreatedAtUtc
        +DateTime UpdatedAtUtc
        +ICollection~CustomerOrderRecord~ OrderRecords
    }

    class CustomerOrderRecord {
        +int Id
        +int CustomerId
        +Customer? Customer
        +int SaleOrderId
        +SaleOrder? SaleOrder
        +int PointsRedeemed
        +decimal LoyaltyDiscountAmount
        +int PointsEarned
        +DateTime CreatedAtUtc
    }

    class ICustomerService {
        <<interface>>
        +CreateCustomerAsync(AuthSession?, CreateCustomerRequest, CancellationToken) Task~OperationResult~CustomerDto~~
        +UpdateCustomerAsync(AuthSession?, UpdateCustomerRequest, CancellationToken) Task~OperationResult~CustomerDto~~
        +GetCustomerByIdAsync(AuthSession?, int, CancellationToken) Task~OperationResult~CustomerDto~~
        +GetCustomerByPhoneAsync(AuthSession?, string, CancellationToken) Task~OperationResult~CustomerDto~~
        +SearchCustomersAsync(AuthSession?, CustomerSearchFilter?, CancellationToken) Task~OperationResult~IReadOnlyList~CustomerDto~~~
        +SetCustomerActiveAsync(AuthSession?, int, bool, CancellationToken) Task~OperationResult~
        +CreateMemberOrderAsync(AuthSession?, CreateMemberSaleOrderRequest, CancellationToken) Task~OperationResult~MemberSaleOrderDto~~
        +GetCustomerPurchaseHistoryAsync(AuthSession?, int, CancellationToken) Task~OperationResult~IReadOnlyList~SaleOrderDto~~~
    }

    class ICustomerRepository {
        <<interface>>
        +FindByIdAsync(int, CancellationToken) Task~Customer?~
        +FindByNormalizedPhoneAsync(string, CancellationToken) Task~Customer?~
        +ExistsByNormalizedPhoneAsync(string, int?, CancellationToken) Task~bool~
        +GetAllAsync(bool, CancellationToken) Task~IReadOnlyList~Customer~~
        +AddAsync(Customer, CancellationToken) Task~Customer~
        +UpdateProfileAsync(...) Task~Customer?~
        +SetActiveAsync(int, bool, DateTime, CancellationToken) Task~bool~
        +CreateMemberOrderAtomicAsync(CreateMemberOrderTransactionCommand, CancellationToken) Task~OperationResult~MemberOrderTransactionResult~~
        +GetPurchaseHistoryAsync(int, CancellationToken) Task~IReadOnlyList~SaleOrder~~
    }

    class CustomerService
    class EfCustomerRepository
    class BookstoreCustomerEnvironment
    class CustomerModuleFactory {
        +CreateForSqlite(string, IAiTextGenerationClient?, TimeSpan?)$ IBookstoreCustomerEnvironment
        +CreateForSqliteFromEnvironment(string)$ IBookstoreCustomerEnvironment
    }

    Customer "1" --> "0..*" CustomerOrderRecord : links orders
    SaleOrder "1" --> "0..1" CustomerOrderRecord : loyalty record
    CustomerService ..|> ICustomerService
    EfCustomerRepository ..|> ICustomerRepository
    CustomerService --> ICustomerRepository
    CustomerService --> IAuthService
    EfCustomerRepository --> BookstoreDbContext
    EfCustomerRepository ..> SqliteWriteLockRegistry : shares write lock
    EfCustomerRepository ..> PosPricingCalculator : calculates loyalty totals
    BookstoreDbContext --> Customer
    BookstoreDbContext --> CustomerOrderRecord
    CustomerModuleFactory ..> BookstoreCustomerEnvironment : creates
    BookstoreCustomerEnvironment ..> CustomerService : composes
```
- `[CHÈN HÌNH 2.2: Class Diagram kiến trúc các module BookstorePOS]`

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

### Entity-Relationship Diagram (ERD — 9 Tables: `FEAT-01` through `FEAT-06`)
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

    Customers {
        int Id PK
        string FullName
        string PhoneNumber
        string NormalizedPhoneNumber UK
        string Email
        int LoyaltyPoints
        decimal TotalSpent
        bool IsActive
        datetime CreatedAtUtc
        datetime UpdatedAtUtc
    }

    CustomerOrderRecords {
        int Id PK
        int CustomerId FK
        int SaleOrderId FK, UK
        int PointsRedeemed
        decimal LoyaltyDiscountAmount
        int PointsEarned
        datetime CreatedAtUtc
    }

    Categories ||--o{ Books : "categorizes (ON DELETE RESTRICT)"
    StaffAccounts ||--o{ SaleOrders : "processes (ON DELETE RESTRICT)"
    SaleOrders ||--|{ SaleOrderItems : "contains (ON DELETE CASCADE)"
    Books ||--o{ SaleOrderItems : "referenced by (ON DELETE RESTRICT)"
    StaffAccounts ||--o{ StockReceipts : "creates (ON DELETE RESTRICT)"
    StockReceipts ||--|{ StockReceiptItems : "contains (ON DELETE CASCADE)"
    Books ||--o{ StockReceiptItems : "restocked by (ON DELETE RESTRICT)"
    Customers ||--o{ CustomerOrderRecords : "owns history (ON DELETE RESTRICT)"
    SaleOrders ||--o| CustomerOrderRecords : "linked 1-to-1 (ON DELETE RESTRICT)"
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

### Table: `Customers` (`FEAT-06`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `FullName` | `string` | `NOT NULL`, `MaxLength(150)` | Trimmed member full name (2–150 chars) |
| `PhoneNumber` | `string` | `NOT NULL`, `MaxLength(32)` | Display phone number (trimmed, preserving spaces/`-`/`.` formatting) |
| `NormalizedPhoneNumber` | `string` | `NOT NULL`, `MaxLength(32)`, `UNIQUE INDEX` (`IX_Customers_NormalizedPhoneNumber`) | Compact normalized phone (stripped spaces/`-`/`.`, optional leading `+`, 9–15 digits) enforcing uniqueness across formats |
| `Email` | `string?` | `NULL`, `MaxLength(150)` | Optional trimmed email (no whitespace, valid `@` structure, `null` if blank) |
| `LoyaltyPoints` | `int` | `NOT NULL`, `ValueGeneratedNever()` (default `0`) | Current redeemable loyalty points balance (never negative; preserved on profile updates) |
| `TotalSpent` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Cumulative net `TotalAmount` spent across member orders (preserved on profile updates) |
| `IsActive` | `bool` | `NOT NULL`, default `true` | Active flag; `false` blocks member checkout while preserving purchase history |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC registration timestamp |
| `UpdatedAtUtc` | `DateTime` | `NOT NULL` | UTC last-updated timestamp |

### Table: `CustomerOrderRecords` (`FEAT-06`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`) as a 3NF 1–1 link table between `Customers` and `SaleOrders` without altering legacy `SaleOrders`:

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `CustomerId` | `int` | `NOT NULL`, `FOREIGN KEY` → `Customers(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_CustomerOrderRecords_CustomerId`) | Owning member customer |
| `SaleOrderId` | `int` | `NOT NULL`, `FOREIGN KEY` → `SaleOrders(Id)` (`DeleteBehavior.Restrict`), `UNIQUE INDEX` (`IX_CustomerOrderRecords_SaleOrderId`) | Linked POS sale order (max 1 member per invoice) |
| `PointsRedeemed` | `int` | `NOT NULL` | Loyalty points redeemed on this order (`>= 0`) |
| `LoyaltyDiscountAmount` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Monetary discount from points (`PointsRedeemed * 1,000 VNĐ`) |
| `PointsEarned` | `int` | `NOT NULL` | New loyalty points earned (`Floor(TotalAmount / 10,000 VNĐ)`) |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC timestamp matching the committed member sale order |

- **Schema Initialization & Backward Compatibility (`BookstoreDatabaseInitializer`):** Runs `EnsureCreatedAsync` followed by idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS` DDL statements across all **9 tables** (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`, `Customers`, `CustomerOrderRecords`), so existing local WPF SQLite databases from `FEAT-01..05` automatically upgrade without data loss. Fresh databases start with `0` categories, `0` books, `0` sale orders, `0` stock receipts, `0` customers, and `0` customer order records.
- `[CHÈN HÌNH 2.4: Sơ đồ ERD 9 bảng BookstorePOS]`

## User Interface (UI) Mockups
- **Design Rationale:** The desktop UI follows a single-window, tab-driven counter workspace (`MainWindow`) gated by a dedicated authentication dialog (`LoginWindow`) and a modal receipt preview window (`ReceiptWindow`). Role-based visibility bindings (`BooleanToVisibilityConverter` / `AuthUiConverters`) hide administrative tabs and write controls from `Cashier` accounts while keeping high-frequency counter actions (book search, cart checkout, loyalty phone lookup, AI suggestion 1-click add-to-cart) within one click.
- **Key Screens & User Flow:**
  1. **`LoginWindow` (Authentication):** Username + `PasswordBox`, asynchronous login command with inline loading/error feedback; on success opens `MainWindow` and starts background `LowStockMonitor`.
  2. **Header Bar & Background Alert Badge (`MainWindow`):** Displays logged-in staff name, username, role badge, real-time `"Sắp hết hàng (N)"` badge updated asynchronously via `Dispatcher.InvokeAsync` (click jumps directly to the Inventory tab), and Logout button.
  3. **Tab 1 — `Bán hàng POS` (Counter Checkout + Loyalty + AI Assistant):** Three-zone workflow: (a) quick book search & add-to-cart, (b) cart lines + optional member lookup by phone (`1 điểm = 1,000đ` redeem & `10,000đ = 1 điểm` earn preview) + `%` discount + payment method + change calculation + Checkout opening `ReceiptWindow` (copy / save `.txt`), and (c) **AI Counter Assistant panel** showing `Gemini AI` / `Fallback nội bộ` badge, reasoning, and 1-click `+ Thêm vào giỏ`.
  4. **Tab 2 — `Lịch sử Hóa đơn`:** Filterable invoice list (`Admin` sees all staff orders; `Cashier` sees only own orders) with receipt preview/export.
  5. **Tab 3 — `Khách hàng`:** Member search by name/phone/email, counter registration (`Admin` & `Cashier`), profile edit/lock (`Admin` only), loyalty points/total spent summary, and selected member's purchase history.
  6. **Tab 4 — `Sách & Thể loại`:** Multi-criteria catalog search (keyword, category, low-stock filter, inactive filter) with visual `IsLowStock` badge; Admin-only category & book CRUD forms.
  7. **Tab 5 — `Nhập kho & Cảnh báo`:** Real-time low-stock alert grid with manual `Quét lại ngay` trigger (`Admin` & `Cashier`) plus multi-item stock-in receipt creation & receipt history (`Admin` only).
  8. **Tab 6 — `Phân tích AI & Xu hướng` (`Admin` only):** Date-range KPI cards (Total Orders, Total Books Sold, Total Revenue), Top-Selling Books grid, and AI/Fallback trend insight box.
  9. **Tab 7 — `Nhân viên` (`Admin` only):** Staff account creation (`Admin` / `Cashier`) and account lock/unlock controls with self-lock protection.
- `[CHÈN HÌNH 2.5: Mockup / Ảnh chụp luồng giao diện chính: Đăng nhập, Quầy POS (tích điểm + AI), Sách & Thể loại, Nhập kho & Cảnh báo, Phân tích AI]`

## CI/CD Planning
- **Repository & Branching Model:**
  - Protected `main` branch kept green at all times; all feature and infrastructure work occurs on dedicated branches (`feat/FEAT-xx-<description>` or `feat/CICD-01-<description>`) and integrates exclusively via Pull Requests.
  - **Maker–Checker Delivery Tracks:**
    - `track: full` (core business logic, auth/RBAC, DB transactions, AI): `Master (Spec & Contracts)` → `QA (AcceptanceTests)` → `Dev (Implementation & Living Report)` → `GitHub Actions CI/CD` → `Reviewer` → `PO Merge`.
    - `track: fast` (bootstrap, CI/CD packaging, small config/docs updates): `Dev` → `GitHub Actions CI/CD` → `PO Merge`.
- **Branch Protection & Automated Quality Gate:**
  - Pull requests targeting `main` require the GitHub Actions status check **`build-and-test`** to pass before merging, ensuring `0 Warning(s)`, `0 Error(s)`, and `100%` passing tests (`391/391` xUnit tests across `BookstorePOS.AcceptanceTests` and `BookstorePOS.UnitTests`).
- **Two-Stage GitHub Actions Pipeline (`.github/workflows/ci.yml`, `windows-latest`, .NET 8 SDK `8.0.x`):**
  1. **Job 1 — `build-and-test`:** Triggered on `push` to `main`, `pull_request` to `main`, and manual `workflow_dispatch`. Executes `dotnet restore BookstorePOS.sln` → `dotnet build BookstorePOS.sln --configuration Release --no-restore` → `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal --logger "trx;LogFileName=test-results.trx"`, then uploads `.trx` reports as the `test-results` artifact (`if: always()`, `retention-days: 14`).
  2. **Job 2 — `publish-wpf` (`needs: build-and-test`):** Runs only after all automated tests pass. Executes `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output publish/BookstorePOS-win-x64`, bundles `.env.example` and `README-RUN.txt` into the release folder (never real secrets or local `.db` files), and uploads the distributable Windows desktop package as the `BookstorePOS-win-x64` artifact (`actions/upload-artifact@v4`, `retention-days: 14`).

```mermaid
flowchart LR
    A["Feature Branch\n(feat/FEAT-xx-* / feat/CICD-01-*)"] --> B["Open Pull Request -> main\n(or workflow_dispatch)"]
    B --> C["Job 1: build-and-test\n(windows-latest, .NET 8)\nrestore -> build Release -> test (391/391)"]
    C -- "Always" --> D["Artifact: test-results\n(*.trx)"]
    C -- "Pass (needs: build-and-test)" --> E["Job 2: publish-wpf\ndotnet publish win-x64\n+ .env.example + README-RUN.txt"]
    E --> F["Artifact: BookstorePOS-win-x64\n(retention: 14 days)"]
    C -- "Required Check Green" --> G["Reviewer Sign-off & PO Merge -> main"]
```

## Team Contributions
| No. | Student Name | Student ID | Architectural & Design Contributions |
|---|---|---|---|
| 1 | Lê Quốc Kiệt | `[TODO: MSSV]` | Clean Architecture layering (`Domain`/`Application`/`Infrastructure`/`Wpf`), Composition Root Factories, CI/CD 2-stage pipeline design (`build-and-test` → `publish-wpf`), PR & integration governance |
| 2 | Lê Thanh Nhiều | `[TODO: MSSV]` | POS Sales (`FEAT-03`) & Inventory Stock-In (`FEAT-04`) Sequence Diagram, ACID transaction & concurrency locking design (`SqliteWriteLockRegistry`), LowStockMonitor multithreading design |
| 3 | Nguyễn Văn Phước Hậu | `[TODO: MSSV]` | Database ERD & 9-table EF Core schema design (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`, `Customers`, `CustomerOrderRecords`), RBAC & PBKDF2 security design |
| 4 | Cu Tí | `[TODO: MSSV]` | WPF MVVM screen architecture & UI flow across 7 tabs (`LoginWindow`, `MainWindow`, `ReceiptWindow`), Customer Membership & Loyalty (`FEAT-06`) UX design, living report formatting |
| 5 | Cu Tèo | `[TODO: MSSV]` | AI Recommendation & Trend Analysis (`FEAT-05`) architecture (`IAiTextGenerationClient`, Anti-Hallucination Guardrail, 4-signal Local Fallback), independent Acceptance Test strategy across `FEAT-01..06` |
