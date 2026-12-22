# Bookstore Counter POS & Management System — Consolidated Living Report (Reports 1–4)

> Generated from verified Living Report files in docs/report/ on 2026-12-22.
> Source files: eport1-proposal.md, eport2-design.md, eport3-development.md, eport4-ai-cicd.md.
> Remaining placeholders for PO before final Word export: 5 Student IDs ([TODO: MSSV]) and real screenshots ([CHÈN HÌNH 2.1..4.3]).

---
# Report 1: Project Proposal Report (Initiation Phase)

## Project Title
**Bookstore Counter POS & Management System (Desktop Application)**

## Team Members and Roles
> Update the 5 `[TODO: MSSV]` cells with actual student IDs before exporting `Report 1_Project_Proposal.docx`.

| No. | Student ID | Student Name | Role |
|---|---|---|---|
| 1 | `[TODO: MSSV]` | LÃª Quá»‘c Kiá»‡t | Team Leader / System Architecture, CI/CD & Integration |
| 2 | `[TODO: MSSV]` | LÃª Thanh Nhiá»u | Developer â€” Core POS Sales & Inventory Management |
| 3 | `[TODO: MSSV]` | Nguyá»…n VÄƒn PhÆ°á»›c Háº­u | Developer â€” EF Core Database, Catalog & Auth/RBAC |
| 4 | `[TODO: MSSV]` | Cu TÃ­ | Developer â€” WPF MVVM UI, Customer Loyalty & Reporting |
| 5 | `[TODO: MSSV]` | Cu TÃ¨o | Developer â€” AI Feature Integration & Automated Testing (xUnit) |

## Objectives and Expected Outcomes
### Objectives
- Design and build a reliable Windows Desktop Point-of-Sale (POS) and store management application dedicated to in-store bookstore counter staff (`Admin` and `Cashier`).
- Eliminate manual billing errors, stock discrepancies, and slow book lookup through atomic database transactions, role-based access control (RBAC), and fast counter search by ISBN, title, or author.
- Demonstrate core software engineering competencies required by the course: clean Object-Oriented Programming (OOP) & Clean/Layered Architecture, Entity Framework Core (EF Core), WPF (MVVM), multithreading/asynchronous background processing, practical AI integration, and automated CI/CD testing & packaging.

### Expected Outcomes / Deliverables
1. **Desktop Application (`BookstorePOS.Wpf`):** A compiled, distributable Windows Desktop (`win-x64`) application with 7 functional workspaces: Login/RBAC, POS Counter Checkout (with Member Loyalty Points & AI Recommendation Panel), Order History & Receipt Export, Customer Membership Management, Book & Category Catalog, Stock-In & Background Low-Stock Alerts, AI Sales Trend Analytics, and Staff Management.
2. **Relational SQLite Database (EF Core 8):** Normalized 9-table schema (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`, `Customers`, `CustomerOrderRecords`) with transactional integrity and backward-compatible initialization.
3. **AI Counter Assistant (`FEAT-05`):** Gemini REST API integration with an Anti-Hallucination Guardrail and a deterministic 4-signal local fallback algorithm so counter staff receive accurate recommendations even when offline or without an API key.
4. **Automated Test Suite & CI/CD Pipeline:** Independent xUnit Acceptance Tests + Unit Tests executed automatically on GitHub Actions (`windows-latest`), producing downloadable test logs (`.trx`) and a packaged desktop build artifact (`BookstorePOS-win-x64`).
5. **Four Milestone Reports:** Completed Reports 1â€“4 documenting proposal, analysis/design (UML, ERD, UI flow, CI/CD plan), core development, and AI + CI/CD + testing.

## Scope and Technical Requirements
### In-Scope
- **Two Counter Roles (RBAC):**
  - `Admin` (Store Manager): Full access across staff management, book & category CRUD, POS sales, full order history, stock-in receipts, low-stock monitoring, customer lifecycle management, and AI sales trend analytics.
  - `Cashier` (Counter Staff): Fast book search, POS checkout (cash/bank transfer/card, discount, receipt export), own order history, counter customer registration & loyalty point redemption/earning, real-time low-stock alert viewing, and AI book recommendation assistant.
- **Core Modules (MoSCoW):**
  - *Must:* `FEAT-01` Auth & Staff RBAC, `FEAT-02` Books & Categories Catalog, `FEAT-03` Counter POS Sales & Atomic Stock Transaction, `FEAT-04` Stock-In Receipts & Multithreaded Low-Stock Monitor, `FEAT-05` AI Book Recommendation & Trend Summary, `CICD-01` Automated Build/Test/Publish Pipeline.
  - *Should:* `FEAT-06` Customer Membership & Loyalty Points, `FEAT-07` Revenue & Top-Selling Analytics (integrated into `FEAT-05`).

### Out-of-Scope
- Online e-commerce web storefront for remote customer self-ordering.
- Live third-party online payment gateways (VNPay, MoMo, real banking card terminals); payment methods are recorded at the counter (`Cash`, `BankTransfer`, `Card`).
- Real-time multi-branch cloud database synchronization.

### Technical Requirements & Constraints
- **Language & Runtime:** C# / .NET 8 (`net8.0` for Domain, Application, Infrastructure, and Tests; `net8.0-windows` for WPF Desktop UI).
- **Architecture:** Clean/Layered Architecture (`Domain` â† `Application` â† `Infrastructure` â† `Wpf`) with MVVM on the WPF UI layer.
- **Data Access:** Entity Framework Core 8 + SQLite (`Microsoft.EntityFrameworkCore.Sqlite` `8.0.11`) with ACID `Serializable` transactions and unique/FK constraints.
- **Security:** Salted PBKDF2-HMAC-SHA256 password hashing (`100,000` iterations, constant-time comparison); zero hardcoded secrets or API keys (`.env` / environment variables only).
- **Multithreading & Async:** `async/await` across DB and HTTP calls, `PeriodicTimer` + `CancellationToken` background low-stock polling, and `Dispatcher.InvokeAsync` UI marshalling.

## Initial Implementation Plan
| Phase | Target Date `[Cáº¦N KIá»‚M TRA]` | Milestone | Key Activities & Responsibilities |
|---|---|---|---|
| **Week 1 â€” Initiation** | `2026-12-24` | **Report 1** (Proposal) | Repository setup, `.NET 8` solution scaffolding, GitHub Actions CI smoke test (`T-000`), finalize Proposal Report 1 (All members; Lead: LÃª Quá»‘c Kiá»‡t). |
| **Week 2 â€” Analysis & Design** | `2026-12-31` | **Report 2** (Analysis & Design) | Define UML diagrams (Use Case, Class, Sequence), ERD & schema, UI flows, CI/CD plan, and feature Contracts (`FEAT-01..03`) (All members). |
| **Week 3 â€” Core Development** | `2027-01-07` | **Report 3** (Core Features) | Implement & test `FEAT-01` (Auth/Staff), `FEAT-02` (Catalog), `FEAT-03` (POS Transactions), `FEAT-04` (Inventory & Multithreading), and `FEAT-06` (Customer Loyalty) with WPF MVVM UI. |
| **Week 4 â€” Integration & Packaging** | `2027-01-14` | **Report 4** (AI + CI/CD + Testing) | Implement `FEAT-05` (Gemini AI + Anti-Hallucination + Local Fallback), upgrade CI/CD to publish `BookstorePOS-win-x64` artifact (`CICD-01`), complete full regression testing & final report export. |

## Resources and Tools
| Category | Tool / Package | Verified Version / Configuration | Purpose |
|---|---|---|---|
| **Framework & Language** | C# / .NET 8 (`net8.0` & `net8.0-windows`) | Runtime `.NET 8.0.13` (CI SDK `8.0.x`) | Core business logic, desktop WPF UI, and test execution |
| **Desktop UI** | WPF (Windows Presentation Foundation) | .NET 8 Windows Desktop (`MVVM`) | Counter POS desktop interface |
| **ORM & Database** | `Microsoft.EntityFrameworkCore.Sqlite` | `8.0.11` | Local relational persistence, atomic transactions, zero-install CI DB |
| **Automated Testing** | xUnit & `xunit.runner.visualstudio` | VSTest Adapter `3.1.4` | Independent Acceptance Tests (`BookstorePOS.AcceptanceTests`) & Unit Tests (`BookstorePOS.UnitTests`) |
| **AI Integration** | Google Gemini REST API + Local Fallback | `gemini-2.5-flash` (configurable via `GEMINI_MODEL`, `AI_TIMEOUT_SECONDS=15`) | Counter book recommendations & sales trend insights |
| **Version Control & CI/CD** | Git, GitHub, GitHub Actions | `windows-latest`, `actions/checkout@v4`, `actions/setup-dotnet@v4`, `actions/upload-artifact@v4` | Feature-branch PR workflow, protected `main`, automated build/test/publish |
| **Diagramming & Docs** | Markdown, Mermaid, Microsoft Word (`.docx`) | Living Reports in `docs/report/` | UML/ERD generation and milestone report assembly |

## Risk Assessment
| Risk | Impact | Likelihood | Mitigation Strategy |
|---|---|---|---|
| **Concurrent stock or loyalty-point overselling** when two cashiers check out simultaneously | High | Medium | Wrap checkout & stock-in inside EF Core `Serializable` transactions with a shared per-DB write lock (`SqliteWriteLockRegistry`) and conditional SQL updates (`StockQuantity >= qty`, `LoyaltyPoints >= pointsToRedeem`), verified by `Task.WhenAll` concurrency tests. |
| **AI API downtime, rate limits, missing key, or hallucinated book IDs** during live demo/counter use | High | High | Inject `IAiTextGenerationClient`, enforce an Anti-Hallucination Guardrail filtering AI outputs strictly against active in-stock DB candidates, and automatically fall back to a deterministic 4-signal local recommender on any error or timeout. |
| **Environment/DB mismatch** across 5 student laptops and GitHub Actions runners (no SQL Server LocalDB installed) | High | Medium | Standardize on EF Core 8 + SQLite with idempotent schema initialization (`BookstoreDatabaseInitializer`) and store runtime WPF DB under `%LOCALAPPDATA%\BookstorePOS\` outside Git. |
| **UI thread freezing** during DB queries, AI HTTP calls, or periodic low-stock checks | Medium | Medium | Enforce `async/await` commands (`AsyncRelayCommand`), background `PeriodicTimer` polling with `CancellationToken`, and `Dispatcher.InvokeAsync` UI marshalling. |
| **Schedule overrun** near milestone deadlines | Medium | Medium | Prioritize all 5 Must features first via MoSCoW scope control; cut Could-have items (`FEAT-08`, `FEAT-09`) early if deadlines tighten. |

## References
- Microsoft Learn â€” *.NET 8 & Windows Presentation Foundation (WPF) Documentation*: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/
- Microsoft Learn â€” *Entity Framework Core 8 & SQLite Database Provider*: https://learn.microsoft.com/en-us/ef/core/
- xUnit.net â€” *Unit & Acceptance Testing Framework for .NET*: https://xunit.net/
- GitHub Docs â€” *GitHub Actions Workflows & Artifacts*: https://docs.github.com/en/actions
- Google AI for Developers â€” *Gemini API REST Reference*: https://ai.google.dev/api
- Project GitHub Repository: https://github.com/kietlequoc06/NewProject

---

# Report 2: System Analysis & Architectural Design Report (Design Phase)

## System Overview
- **Application Type:** Windows Desktop Point-of-Sale (POS) & Bookstore Management Application built on C# / .NET 8, WPF (MVVM), and Entity Framework Core 8 (SQLite).
- **Target Users (RBAC â€” implemented in `FEAT-01`, extended in `FEAT-02`, `FEAT-03`, `FEAT-04`, `FEAT-05` & `FEAT-06`):**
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
- `[CHÃˆN HÃŒNH 2.1: SÆ¡ Ä‘á»“ Use Case tá»•ng thá»ƒ há»‡ thá»‘ng BookstorePOS]`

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
- `[CHÃˆN HÃŒNH 2.2: Class Diagram kiáº¿n trÃºc cÃ¡c module BookstorePOS]`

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
- `[CHÃˆN HÃŒNH 2.3: Sequence Diagram luá»“ng bÃ¡n hÃ ng POS & trá»« tá»“n kho transaction]`

## Database Design
### Table: `StaffAccounts` (`FEAT-01`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Unique surrogate identifier for each staff account |
| `Username` | `string` | `NOT NULL`, `MaxLength(50)` | Display username (trimmed on creation, 3â€“50 chars, no whitespace) |
| `NormalizedUsername` | `string` | `NOT NULL`, `MaxLength(50)`, `UNIQUE INDEX` (`IX_StaffAccounts_NormalizedUsername`) | Upper-invariant normalized username for case-insensitive lookup & uniqueness |
| `PasswordHash` | `string` | `NOT NULL`, `MaxLength(256)` | Salted PBKDF2-SHA256 hash (`PBKDF2$SHA256$<iterations>$<salt>$<hash>`); plaintext is never stored |
| `FullName` | `string` | `NOT NULL`, `MaxLength(100)` | Staff member's full display name |
| `Role` | `UserRole` (`int`) | `NOT NULL`, integer conversion (`Admin = 1`, `Cashier = 2`) | Role-based access control level |
| `IsActive` | `bool` | `NOT NULL`, default `true` | Active flag; `false` blocks login while preserving audit history |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC timestamp when the staff account was created |

- **Default Seed Data (Idempotent via `InitializeAsync`):** `admin` / `Admin@123` (hashed with PBKDF2-SHA256 + random 16-byte salt), `FullName = "System Administrator"`, `Role = UserRole.Admin`, `IsActive = true`.

### Entity-Relationship Diagram (ERD â€” 9 Tables: `FEAT-01` through `FEAT-06`)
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
| `Name` | `string` | `NOT NULL`, `MaxLength(100)` | Display category name (trimmed, 2â€“100 chars) |
| `NormalizedName` | `string` | `NOT NULL`, `MaxLength(100)`, `UNIQUE INDEX` (`IX_Categories_NormalizedName`) | Upper-invariant name enforcing case-insensitive uniqueness |
| `Description` | `string?` | `NULL` | Optional trimmed description (`null` if empty/whitespace) |
| `IsActive` | `bool` | `NOT NULL`, default `true` | Active flag; inactive categories cannot accept new books |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC creation timestamp |

### Table: `Books` (`FEAT-02`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `Isbn` | `string` | `NOT NULL`, `MaxLength(32)` | Display ISBN (trimmed, 3â€“32 chars, no internal whitespace) |
| `NormalizedIsbn` | `string` | `NOT NULL`, `MaxLength(32)`, `UNIQUE INDEX` (`IX_Books_NormalizedIsbn`) | Upper-invariant ISBN enforcing case-insensitive uniqueness |
| `Title` | `string` | `NOT NULL`, `MaxLength(200)` | Book title (trimmed, 1â€“200 chars) |
| `Author` | `string` | `NOT NULL`, `MaxLength(150)` | Book author (trimmed, 1â€“150 chars) |
| `Publisher` | `string?` | `NULL` | Optional publisher name (`null` if empty/whitespace) |
| `CategoryId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `Categories(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_Books_CategoryId`) | 1â€“N relationship to parent category |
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
| `StaffId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `StaffAccounts(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_SaleOrders_StaffId`) | Staff member who processed the sale |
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
| `SaleOrderId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `SaleOrders(Id)` (`DeleteBehavior.Cascade`), `INDEX` (`IX_SaleOrderItems_SaleOrderId`) | Parent sale order |
| `BookId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `Books(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_SaleOrderItems_BookId`) | Reference to catalog book |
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
| `StaffId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `StaffAccounts(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_StockReceipts_StaffId`) | Admin who created the stock receipt |
| `SupplierName` | `string` | `NOT NULL`, `MaxLength(150)` | Trimmed supplier name (2â€“150 chars) |
| `Notes` | `string?` | `NULL` | Optional trimmed notes (`null` if blank) |
| `TotalCost` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Total procurement cost (`Sum(Quantity * UnitCost)`) |
| `CreatedAtUtc` | `DateTime` | `NOT NULL`, `INDEX` (`IX_StockReceipts_CreatedAtUtc`) | UTC timestamp when stock receipt was committed |

### Table: `StockReceiptItems` (`FEAT-04`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`):

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `StockReceiptId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `StockReceipts(Id)` (`DeleteBehavior.Cascade`), `INDEX` (`IX_StockReceiptItems_StockReceiptId`) | Parent stock receipt |
| `BookId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `Books(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_StockReceiptItems_BookId`) | Reference to catalog book |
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
| `FullName` | `string` | `NOT NULL`, `MaxLength(150)` | Trimmed member full name (2â€“150 chars) |
| `PhoneNumber` | `string` | `NOT NULL`, `MaxLength(32)` | Display phone number (trimmed, preserving spaces/`-`/`.` formatting) |
| `NormalizedPhoneNumber` | `string` | `NOT NULL`, `MaxLength(32)`, `UNIQUE INDEX` (`IX_Customers_NormalizedPhoneNumber`) | Compact normalized phone (stripped spaces/`-`/`.`, optional leading `+`, 9â€“15 digits) enforcing uniqueness across formats |
| `Email` | `string?` | `NULL`, `MaxLength(150)` | Optional trimmed email (no whitespace, valid `@` structure, `null` if blank) |
| `LoyaltyPoints` | `int` | `NOT NULL`, `ValueGeneratedNever()` (default `0`) | Current redeemable loyalty points balance (never negative; preserved on profile updates) |
| `TotalSpent` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Cumulative net `TotalAmount` spent across member orders (preserved on profile updates) |
| `IsActive` | `bool` | `NOT NULL`, default `true` | Active flag; `false` blocks member checkout while preserving purchase history |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC registration timestamp |
| `UpdatedAtUtc` | `DateTime` | `NOT NULL` | UTC last-updated timestamp |

### Table: `CustomerOrderRecords` (`FEAT-06`, EF Core 8 + SQLite)
Configured in `BookstoreDbContext.OnModelCreating` (`src/BookstorePOS.Infrastructure/Persistence/BookstoreDbContext.cs`) as a 3NF 1â€“1 link table between `Customers` and `SaleOrders` without altering legacy `SaleOrders`:

| Column | CLR Type | Constraints & Configuration | Description |
|---|---|---|---|
| `Id` | `int` | `PRIMARY KEY`, Auto-increment (`ValueGeneratedOnAdd`) | Surrogate primary key |
| `CustomerId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `Customers(Id)` (`DeleteBehavior.Restrict`), `INDEX` (`IX_CustomerOrderRecords_CustomerId`) | Owning member customer |
| `SaleOrderId` | `int` | `NOT NULL`, `FOREIGN KEY` â†’ `SaleOrders(Id)` (`DeleteBehavior.Restrict`), `UNIQUE INDEX` (`IX_CustomerOrderRecords_SaleOrderId`) | Linked POS sale order (max 1 member per invoice) |
| `PointsRedeemed` | `int` | `NOT NULL` | Loyalty points redeemed on this order (`>= 0`) |
| `LoyaltyDiscountAmount` | `decimal` | `NOT NULL`, `Precision(18, 2)` | Monetary discount from points (`PointsRedeemed * 1,000 VNÄ`) |
| `PointsEarned` | `int` | `NOT NULL` | New loyalty points earned (`Floor(TotalAmount / 10,000 VNÄ)`) |
| `CreatedAtUtc` | `DateTime` | `NOT NULL` | UTC timestamp matching the committed member sale order |

- **Schema Initialization & Backward Compatibility (`BookstoreDatabaseInitializer`):** Runs `EnsureCreatedAsync` followed by idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS` DDL statements across all **9 tables** (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`, `Customers`, `CustomerOrderRecords`), so existing local WPF SQLite databases from `FEAT-01..05` automatically upgrade without data loss. Fresh databases start with `0` categories, `0` books, `0` sale orders, `0` stock receipts, `0` customers, and `0` customer order records.
- `[CHÃˆN HÃŒNH 2.4: SÆ¡ Ä‘á»“ ERD 9 báº£ng BookstorePOS]`

## User Interface (UI) Mockups
- **Design Rationale:** The desktop UI follows a single-window, tab-driven counter workspace (`MainWindow`) gated by a dedicated authentication dialog (`LoginWindow`) and a modal receipt preview window (`ReceiptWindow`). Role-based visibility bindings (`BooleanToVisibilityConverter` / `AuthUiConverters`) hide administrative tabs and write controls from `Cashier` accounts while keeping high-frequency counter actions (book search, cart checkout, loyalty phone lookup, AI suggestion 1-click add-to-cart) within one click.
- **Key Screens & User Flow:**
  1. **`LoginWindow` (Authentication):** Username + `PasswordBox`, asynchronous login command with inline loading/error feedback; on success opens `MainWindow` and starts background `LowStockMonitor`.
  2. **Header Bar & Background Alert Badge (`MainWindow`):** Displays logged-in staff name, username, role badge, real-time `"Sáº¯p háº¿t hÃ ng (N)"` badge updated asynchronously via `Dispatcher.InvokeAsync` (click jumps directly to the Inventory tab), and Logout button.
  3. **Tab 1 â€” `BÃ¡n hÃ ng POS` (Counter Checkout + Loyalty + AI Assistant):** Three-zone workflow: (a) quick book search & add-to-cart, (b) cart lines + optional member lookup by phone (`1 Ä‘iá»ƒm = 1,000Ä‘` redeem & `10,000Ä‘ = 1 Ä‘iá»ƒm` earn preview) + `%` discount + payment method + change calculation + Checkout opening `ReceiptWindow` (copy / save `.txt`), and (c) **AI Counter Assistant panel** showing `Gemini AI` / `Fallback ná»™i bá»™` badge, reasoning, and 1-click `+ ThÃªm vÃ o giá»`.
  4. **Tab 2 â€” `Lá»‹ch sá»­ HÃ³a Ä‘Æ¡n`:** Filterable invoice list (`Admin` sees all staff orders; `Cashier` sees only own orders) with receipt preview/export.
  5. **Tab 3 â€” `KhÃ¡ch hÃ ng`:** Member search by name/phone/email, counter registration (`Admin` & `Cashier`), profile edit/lock (`Admin` only), loyalty points/total spent summary, and selected member's purchase history.
  6. **Tab 4 â€” `SÃ¡ch & Thá»ƒ loáº¡i`:** Multi-criteria catalog search (keyword, category, low-stock filter, inactive filter) with visual `IsLowStock` badge; Admin-only category & book CRUD forms.
  7. **Tab 5 â€” `Nháº­p kho & Cáº£nh bÃ¡o`:** Real-time low-stock alert grid with manual `QuÃ©t láº¡i ngay` trigger (`Admin` & `Cashier`) plus multi-item stock-in receipt creation & receipt history (`Admin` only).
  8. **Tab 6 â€” `PhÃ¢n tÃ­ch AI & Xu hÆ°á»›ng` (`Admin` only):** Date-range KPI cards (Total Orders, Total Books Sold, Total Revenue), Top-Selling Books grid, and AI/Fallback trend insight box.
  9. **Tab 7 â€” `NhÃ¢n viÃªn` (`Admin` only):** Staff account creation (`Admin` / `Cashier`) and account lock/unlock controls with self-lock protection.
- `[CHÃˆN HÃŒNH 2.5: Mockup / áº¢nh chá»¥p luá»“ng giao diá»‡n chÃ­nh: ÄÄƒng nháº­p, Quáº§y POS (tÃ­ch Ä‘iá»ƒm + AI), SÃ¡ch & Thá»ƒ loáº¡i, Nháº­p kho & Cáº£nh bÃ¡o, PhÃ¢n tÃ­ch AI]`

## CI/CD Planning
- **Repository & Branching Model:**
  - Protected `main` branch kept green at all times; all feature and infrastructure work occurs on dedicated branches (`feat/FEAT-xx-<description>` or `feat/CICD-01-<description>`) and integrates exclusively via Pull Requests.
  - **Makerâ€“Checker Delivery Tracks:**
    - `track: full` (core business logic, auth/RBAC, DB transactions, AI): `Master (Spec & Contracts)` â†’ `QA (AcceptanceTests)` â†’ `Dev (Implementation & Living Report)` â†’ `GitHub Actions CI/CD` â†’ `Reviewer` â†’ `PO Merge`.
    - `track: fast` (bootstrap, CI/CD packaging, small config/docs updates): `Dev` â†’ `GitHub Actions CI/CD` â†’ `PO Merge`.
- **Branch Protection & Automated Quality Gate:**
  - Pull requests targeting `main` require the GitHub Actions status check **`build-and-test`** to pass before merging, ensuring `0 Warning(s)`, `0 Error(s)`, and `100%` passing tests (`391/391` xUnit tests across `BookstorePOS.AcceptanceTests` and `BookstorePOS.UnitTests`).
- **Two-Stage GitHub Actions Pipeline (`.github/workflows/ci.yml`, `windows-latest`, .NET 8 SDK `8.0.x`):**
  1. **Job 1 â€” `build-and-test`:** Triggered on `push` to `main`, `pull_request` to `main`, and manual `workflow_dispatch`. Executes `dotnet restore BookstorePOS.sln` â†’ `dotnet build BookstorePOS.sln --configuration Release --no-restore` â†’ `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal --logger "trx;LogFileName=test-results.trx"`, then uploads `.trx` reports as the `test-results` artifact (`if: always()`, `retention-days: 14`).
  2. **Job 2 â€” `publish-wpf` (`needs: build-and-test`):** Runs only after all automated tests pass. Executes `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output publish/BookstorePOS-win-x64`, bundles `.env.example` and `README-RUN.txt` into the release folder (never real secrets or local `.db` files), and uploads the distributable Windows desktop package as the `BookstorePOS-win-x64` artifact (`actions/upload-artifact@v4`, `retention-days: 14`).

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
| 1 | LÃª Quá»‘c Kiá»‡t | `[TODO: MSSV]` | Clean Architecture layering (`Domain`/`Application`/`Infrastructure`/`Wpf`), Composition Root Factories, CI/CD 2-stage pipeline design (`build-and-test` â†’ `publish-wpf`), PR & integration governance |
| 2 | LÃª Thanh Nhiá»u | `[TODO: MSSV]` | POS Sales (`FEAT-03`) & Inventory Stock-In (`FEAT-04`) Sequence Diagram, ACID transaction & concurrency locking design (`SqliteWriteLockRegistry`), LowStockMonitor multithreading design |
| 3 | Nguyá»…n VÄƒn PhÆ°á»›c Háº­u | `[TODO: MSSV]` | Database ERD & 9-table EF Core schema design (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`, `Customers`, `CustomerOrderRecords`), RBAC & PBKDF2 security design |
| 4 | Cu TÃ­ | `[TODO: MSSV]` | WPF MVVM screen architecture & UI flow across 7 tabs (`LoginWindow`, `MainWindow`, `ReceiptWindow`), Customer Membership & Loyalty (`FEAT-06`) UX design, living report formatting |
| 5 | Cu TÃ¨o | `[TODO: MSSV]` | AI Recommendation & Trend Analysis (`FEAT-05`) architecture (`IAiTextGenerationClient`, Anti-Hallucination Guardrail, 4-signal Local Fallback), independent Acceptance Test strategy across `FEAT-01..06` |

---

# Report 3: Core Feature Development Report (Development Phase)

## Development Progress Overview
- `T-000` (`FEAT-00`): Repository bootstrap, solution scaffolding, and GitHub Actions CI smoke test â€” **Done** (PR #1 merged).
- `T-001` & `T-002` (`FEAT-01`): Authentication, RBAC (`Admin`/`Cashier`), Staff Management (EF Core SQLite + Services + WPF MVVM UI) â€” **Done** (PR #2 merged).
- `T-003` & `T-004` (`FEAT-02`): Book & Category Management + Quick Counter Search (EF Core 1â€“N `Categories`â€“`Books`, `CategoryService`, `BookService`, `CatalogModuleFactory`, WPF Catalog MVVM tab) â€” **Done** (PR #3 merged).
- `T-005` & `T-006` (`FEAT-03`): POS Counter Sales, Atomic EF Core Stock Deduction Transaction, Order History RBAC & Receipt Export (`SaleOrders`/`SaleOrderItems`, `PosOrderService`, `EfPosOrderRepository`, `PosModuleFactory`, WPF POS & Order History MVVM tabs + `ReceiptWindow`) â€” **Done** (PR #4 merged).
- `T-007` & `T-008` (`FEAT-04`): Inventory Stock-In Transactions & Multithreaded Low-Stock Alert Monitoring (`StockReceipts`/`StockReceiptItems`, `InventoryService`, `EfInventoryRepository`, `LowStockMonitor`, `SqliteWriteLockRegistry`, `InventoryModuleFactory`, WPF header alert badge + Inventory & Alerts MVVM tab) â€” **Done** (PR #5 merged).
- `T-009` & `T-010` (`FEAT-05` & `FEAT-07`): AI Counter Book Recommendation Assistant & Smart Sales Trend Analysis (`AiAssistantService`, `AiResponseParser`, `EfAiDataRepository`, `EnvFileLoader`, `GeminiRestAiClient`, `AiModuleFactory`, Anti-Hallucination Guardrail, Hybrid Local Fallback, WPF POS AI panel + Admin AI Insights tab) â€” **Done** (PR #6 merged).
- `T-011` & `T-012` (`FEAT-06`): Customer Membership, Atomic Loyalty Points Redemption/Earning & Counter Purchase History (EF Core 9-table schema `Customers` + `CustomerOrderRecords`, `CustomerService`, `EfCustomerRepository`, `CustomerModuleFactory`, WPF **KhÃ¡ch hÃ ng** MVVM tab & POS loyalty checkout) â€” **Done** (PR #7 merged).
- `T-013` (`CICD-01`): GitHub Actions CI/CD upgrade with `.trx` test artifact (`test-results`) and automated `win-x64` WPF desktop packaging (`publish-wpf` â†’ `BookstorePOS-win-x64`), local `dotnet publish` verification, and Living Report completion â€” **Implemented & Verified (`in_review`)**.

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
- **Staff Account Management (`IStaffService` â€” Admin-only):**
  - `CreateStaffAsync`: Enforces Admin role, validates username (3â€“50 chars after trim, no internal whitespace), password (â‰¥ 6 chars), non-empty full name, valid `UserRole`, and case-insensitive uniqueness; persists to SQLite.
  - `GetAllStaffAsync`: Enforces Admin role and returns all staff ordered by `Id` ascending.
  - `SetStaffActiveAsync`: Enforces Admin role, prevents Admin self-deactivation (`actor.StaffId == staffId && !isActive`), rejects non-existent IDs, and toggles account active status.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - `LoginWindow`: Async login form with clear error banner and busy-state indicator.
  - `MainWindow`: Displays active staff full name, username, role badge, Logout button (returns cleanly to `LoginWindow`), POS Overview tab, and an Admin-only Staff Management tab (create staff + DataGrid with Lock/Unlock toggle).
  - `[CHÃˆN HÃŒNH 3.1: MÃ n hÃ¬nh ÄÄƒng nháº­p & Quáº£n lÃ½ NhÃ¢n viÃªn]`

### `FEAT-02`: Book & Category Management + Quick Counter Search
- **Database Schema & Backward-Compatible Initialization (`BookstoreDatabaseInitializer` + `IBookstoreCatalogEnvironment.InitializeAsync`):**
  - Extends `BookstoreDbContext` with `Categories` (`IX_Categories_NormalizedName` unique index) and `Books` (`IX_Books_NormalizedIsbn` unique index, `IX_Books_CategoryId` index, FK `Books.CategoryId -> Categories.Id` with `DeleteBehavior.Restrict`).
  - Idempotent DDL fallback (`CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS`) safely upgrades legacy `FEAT-01` local SQLite databases without losing existing `StaffAccounts` data, while fresh databases initialize with `0` categories and `0` books.
- **Category Management (`ICategoryService` / `CategoryService`):**
  - `CreateCategoryAsync` & `UpdateCategoryAsync` (Admin-only): Trims `Name` (2â€“100 chars), normalizes blank `Description` to `null`, enforces case-insensitive uniqueness via `NormalizedName` (including Unicode/Vietnamese), and supports self-casing updates (`Id != request.Id`).
  - `GetCategoriesAsync` (`Admin` & `Cashier`): Filters `IsActive` by default (`includeInactive = false`) and sorts ascending by `Name` (case-insensitive) then `Id`.
- **Book Management (`IBookService` / `BookService`):**
  - `CreateBookAsync` (Admin-only): Validates `Isbn` (3â€“32 chars, no internal whitespace, case-insensitive unique), `Title` (1â€“200), `Author` (1â€“150), optional `Publisher`, active existing `CategoryId`, `UnitPrice > 0`, `InitialStock >= 0`, `LowStockThreshold >= 0`; computes `IsLowStock = (StockQuantity <= LowStockThreshold)`.
  - `UpdateBookAsync` (Admin-only): Preserves `StockQuantity` intact (never overwrites inventory directly), recomputes `IsLowStock`, allows keeping the book's current category even if inactive while blocking switches to inactive/missing categories, and enforces ISBN uniqueness against other books.
  - `SetBookActiveAsync` (Admin-only): Soft-toggles selling status (`IsActive`) persistently.
- **Quick Counter Lookup & Search (`GetBookByIdAsync`, `GetBookByIsbnAsync`, `SearchBooksAsync` â€” `Admin` & `Cashier`):**
  - Supports case-insensitive trimmed ISBN lookup and combined search by keyword (`Isbn`, `Title`, or `Author`, Unicode case-insensitive), `CategoryId`, `IncludeInactive` (default `false`), and `LowStockOnly`, sorted by `Title` (case-insensitive) then `Id`.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - Migrated `App.xaml.cs` to `CatalogModuleFactory.CreateForSqlite` sharing the single local SQLite DB.
  - Added **SÃ¡ch & Thá»ƒ loáº¡i** tab on `MainWindow` backed by `CatalogViewModel`: quick search bar (keyword + Enter key binding, category filter, low-stock checkbox, inactive toggle), Books `DataGrid` with color-coded `IsLowStock` badge (`Sáº¯p háº¿t` / `Äá»§ hÃ ng`), and an Admin-only right-hand management panel for Book & Category CRUD (`Cashier` sees read-only search & lookup only).
  - `[CHÃˆN HÃŒNH 3.2: MÃ n hÃ¬nh Quáº£n lÃ½ SÃ¡ch & Thá»ƒ loáº¡i]`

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
  - Replaced placeholder overview tab with a full **BÃ¡n hÃ ng POS** MVVM workspace (`PosViewModel`): quick counter book search, shopping cart with `+`/`-`/`X`/Clear controls, customer name, discount %, payment method selector, amount paid + "Äá»§ tiá»n" shortcut, real-time totals & change calculation, and async checkout that refreshes Catalog stock + Order History and opens `ReceiptWindow` (preview, Copy, Save `.txt`).
  - Added **Lá»‹ch sá»­ HÃ³a Ä‘Æ¡n** tab (`OrderHistoryViewModel`) with OrderCode/Date filters, RBAC scope indicator, snapshot item detail grid, and **Xem / LÆ°u biÃªn lai** action.
  - `[CHÃˆN HÃŒNH 3.3: MÃ n hÃ¬nh BÃ¡n hÃ ng Quáº§y POS & BiÃªn lai HÃ³a Ä‘Æ¡n]`

### `FEAT-04`: Inventory Stock-In Transactions & Multithreaded Low-Stock Alert Monitoring
- **Database Schema & Legacy Upgrade (`BookstoreDbContext` + `BookstoreDatabaseInitializer` + `InventoryModuleFactory`):**
  - Extended `BookstoreDbContext` to 7 tables by adding `StockReceipts` (`IX_StockReceipts_ReceiptCode` unique index, `IX_StockReceipts_StaffId`, `IX_StockReceipts_CreatedAtUtc`, FK `StaffId -> StaffAccounts.Id` `Restrict`) and `StockReceiptItems` (`IX_StockReceiptItems_StockReceiptId`, `IX_StockReceiptItems_BookId`, FK `StockReceiptId -> StockReceipts.Id` `Cascade`, FK `BookId -> Books.Id` `Restrict`).
  - Added idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE [UNIQUE] INDEX IF NOT EXISTS` DDL statements in `BookstoreDatabaseInitializer` so legacy `FEAT-01..03` SQLite databases upgrade cleanly with zero data loss while keeping `AuthModuleFactory`, `CatalogModuleFactory`, and `PosModuleFactory` 100% backward compatible.
- **Atomic Stock-In Receipt Service (`IInventoryService` / `InventoryService` + `EfInventoryRepository`):**
  - `CreateStockReceiptAsync` (Admin-only, verified both in service RBAC and inside the DB transaction that `StaffAccount` exists, has `UserRole.Admin`, and `IsActive == true`): validates `SupplierName` (trimmed 2â€“150 chars), normalizes `Notes`, enforces non-empty items (`BookId > 0`, `Quantity > 0`, `UnitCost > 0`), rejects duplicate `BookId` rows in the same receipt, verifies all books exist and `IsActive == true`, executes atomic `ExecuteUpdateAsync` stock increments (`StockQuantity = StockQuantity + qty`) in deterministic `BookId` order inside a `Serializable` EF Core transaction, generates unique `IMP-yyyyMMdd-XXXXXX` codes, and stores immutable `BookIsbnSnapshot`/`BookTitleSnapshot` rows.
  - Shared `SqliteWriteLockRegistry` (`ConcurrentDictionary<string, SemaphoreSlim>` keyed by canonical DB path) coordinates writes across both `EfPosOrderRepository` (POS sales) and `EfInventoryRepository` (stock-in receipts), ensuring zero lost updates and zero overselling under simultaneous `Task.WhenAll` workloads.
  - `GetStockReceiptByIdAsync` & `GetStockReceiptsAsync` (Admin-only): filters by `FromUtc`, `ToUtc`, case-insensitive `SupplierKeyword` and `ReceiptCodeKeyword`, sorted newest-first (`CreatedAtUtc` desc, `Id` desc).
  - `GetLowStockBooksAsync` (`Admin` & `Cashier`): returns books with `StockQuantity <= LowStockThreshold` (active-only by default, optional `includeInactive`), computes `Deficit = Math.Max(0, LowStockThreshold - StockQuantity)`, and sorts by urgency (`StockQuantity` asc â†’ `Title` asc case-insensitive â†’ `BookId` asc).
- **Multithreaded Background Low-Stock Monitor (`ILowStockMonitor` / `LowStockMonitor`):**
  - Runs an asynchronous background polling loop (`Task.Run` + `PeriodicTimer` + `CancellationTokenSource`) that scans active low-stock books periodically without blocking caller or UI threads.
  - Exposes thread-safe immutable snapshots (`LatestAlerts`, `LastCheckedAtUtc`, `IsRunning`) via `Volatile.Read`/`Volatile.Write` on a private `MonitorSnapshot` record and raises `AlertsUpdated` outside locks.
  - Enforces `interval > TimeSpan.Zero` (`ArgumentOutOfRangeException`), idempotent `Start(...)` and `StopAsync()`, and guarantees clean shutdown inside `BookstoreInventoryEnvironment.DisposeAsync()` before clearing SQLite pools so no events fire after stop/dispose.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - Migrated `App.xaml.cs` to `InventoryModuleFactory.CreateForSqlite`.
  - Starts `LowStockMonitor.Start(TimeSpan.FromSeconds(30))` upon opening `MainWindow` and stops cleanly on logout/close; binds a clickable header badge **"Sáº¯p háº¿t hÃ ng (N)"** updated safely from background threads via `Dispatcher.InvokeAsync`.
  - Added **Nháº­p kho & Cáº£nh bÃ¡o** tab (`InventoryViewModel`): real-time low-stock alert grid with **QuÃ©t láº¡i ngay** (`Admin` & `Cashier`), plus Admin-only **Láº­p Phiáº¿u nháº­p kho má»›i** (multi-line draft, quick-pick `+ Nháº­p` from alert rows, live cost summary) and **Lá»‹ch sá»­ Phiáº¿u nháº­p kho** (filters + snapshot detail grid), automatically refreshing Catalog, POS, and alerts after every stock receipt.
  - `[CHÃˆN HÃŒNH 3.4: MÃ n hÃ¬nh Nháº­p kho & Cáº£nh bÃ¡o Sáº¯p háº¿t hÃ ng]`

### `FEAT-06`: Customer Membership, Atomic Loyalty Points Redemption/Earning & Purchase History
- **Database Schema & Legacy Upgrade (`BookstoreDbContext` + `BookstoreDatabaseInitializer` + `CustomerModuleFactory`):**
  - Extended `BookstoreDbContext` to **9 tables** (3NF) by adding `Customers` (`IX_Customers_NormalizedPhoneNumber` unique index) and `CustomerOrderRecords` (`IX_CustomerOrderRecords_CustomerId`, `IX_CustomerOrderRecords_SaleOrderId` unique index enforcing 1â€“1 link per invoice, `DeleteBehavior.Restrict` FKs to `Customers` and `SaleOrders`) without altering legacy `SaleOrders`.
  - Added idempotent DDL statements in `BookstoreDatabaseInitializer` so legacy `FEAT-01..05` SQLite databases upgrade automatically with zero data loss while keeping all 5 earlier module factories (`Auth`, `Catalog`, `Pos`, `Inventory`, `Ai`) 100% backward compatible.
- **Customer Lifecycle & Phone Normalization (`ICustomerService` / `CustomerService`):**
  - `CustomerService.TryNormalizePhoneNumber`: trims display phone, strips spaces, `-`, and `.`, accepts optional leading `+` with `9..15` ASCII digits, rejecting malformed/duplicate numbers across formats (e.g., `"0901 234 567"` vs `"0901-234-567"`).
  - `CreateCustomerAsync` (`Admin` & `Cashier`): validates trimmed `FullName` (`2..150`), unique normalized phone, optional email (`<= 150`, valid `@`, no whitespace); initializes `LoyaltyPoints = 0`, `TotalSpent = 0m`, `IsActive = true`.
  - `UpdateCustomerAsync` & `SetCustomerActiveAsync` (**Admin-only**): enforces phone uniqueness excluding self (`Id != request.Id`), allows reformatting own phone, and executes targeted column updates (`ExecuteUpdateAsync`) so `LoyaltyPoints` and `TotalSpent` are always preserved.
  - `GetCustomerByIdAsync`, `GetCustomerByPhoneAsync` (normalizes lookup query), and `SearchCustomersAsync` (`IncludeInactive = false` default, case-insensitive substring match across `FullName`, `PhoneNumber`, `NormalizedPhoneNumber`, `Email`, sorted by `FullName` ASC then `Id` ASC).
- **Atomic Member POS Checkout & Concurrency Safety (`CreateMemberOrderAsync` / `EfCustomerRepository`):**
  - Shares `SqliteWriteLockRegistry` with `EfPosOrderRepository` and `EfInventoryRepository` and executes inside a single EF Core `IsolationLevel.Serializable` transaction: validates active staff, active customer, sufficient points, active books/stock, computes `PercentDiscountAmount` (`AwayFromZero`) + `LoyaltyDiscountAmount` (`1 point = 1,000 VNÄ`, capped by `AfterPercentDiscount`), `TotalAmount`, `ChangeAmount`, and `PointsEarned = Floor(TotalAmount / 10,000 VNÄ)`.
  - Performs deterministic `BookId`-ordered conditional `ExecuteUpdateAsync` stock deductions (`IsActive && StockQuantity >= qty`), conditional atomic `Customers` update (`IsActive && LoyaltyPoints >= pointsToRedeem`), and inserts `SaleOrder` (`CustomerName = customer.FullName`) + `SaleOrderItems` + `CustomerOrderRecord` atomically; any error triggers complete rollback across all tables, guaranteeing zero negative points under `Task.WhenAll` concurrency.
  - Member invoices remain 100% interoperable with `IPosOrderService` (`GetOrderByIdAsync`, `GetOrderByCodeAsync`, `FormatReceiptTextAsync`).
- **Member Purchase History (`GetCustomerPurchaseHistoryAsync`):**
  - Accessible to both `Admin` and `Cashier` for counter consultation; returns the target member's orders (including `Items` snapshots) sorted newest-first (`CreatedAtUtc` desc, then `Id` desc), excluding walk-in and other members' orders.
- **WPF Desktop UI (`BookstorePOS.Wpf`):**
  - Migrated `App.xaml.cs` to `CustomerModuleFactory.CreateForSqliteFromEnvironment(...)`.
  - Added **KhÃ¡ch hÃ ng** tab (`CustomerViewModel`): search bar (keyword + include-inactive toggle), member list `DataGrid` with points/total spent/status, member registration card (`Admin` & `Cashier`), Admin-only edit & lock/unlock controls, and bottom master-detail **Lá»‹ch sá»­ mua hÃ ng** grids.
  - Extended **BÃ¡n hÃ ng POS** (`PosViewModel`): phone lookup bar (`TÃ¬m TV` / `KhÃ¡ch láº»`), live member badge, points redemption input + `Tá»‘i Ä‘a` shortcut (`1 Ä‘iá»ƒm = 1.000 â‚«`), real-time loyalty discount & estimated points earned (`+N Ä‘iá»ƒm`), automatic `CreateMemberOrderAsync` checkout when a member is attached (falling back to `CreateOrderAsync` for walk-in customers), receipt loyalty footer, and automatic **KhÃ¡ch hÃ ng** tab refresh after checkout.
  - `[CHÃˆN HÃŒNH 3.5: MÃ n hÃ¬nh KhÃ¡ch hÃ ng ThÃ nh viÃªn & TÃ­ch Ä‘iá»ƒm táº¡i POS]`

## Technical Implementation
### OOP Principles
- **Clean Layered Architecture & Dependency Inversion (`Domain` â† `Application` â† `Infrastructure` â† `Wpf`):**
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
  - `Views/LoginWindow.xaml` â†” `ViewModels/LoginViewModel.cs`
  - `Views/ReceiptWindow.xaml` (receipt preview, clipboard copy, `.txt` export via `SaveFileDialog`)
  - `MainWindow.xaml` â†” `ViewModels/MainViewModel.cs`, `ViewModels/PosViewModel.cs`, `ViewModels/OrderHistoryViewModel.cs`, `ViewModels/CustomerViewModel.cs`, `ViewModels/CatalogViewModel.cs`, `ViewModels/InventoryViewModel.cs`, and `ViewModels/AiInsightsViewModel.cs`
  - `Commands/AsyncRelayCommand.cs`, `Commands/RelayCommand.cs`
  - `Converters/AuthUiConverters.cs`, `Converters/CatalogUiConverters.cs`, `Converters/PosUiConverters.cs`, `Converters/AiUiConverters.cs`, `Converters/BindingProxy.cs`
- Role-based UI visibility: the Staff Management tab, AI Insights tab, Catalog Admin side panel, Customer edit/lock controls, Stock Receipt creation form, Stock Receipt History sub-tab, and quick-import action column bind `Visibility` to `IsAdmin`; `Cashier` retains access to POS Counter (with Member lookup/loyalty redemption & AI Assistant), Own Order History, Member registration/lookup/purchase history, Book Lookup, and Real-Time Low-Stock Alerts.
- `App.xaml` uses `ShutdownMode="OnExplicitShutdown"` to orchestrate seamless `LoginWindow` â†” `MainWindow` transitions on login and logout, storing local runtime DB in `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` initialized via `CustomerModuleFactory.CreateForSqliteFromEnvironment(...)`.

### Multithreading Techniques
- **Asynchronous I/O (`async/await` + `CancellationToken` + `ConfigureAwait(false)`):** All EF Core database queries, transactions, schema initialization, and Auth/Staff/Catalog/POS/Inventory service calls run asynchronously so neither worker threads nor the WPF UI Dispatcher thread block on I/O.
- **Background Periodic Polling (`PeriodicTimer` + `Task.Run` + `CancellationTokenSource`):** `LowStockMonitor` (`src/BookstorePOS.Application/Services/LowStockMonitor.cs`) spawns a single dedicated background polling loop via `Task.Run` driven by `.NET 8`'s non-overlapping `PeriodicTimer`. Lifecycle transitions (`Start`, `StopAsync`, `DisposeAsync`) are synchronized via `_lifecycleLock` to ensure `Start` and `StopAsync` are idempotent, `StopAsync` awaits full loop termination before returning, and no `AlertsUpdated` event can ever be raised after stop or disposal.
- **Lock-Free Thread-Safe Snapshot Publication (`Volatile.Read` / `Volatile.Write`):** `LowStockMonitor` publishes low-stock scan results as an immutable `MonitorSnapshot(IReadOnlyList<LowStockAlertDto> Alerts, DateTime? LastCheckedAtUtc)` record stored via `Volatile.Write` and read via `Volatile.Read`, preventing torn reads and avoiding lock-reentrancy deadlocks when event subscribers inspect `LatestAlerts` or `LastCheckedAtUtc`.
- **Cross-Thread WPF UI Marshaling (`Dispatcher.InvokeAsync`):** `MainViewModel` subscribes to `LowStockMonitor.AlertsUpdated` (invoked on thread-pool worker threads) and marshals updates to `LowStockAlertCount`, `LowStockBadgeText`, and `InventoryViewModel.LowStockAlerts` (`ObservableCollection`) back onto the WPF UI thread asynchronously via `_uiDispatcher.InvokeAsync(...)`, eliminating cross-thread `InvalidOperationException` crashes and avoiding shutdown deadlocks.
- **Shared SQLite Write Serialization (`ConcurrentDictionary<string, SemaphoreSlim>`):** `SqliteWriteLockRegistry` (`src/BookstorePOS.Infrastructure/Persistence/SqliteWriteLockRegistry.cs`) coordinates per-DB-file `SemaphoreSlim(1, 1)` locks across `EfPosOrderRepository` (walk-in POS sales), `EfInventoryRepository` (stock-in receipts), and `EfCustomerRepository` (member profile updates & atomic member POS loyalty checkouts), combined with EF Core `Serializable` transactions and atomic `ExecuteUpdateAsync` stock/loyalty updates. This prevents `SQLITE_BUSY` contention, lost updates, negative stock, and negative loyalty points even under concurrent `Task.WhenAll` workloads.
- **Thread-Safe Initialization & UI Command Throttling:** All environment classes guard `InitializeAsync` with `SemaphoreSlim(1, 1)`, and `AsyncRelayCommand` prevents duplicate UI submissions via `IsBusy`.

## Challenges and Solutions
- **Challenge 1 â€” SQLite file handle locking on Windows during test cleanup:** SQLite connection pooling can hold temporary `.db` files open after `DbContext` disposal.
  - **Solution:** Implemented `SqliteConnection.ClearPool(connection)` scoped to the environment's connection string inside `BookstoreAuthEnvironment`, `BookstoreCatalogEnvironment`, and `BookstorePosEnvironment` `DisposeAsync()`.
- **Challenge 2 â€” WPF `PasswordBox` data binding limitation:** WPF intentionally does not expose `PasswordBox.Password` as a bindable `DependencyProperty` for security reasons.
  - **Solution:** Synchronized `PasswordChanged` events cleanly to ViewModel properties (`LoginViewModel.Password`, `MainViewModel.NewPassword`) and raised `NewStaffFormCleared` event from `MainViewModel` to clear `PasswordBox` after successful staff creation.
- **Challenge 3 â€” EF Core `HasDefaultValue(5)` overwriting explicit `LowStockThreshold = 0` on insert:** Configuring a non-zero DB default on a non-nullable `int` property caused EF Core to omit `0` (CLR default) during `INSERT` and substitute `5`.
  - **Solution:** Configured `LowStockThreshold` with `.ValueGeneratedNever()` in `BookstoreDbContext` while retaining the CLR default `= 5` on `Book` and `CreateBookRequest`, ensuring explicit `0` persists accurately.
- **Challenge 4 â€” Upgrading legacy `FEAT-01`/`FEAT-02` local SQLite databases & Unicode case-insensitive search:** `EnsureCreatedAsync()` skips new tables when earlier tables already exist, and SQLite `LIKE` is ASCII-only case-insensitive.
  - **Solution:** Added idempotent `CREATE TABLE IF NOT EXISTS` / `CREATE INDEX IF NOT EXISTS` statements for all 5 tables in `BookstoreDatabaseInitializer` (verified by dedicated legacy-DB upgrade unit tests) and performed Unicode `StringComparison.OrdinalIgnoreCase` keyword filtering and sorting in service layers.
- **Challenge 5 â€” Preventing overselling & SQLite `SQLITE_BUSY` under concurrent POS checkouts (`Task.WhenAll`):** Multiple concurrent cashiers buying the last copy of a book can race on read-then-write stock checks or trigger SQLite write-lock contention.
  - **Solution:** Extracted a shared `SqliteWriteLockRegistry` (`ConcurrentDictionary<string, SemaphoreSlim>`) used by both `EfPosOrderRepository` and `EfInventoryRepository`, paired with EF Core `Serializable` transactions and atomic SQL stock updates (`ExecuteUpdateAsync`), verified by Acceptance concurrency tests and mixed POS + Stock-In unit concurrency tests.
- **Challenge 6 â€” Background low-stock polling lifecycle & WPF UI thread safety:** Background polling timers can leak tasks on logout/shutdown, emit stale events after `StopAsync()`, or throw cross-thread exceptions when mutating WPF `ObservableCollection`.
  - **Solution:** Built `LowStockMonitor` with `PeriodicTimer` + `CancellationTokenSource` where `StopAsync()`/`DisposeAsync()` awaits loop exit before returning and checks `token.IsCancellationRequested` before publishing snapshots via `Volatile.Write`; `MainViewModel` marshals all `AlertsUpdated` UI mutations through `_uiDispatcher.InvokeAsync(...)` and unsubscribes/stops the monitor cleanly on logout and window close.
- **Challenge 7 â€” Preventing negative loyalty points & preserving exact decimal `TotalSpent` under concurrent member checkouts (`FEAT-06`):** SQLite stores `decimal` values as `TEXT` (making SQL-side `TotalSpent + @delta` arithmetic imprecise), while concurrent redemptions of the same point balance can race into negative points.
  - **Solution:** `EfCustomerRepository.CreateMemberOrderAtomicAsync` acquires the shared `SqliteWriteLockRegistry` lock and runs a single `IsolationLevel.Serializable` transaction combining conditional SQL `ExecuteUpdateAsync` (`WHERE Id = @id AND IsActive = 1 AND LoyaltyPoints >= @redeem` with integer delta `pointsEarned - pointsToRedeem`) and exact C# `decimal` `TotalSpent` calculation, verified under `Task.WhenAll` concurrency across both single and distinct environment instances.

## Git Commit History
Recorded directly from `git log` on repository `BookstorePOS` (all feature PRs merged into protected `main` after passing GitHub Actions CI):

| PR / Phase | Branch | Merge / Head Commit | Date | Key Commits & Milestones (from `git log`) |
|---|---|---|---|---|
| **Phase 0** | `main` | `475db55` | 2026-12-17 | `475db55` â€” Scaffold `.NET 8` solution (`BookstorePOS.sln`), docs, `.github/workflows/ci.yml`, role prompts, and `T-000` stub |
| **PR #1 (`FEAT-00`)** | `feat/FEAT-00-smoke-test` | `de0506a` | 2026-12-17 | `7b01709` (`T-000` Dev) â€” `SystemHealthChecker` smoke test (`5/5` unit tests) & initial CI verification |
| **PR #2 (`FEAT-01`)** | `feat/FEAT-01-auth-staff` | `f547bba` | 2026-12-17 | `20a0d6c` (Master spec/contracts) â†’ `0b52a43` (`T-001` QA acceptance tests) â†’ `69fabc3` â†’ `9740799` (`T-002` Dev: Auth, PBKDF2-SHA256, Staff, EF Core SQLite, WPF MVVM; `75/75` pass) |
| **PR #3 (`FEAT-02`)** | `feat/FEAT-02-books-categories` | `4a3bb74` | 2026-12-18 | `8772e26` (Master) â†’ `b31ee7e` (`T-003` QA) â†’ `5446cd9` â†’ `2963ec0` (`T-004` Dev: Categories & Books 1â€“N, quick search, WPF Catalog tab; `144/144` pass) |
| **PR #4 (`FEAT-03`)** | `feat/FEAT-03-pos-sales` | `bfc043a` | 2026-12-18 | `a1dece5` (Master) â†’ `f230b95` (`T-005` QA) â†’ `730f237` â†’ `9b61b96` (`T-006` Dev: POS atomic stock-deduction transactions, order history RBAC, `ReceiptWindow`; `196/196` pass) |
| **PR #5 (`FEAT-04`)** | `feat/FEAT-04-inventory-alerts` | `641fe07` | 2026-12-18 | `16dcd41` (Master) â†’ `9b6c3dd` (`T-007` QA) â†’ `6453ee5` â†’ `041baff` (`T-008` Dev: Stock-in transactions, `SqliteWriteLockRegistry`, multithreaded `LowStockMonitor`; `244/244` pass) |
| **PR #6 (`FEAT-05`/`07`)** | `feat/FEAT-05-ai-assistant` | `38ccf58` | 2026-12-18 | `5ec37d9` (Master) â†’ `5ffea6d` (`T-009` QA) â†’ `3616d9e` â†’ `aa53aa7` (`T-010` Dev: `GeminiRestAiClient`, Anti-Hallucination Guardrail, 4-signal Local Fallback, AI Insights tab; `320/320` pass) |
| **PR #7 (`FEAT-06`)** | `feat/FEAT-06-customers-loyalty` | `f7260dc` | 2026-12-22 | `6186e86` (Master) â†’ `0fff213` (`T-011` QA) â†’ `7648f6d` â†’ `96c5f7f` (`T-012` Dev: 9-table schema, phone normalization, atomic member loyalty checkout, WPF Customer tab; `391/391` pass) |
| **In Progress (`CICD-01`)** | `feat/CICD-01-publish-artifact` | `d8fc7cf` (+ `T-013`) | 2026-12-22 | `d8fc7cf` (Master spec & `T-013`) â†’ Dev upgrade of `.github/workflows/ci.yml` (`build-and-test` `.trx` + `publish-wpf` `BookstorePOS-win-x64`), `.gitignore`, and Living Reports |

- `[TODO: Bá»• sung báº£ng Ä‘Ã³ng gÃ³p commit / phÃ¢n cÃ´ng chi tiáº¿t cá»§a 5 thÃ nh viÃªn theo MSSV khi hoÃ n táº¥t báº£n ná»™p cuá»‘i]`

## Code Quality and Documentation
- **Zero-Warning Release Build:** `dotnet build BookstorePOS.sln --configuration Release --no-restore` passes with **`0 Warning(s)` and `0 Error(s)`** across all 6 projects (`Domain`, `Application`, `Infrastructure`, `Wpf`, `AcceptanceTests`, `UnitTests`).
- **Strict Clean Architecture & Dependency Inversion:** Unidirectional dependencies (`Domain` â† `Application` â† `Infrastructure` â† `Wpf`) keep business rules independent of EF Core, SQLite, Gemini HTTP transport, and WPF UI classes.
- **Nullable Safety & Async Discipline:** `<Nullable>enable</Nullable>` is enforced across every `.csproj`; all database operations, background low-stock polling, and AI HTTP calls use `async/await` with `CancellationToken` and `ConfigureAwait(false)` so the WPF UI thread never blocks.
- **Strict MVVM Separation:** Views (`LoginWindow.xaml`, `MainWindow.xaml`, `ReceiptWindow.xaml`) bind cleanly to ViewModels inheriting `ViewModelBase`, using `AsyncRelayCommand` / `RelayCommand` and value converters without leaking business logic into code-behind.
- **Makerâ€“Checker Verification & Secret Hygiene:** QA authored all `310` acceptance tests strictly from Specs & Contracts (`T-001`, `T-003`, `T-005`, `T-007`, `T-009`, `T-011`); Dev implemented production code and `81` unit tests (`T-002`, `T-004`, `T-006`, `T-008`, `T-010`, `T-012`) without modifying any acceptance tests. `.gitignore` excludes `.env`, `*.db*`, `bin/`, `obj/`, `out/`, `publish/`, and `TestResults/`.
- **Living Documentation:** Architecture specs (`docs/specs/`), task audit trails (`docs/tasks/T-000..T-013.md`), technical context (`docs/CONTEXT.md`), and the 4 course report markdown sources (`docs/report/report1..4.md`) are updated continuously with each PR.

## Testing Activities
Verified on Release build (`dotnet restore` â†’ `dotnet build --configuration Release --no-restore` â†’ `dotnet test --configuration Release --no-build`):

| Test Project | Scope | Passed | Failed | Skipped | Total |
|---|---|---:|---:|---:|---:|
| `tests/BookstorePOS.AcceptanceTests` | `FEAT-01` Auth & Staff (`54`, QA `T-001`) + `FEAT-02` Books & Categories (`65`, QA `T-003`) + `FEAT-03` POS Sales (`44`, QA `T-005`) + `FEAT-04` Inventory & Low-Stock Monitor (`43`, QA `T-007`) + `FEAT-05` AI Assistant & Sales Trend (`56`, QA `T-009`) + `FEAT-06` Customers & Loyalty (`48`, QA `T-011`) End-to-End on SQLite | **310** | 0 | 0 | **310** |
| `tests/BookstorePOS.UnitTests` | `SystemHealthCheckerTests` (5) + `Pbkdf2PasswordHasherTests` (16) + `CatalogInfrastructureAndServiceTests` (4) + `PosInfrastructureAndServiceTests` (8) + `InventoryInfrastructureAndMonitorTests` (5) + `AiInfrastructureAndParserTests` (20) + `CustomerInfrastructureAndServiceTests` (23) | **81** | 0 | 0 | **81** |
| **Total Automated Tests** | **All xUnit Suites (`BookstorePOS.sln`, Release)** | **391** | **0** | **0** | **391** |

- `[TODO: Ghi nháº­n káº¿t quáº£ kiá»ƒm thá»­ thá»§ cÃ´ng giao diá»‡n WPF LoginWindow & MainWindow (Tab POS kÃ¨m TÃ­ch Ä‘iá»ƒm & AI, Lá»‹ch sá»­ HÃ³a Ä‘Æ¡n, KhÃ¡ch hÃ ng, SÃ¡ch/Thá»ƒ loáº¡i, Nháº­p kho & Cáº£nh bÃ¡o, PhÃ¢n tÃ­ch AI, NhÃ¢n viÃªn) kÃ¨m áº£nh chá»¥p mÃ n hÃ¬nh 3.1â€“3.5]`

## Next Steps
- Open and merge the PR for `feat/CICD-01-publish-artifact` (`T-013`) into `main` once GitHub Actions confirms both `build-and-test` (`391/391` tests + `test-results` artifact) and `publish-wpf` (`BookstorePOS-win-x64` artifact) pass.
- Download and smoke-test the packaged `BookstorePOS-win-x64` desktop artifact on Windows to capture UI screenshots (`3.1â€“3.5`, `4.1`) and GitHub Actions workflow/artifact screenshots (`4.2â€“4.3`).
- Fill in the 5 team members' real student IDs (MSSV) and individual contribution tables, then export and format the 4 final `.docx` course reports mapped from `docs/report/report1..4.md`.

---

# Report 4: AI + CI/CD + Testing Report (Integration Phase)

## AI Feature Integration

### 1. Tá»•ng quan Kiáº¿n trÃºc AI (`FEAT-05`)
Há»‡ thá»‘ng **BookstorePOS** tÃ­ch há»£p hai tÃ­nh nÄƒng AI thá»±c táº¿ cháº¡y báº¥t Ä‘á»“ng bá»™ (`async/await`, `CancellationToken`, khÃ´ng khÃ³a UI thread WPF) thÃ´ng qua há»£p Ä‘á»“ng `IAiAssistantService` vÃ  Ä‘iá»ƒm khá»Ÿi táº¡o `AiModuleFactory`:
1. **Trá»£ lÃ½ AI Gá»£i Ã½ SÃ¡ch táº¡i Quáº§y (`RecommendBooksAsync` â€” `Admin` & `Cashier`):**
   - Nháº­n ngá»¯ cáº£nh giá» hÃ ng hiá»‡n táº¡i (`CartBookIds`), nhu cáº§u khÃ¡ch hÃ ng (`CustomerInterest`), giá»›i háº¡n `MaxResults` (`1..20`), vÃ  tÃ¹y chá»n `OnlyInStock`.
   - Lá»c táº­p sÃ¡ch á»©ng viÃªn há»£p lá»‡ trong SQLite (`IsActive == true`, chÆ°a náº±m trong giá», cÃ²n tá»“n kho náº¿u `OnlyInStock == true`). Náº¿u khÃ´ng cÃ²n á»©ng viÃªn nÃ o, tráº£ rá»—ng ngay mÃ  khÃ´ng tiÃªu tá»‘n lá»i gá»i API.
   - Gá»i **Google Gemini REST API** (`GeminiRestAiClient : IAiTextGenerationClient`) táº¡i endpoint `https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent` vá»›i header báº£o máº­t `x-goog-api-key`.
   - Báº£o vá»‡ Ä‘áº§u ra báº±ng **Lá»›p Chá»‘ng Bá»‹a Äáº·t (Anti-Hallucination Guardrail)** vÃ  tá»± Ä‘á»™ng chuyá»ƒn mÆ°á»£t sang **Thuáº­t toÃ¡n Local Fallback Ä‘a tÃ­n hiá»‡u** khi offline, thiáº¿u `GEMINI_API_KEY`, lá»—i máº¡ng/HTTP, timeout vÆ°á»£t `AI_TIMEOUT_SECONDS`, hoáº·c pháº£n há»“i JSON há»ng/chá»©a toÃ n mÃ£ sÃ¡ch bá»‹a.
2. **PhÃ¢n tÃ­ch Xu hÆ°á»›ng BÃ¡n hÃ ng ThÃ´ng minh (`GetSalesTrendSummaryAsync` â€” `Admin` only):**
   - TÃ­nh toÃ¡n **chÃ­nh xÃ¡c tuyá»‡t Ä‘á»‘i 100% tá»« SQLite** (`SaleOrders`, `SaleOrderItems`, `Books`): `TotalOrders`, `TotalBooksSold`, `TotalRevenue` (tá»•ng `TotalAmount` sau chiáº¿t kháº¥u), vÃ  `TopSellingBooks` (gom theo `BookId`, sáº¯p xáº¿p `QuantitySold` giáº£m dáº§n â†’ `Revenue` giáº£m dáº§n â†’ `BookId` tÄƒng dáº§n, kÃ¨m `CurrentStock` thá»±c táº¿).
   - Gá»­i bá»™ sá»‘ liá»‡u tháº­t Ä‘Ã£ tá»•ng há»£p cho Gemini AI Ä‘á»ƒ sinh Ä‘oáº¡n nháº­n xÃ©t xu hÆ°á»›ng vÃ  gá»£i Ã½ nháº­p kho (hoáº·c tá»± Ä‘á»™ng sinh nháº­n xÃ©t cá»¥c bá»™ cÃ³ cáº¥u trÃºc khi offline), Ä‘áº£m báº£o **AI khÃ´ng bao giá» cÃ³ thá»ƒ bá»‹a sá»‘ liá»‡u tÃ i chÃ­nh**.

### 2. Báº£o máº­t Cáº¥u hÃ¬nh & TÃ¡ch biá»‡t Kiá»ƒm thá»­
- **KhÃ´ng hardcode API key:** `EnvFileLoader` (`src/BookstorePOS.Infrastructure/Ai/EnvFileLoader.cs`) Ä‘á»c `GEMINI_API_KEY`, `GEMINI_MODEL` (máº·c Ä‘á»‹nh `gemini-2.5-flash`), vÃ  `AI_TIMEOUT_SECONDS` (máº·c Ä‘á»‹nh `15` giÃ¢y) tá»« biáº¿n mÃ´i trÆ°á»ng há»‡ thá»‘ng trÆ°á»›c, sau Ä‘Ã³ má»›i Ä‘á»c bá»• sung tá»« file `.env` cá»¥c bá»™ (náº¿u cÃ³, khÃ´ng bao giá» ghi Ä‘Ã¨ biáº¿n mÃ´i trÆ°á»ng há»‡ thá»‘ng vÃ  `.env` bá»‹ cháº·n bá»Ÿi `.gitignore`).
- **KhÃ´ng rÃ² rá»‰ khÃ³a bÃ­ máº­t:** `GeminiRestAiClient` truyá»n API key qua HTTP header `x-goog-api-key` (khÃ´ng gáº¯n lÃªn URL query string) vÃ  khÃ´ng bao gá»“m key trong thÃ´ng Ä‘iá»‡p ngoáº¡i lá»‡.
- **Kháº£ nÄƒng kiá»ƒm thá»­ xÃ¡c Ä‘á»‹nh (Deterministic Testing):** TÃ¡ch `IAiTextGenerationClient` cho phÃ©p kiá»ƒm thá»­ nghiá»‡m thu (`AiModuleFactory.CreateForSqlite`) tiÃªm fake client Ä‘á»ƒ mÃ´ phá»ng Ä‘áº§y Ä‘á»§ cÃ¡c ká»‹ch báº£n Gemini há»£p lá»‡, markdown-wrapped JSON, hallucination, lá»—i HTTP, timeout vÃ  caller cancellation mÃ  khÃ´ng phá»¥ thuá»™c máº¡ng hay lá»™ key trÃªn CI.

### 3. SÆ¡ Ä‘á»“ Luá»“ng xá»­ lÃ½ AI, Guardrail & Local Fallback (Mermaid)
```mermaid
flowchart TD
    A["YÃªu cáº§u gá»£i Ã½ (CartBookIds, CustomerInterest, MaxResults)"] --> B{"Kiá»ƒm tra Auth & Input (1..20)"}
    B -- "KhÃ´ng há»£p lá»‡" --> C["OperationResult.Fail"]
    B -- "Há»£p lá»‡" --> D["Lá»c á»©ng viÃªn há»£p lá»‡ trong SQLite\n(IsActive, khÃ´ng á»Ÿ giá», OnlyInStock)"]
    D --> E{"CÃ³ á»©ng viÃªn > 0?"}
    E -- "KhÃ´ng" --> F["Tráº£ danh sÃ¡ch rá»—ng\n(KhÃ´ng gá»i AI API)"]
    E -- "CÃ³" --> G{"aiClient != null vÃ  IsConfigured?"}
    G -- "KhÃ´ng" --> M["Local Fallback Ä‘a tÃ­n hiá»‡u\n(Co-occurrence + Thá»ƒ loáº¡i/TÃ¡c giáº£ + Tá»« khÃ³a + BÃ¡n cháº¡y)"]
    G -- "CÃ³" --> H["Gá»­i Prompt + Danh sÃ¡ch á»©ng viÃªn tá»›i Gemini REST API\n(Linked CancellationTokenSource vá»›i aiTimeout)"]
    H --> I{"Caller há»§y token?"}
    I -- "CÃ³" --> J["NÃ©m OperationCanceledException"]
    I -- "KhÃ´ng, lá»—i/timeout" --> M
    H -- "ThÃ nh cÃ´ng" --> K["AiResponseParser bÃ³c markdown fence & parse JSON"]
    K -- "JSON rá»—ng/lá»—i" --> M
    K -- "Há»£p lá»‡" --> L["Anti-Hallucination Guardrail\nLoáº¡i bookId bá»‹a / ngá»«ng bÃ¡n / háº¿t hÃ ng / trong giá» / trÃ¹ng láº·p\nGáº¯n metadata tháº­t tá»« SQLite"]
    L --> N{"CÃ²n >= 1 sÃ¡ch há»£p lá»‡?"}
    N -- "CÃ³" --> O["Tráº£ káº¿t quáº£ (Source = GeminiAi, UsedFallback = false)"]
    N -- "KhÃ´ng" --> M
    M --> P["Tráº£ káº¿t quáº£ (Source = LocalFallback, UsedFallback = true, FallbackReason)"]
```

### 4. Lá»›p Chá»‘ng Bá»‹a Äáº·t & Thuáº­t toÃ¡n Local Fallback Äa TÃ­n Hiá»‡u
- **Anti-Hallucination Guardrail (`AiAssistantService.ApplyAntiHallucinationGuardrail`):**
  - Má»i `bookId` AI Ä‘á» xuáº¥t Ä‘á»u Ä‘Æ°á»£c tra cá»©u trÃªn táº­p `eligibleById` (`Dictionary<int, AiBookSnapshot>`).
  - Loáº¡i bá» triá»‡t Ä‘á»ƒ: `bookId` khÃ´ng tá»“n táº¡i, sÃ¡ch Ä‘Ã£ ngá»«ng bÃ¡n (`IsActive == false`), sÃ¡ch háº¿t hÃ ng khi `OnlyInStock == true`, sÃ¡ch Ä‘ang cÃ³ trong giá» hÃ ng (`CartBookIds`), vÃ  `bookId` bá»‹ AI láº·p láº¡i.
  - Äiá»n metadata chÃ­nh xÃ¡c tá»« SQLite (`Isbn`, `Title`, `Author`, `CategoryName`, `UnitPrice`, `StockQuantity`) vÃ  Ä‘áº£m báº£o `Reason` khÃ´ng rá»—ng.
- **Thuáº­t toÃ¡n Local Fallback Äa TÃ­n Hiá»‡u (`ComputeLocalFallbackRecommendations`):**

| TÃ­n hiá»‡u | Nguá»“n dá»¯ liá»‡u | Trá»ng sá»‘ cháº¥m Ä‘iá»ƒm | Ã nghÄ©a nghiá»‡p vá»¥ |
|---|---|---|---|
| **TÃ­n hiá»‡u 1 â€” Co-occurrence** | `SaleOrders` & `SaleOrderItems` | `+50.0 Ã— sá»‘ hÃ³a Ä‘Æ¡n mua kÃ¨m` | Æ¯u tiÃªn cao nháº¥t sÃ¡ch tá»«ng Ä‘Æ°á»£c khÃ¡ch mua cÃ¹ng giá» hÃ ng hiá»‡n táº¡i |
| **TÃ­n hiá»‡u 2 â€” Thá»ƒ loáº¡i / TÃ¡c giáº£** | `Books` & `Categories` | `+25.0` cÃ¹ng `CategoryId`, `+25.0` cÃ¹ng `Author` | Giá»¯ cháº¥t lÆ°á»£ng gá»£i Ã½ tá»‘t ngay cáº£ khi chÆ°a cÃ³ lá»‹ch sá»­ hÃ³a Ä‘Æ¡n |
| **TÃ­n hiá»‡u 3 â€” Nhu cáº§u khÃ¡ch** | `CustomerInterest` (khÃ´ng phÃ¢n biá»‡t hoa thÆ°á»ng) | `+45.0` khá»›p cá»¥m Ä‘áº§y Ä‘á»§ `Title`/`Author`, `+40.0` `CategoryName`; `+8..10` má»—i tá»« khÃ³a | Khá»›p trá»±c tiáº¿p mong muá»‘n khÃ¡ch nÃ³i táº¡i quáº§y (há»— trá»£ tiáº¿ng Viá»‡t, `C#`, `.NET`) |
| **TÃ­n hiá»‡u 4 â€” Äá»™ phá»• biáº¿n** | Tá»•ng `Quantity` Ä‘Ã£ bÃ¡n trÃªn `SaleOrderItems` | `+5.0 + 3.0 Ã— log2(1 + totalSold)` | Xáº¿p háº¡ng sÃ¡ch bÃ¡n cháº¡y lÃªn Ä‘áº§u khi giá» trá»‘ng & chÆ°a nháº­p nhu cáº§u |

### 5. Cáº¥u trÃºc Prompt & Äá»‹nh dáº¡ng JSON Chuáº©n
- **Prompt gá»­i Gemini (`RecommendBooksAsync`):** Bao gá»“m vai trÃ² trá»£ lÃ½ nhÃ  sÃ¡ch, ngá»¯ cáº£nh sÃ¡ch Ä‘ang cÃ³ trong giá» hÃ ng, nhu cáº§u khÃ¡ch hÃ ng (`CustomerInterest`), danh sÃ¡ch á»©ng viÃªn há»£p lá»‡ (`bookId`, `Title`, `Author`, `Category`, `Price`, `Stock`), vÃ  rÃ ng buá»™c chá»‰ chá»n `bookId` trong danh sÃ¡ch.
- **JSON ká»³ vá»ng (há»— trá»£ cáº£ JSON tráº§n vÃ  khá»‘i markdown ```` ```json ... ``` ````):**
  ```json
  {
    "summary": "Gá»£i Ã½ cÃ¡c sÃ¡ch láº­p trÃ¬nh phÃ¹ há»£p nháº¥t cho khÃ¡ch.",
    "recommendations": [
      { "bookId": 2, "reason": "Bá»• sung thá»±c hÃ nh kiáº¿n trÃºc sáº¡ch", "score": 0.96 }
    ]
  }
  ```
- **JSON/Plain-text cho Xu hÆ°á»›ng BÃ¡n hÃ ng (`GetSalesTrendSummaryAsync`):** Cháº¥p nháº­n cáº£ plain text hoáº·c `{ "insight": "..." }` (cÃ³/khÃ´ng bá»c markdown fence).

### 6. Äoáº¡n mÃ£ Minh há»a (Timeout/Cancellation Isolation & Anti-Hallucination Guardrail)
```csharp
// PhÃ¢n biá»‡t rÃµ Caller Cancellation (nÃ©m OperationCanceledException) vs AI Timeout ná»™i bá»™ (chuyá»ƒn LocalFallback)
using var timeoutCts = new CancellationTokenSource(_aiTimeout);
using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
    callerCancellationToken, timeoutCts.Token);
try
{
    var response = await _aiClient!
        .GenerateContentAsync(prompt, linkedCts.Token)
        .ConfigureAwait(false);
    return (true, response, null);
}
catch (OperationCanceledException) when (callerCancellationToken.IsCancellationRequested)
{
    throw; // TÃ´n trá»ng há»§y chá»§ Ä‘á»™ng tá»« caller
}
catch (OperationCanceledException)
{
    return (false, null, $"Háº¿t thá»i gian chá» pháº£n há»“i Gemini AI ({_aiTimeout.TotalSeconds:0.##}s).");
}
```

### 7. TÃ­ch há»£p Giao diá»‡n Desktop WPF MVVM (`src/BookstorePOS.Wpf`)
- **`App.xaml.cs`:** Khá»Ÿi táº¡o mÃ´i trÆ°á»ng á»©ng dá»¥ng qua `AiModuleFactory.CreateForSqliteFromEnvironment(...)` dÃ¹ng chung SQLite DB cá»¥c bá»™.
- **Tab `BÃ¡n hÃ ng POS` (`PosViewModel` + `MainWindow.xaml`):** TÃ­ch há»£p panel **Trá»£ lÃ½ AI gá»£i Ã½ sÃ¡ch táº¡i quáº§y** (Ã´ nháº­p nhu cáº§u khÃ¡ch, nÃºt **Gá»£i Ã½ sÃ¡ch AI** cháº¡y `async/await` khÃ´ng Ä‘Æ¡ giao diá»‡n, badge phÃ¢n biá»‡t `Gemini AI` / `Fallback ná»™i bá»™`, lÃ½ do gá»£i Ã½ vÃ  nÃºt **+ ThÃªm vÃ o giá»** 1 click).
- **Tab `PhÃ¢n tÃ­ch AI & Xu hÆ°á»›ng` (`AiInsightsViewModel` â€” chá»‰ `Admin`):** Bá»™ lá»c khoáº£ng ngÃ y & Top sÃ¡ch (`3/5/10/20`), 3 tháº» KPI (`Tá»•ng hÃ³a Ä‘Æ¡n`, `Tá»•ng sÃ¡ch Ä‘Ã£ bÃ¡n`, `Tá»•ng doanh thu`), khung nháº­n xÃ©t xu hÆ°á»›ng AI/Fallback kÃ¨m nguá»“n dá»¯ liá»‡u, vÃ  báº£ng Top sÃ¡ch bÃ¡n cháº¡y Ä‘á»‘i chiáº¿u tá»“n kho thá»±c táº¿.
- `[CHÃˆN HÃŒNH 4.1: Giao diá»‡n Trá»£ lÃ½ AI Gá»£i Ã½ SÃ¡ch táº¡i Quáº§y POS & PhÃ¢n tÃ­ch Xu hÆ°á»›ng]`

### 8. Káº¿t quáº£ Kiá»ƒm thá»­ Tá»± Ä‘á»™ng cho PhÃ¢n há»‡ AI (`FEAT-05`, Release, `2026-12-18`)
| Bá»™ kiá»ƒm thá»­ | Pháº¡m vi xÃ¡c minh `FEAT-05` | Passed | Failed | Skipped | Total |
|---|---|---:|---:|---:|---:|
| `AiAssistantAcceptanceTests` (`AcceptanceTests`, QA `T-009`) | Validation Factory/Input, RBAC (`Admin`/`Cashier`), lá»c á»©ng viÃªn, Gemini JSON & Markdown fence, Anti-Hallucination Guardrail, Fallback tá»± Ä‘á»™ng (null/unconfigured/HTTP/timeout/malformed/all-hallucinated), tÃ´n trá»ng `CancellationToken`, 4 tÃ­n hiá»‡u Local Fallback, tá»•ng há»£p Xu hÆ°á»›ng BÃ¡n hÃ ng & lá»c ngÃ y | **56** | 0 | 0 | **56** |
| `AiInfrastructureAndParserTests` (`UnitTests`, Dev `T-010`) | `AiResponseParser` (fence/JSON/insight), `EnvFileLoader` (`.env`, Æ°u tiÃªn biáº¿n mÃ´i trÆ°á»ng OS, máº·c Ä‘á»‹nh an toÃ n), `GeminiRestAiClient` (header `x-goog-api-key`, ghÃ©p multi-part, lá»—i HTTP khÃ´ng rÃ² rá»‰ key), `AiModuleFactory.CreateForSqliteFromEnvironment` offline | **20** | 0 | 0 | **20** |
| **Tá»•ng riÃªng `FEAT-05`** | **AI Assistant & Sales Trend** | **76** | **0** | **0** | **76** |
| **ToÃ n bá»™ Solution (`BookstorePOS.sln`)** | **262 Acceptance + 58 Unit (Release, 0 Warning, 0 Error)** | **320** | **0** | **0** | **320** |

## CI/CD Pipeline Setup
- **Tool & Environment:** GitHub Actions (`.github/workflows/ci.yml`), runner `windows-latest`, .NET 8 SDK (`8.0.x` via `actions/setup-dotnet@v4`).
- **Triggers:**
  - `push` to `main`
  - `pull_request` targeting `main`
  - `workflow_dispatch` (manual trigger allowing the PO/team to build and package a release artifact on demand for demo or submission)
- **Pipeline Architecture (Two Dependent Jobs):**
  1. **Job 1 â€” `build-and-test` (Required Check for `main` Branch Protection):**
     - `actions/checkout@v4` â†’ `actions/setup-dotnet@v4` (`8.0.x`).
     - `dotnet restore BookstorePOS.sln`.
     - `dotnet build BookstorePOS.sln --configuration Release --no-restore` (enforces `0 Error(s)` across all 6 projects including `net8.0-windows` WPF).
     - `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal --logger "trx;LogFileName=test-results.trx"` (produces per-project `.trx` reports under `tests/BookstorePOS.AcceptanceTests/TestResults/test-results.trx` and `tests/BookstorePOS.UnitTests/TestResults/test-results.trx` without filename collisions).
     - `actions/upload-artifact@v4` (`if: always()`): uploads `**/TestResults/*.trx` as artifact **`test-results`** (`retention-days: 14`).
  2. **Job 2 â€” `publish-wpf` (`needs: build-and-test`):**
     - Runs **only** after all `391` automated tests in `build-and-test` pass.
     - Executes `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output publish/BookstorePOS-win-x64`.
     - Copies `.env.example` and generates `README-RUN.txt` inside `publish/BookstorePOS-win-x64` (never bundling `.env` or local `*.db` files).
     - `actions/upload-artifact@v4`: uploads `publish/BookstorePOS-win-x64` as artifact **`BookstorePOS-win-x64`** (`retention-days: 14`, `if-no-files-found: error`).
- **Luá»“ng CI/CD Ä‘áº§y Ä‘á»§ (Mermaid):**
  ```mermaid
  flowchart LR
      A["Trigger:\npush / PR -> main\nor workflow_dispatch"] --> B["Job 1: build-and-test\nCheckout & Setup .NET 8 (windows-latest)"]
      B --> C["dotnet restore BookstorePOS.sln"]
      C --> D["dotnet build --configuration Release"]
      D --> E["dotnet test --configuration Release\n--logger trx (391/391 tests)"]
      E -- "if: always()" --> F["Upload Artifact:\ntest-results (*.trx)"]
      E -- "needs: build-and-test (Pass)" --> G["Job 2: publish-wpf\ndotnet publish win-x64 (Release)"]
      G --> H["Bundle .env.example\n+ README-RUN.txt"]
      H --> I["Upload Artifact:\nBookstorePOS-win-x64 (14 days)"]
  ```
- **Tiáº¿n trÃ¬nh XÃ¡c minh Cá»¥c bá»™ & CI:**
  - **Má»‘c khá»Ÿi Ä‘á»™ng (`T-000` / `FEAT-00`, `2026-12-17`):** `SystemHealthChecker` smoke test (`5/5` Unit tests passed, `0 Warning(s)`, `0 Error(s)`), xÃ¡c nháº­n workflow CI cháº¡y xanh tá»« PR `#1`.
  - **Má»‘c hoÃ n thiá»‡n CI/CD (`T-013` / `CICD-01`, `2026-12-22`, Release):**
    - `dotnet restore BookstorePOS.sln`: thÃ nh cÃ´ng (`All projects are up-to-date for restore`).
    - `dotnet build BookstorePOS.sln --configuration Release --no-restore`: **`Build succeeded` â€” `0 Warning(s)`, `0 Error(s)`** (`00:00:35.37`, cáº£ 6 project).
    - `dotnet test BookstorePOS.sln --configuration Release --no-build --logger "trx;LogFileName=test-results.trx"`: **`391/391 Passed`** (`310` `BookstorePOS.AcceptanceTests` trong `19 s` + `81` `BookstorePOS.UnitTests` trong `6 s`; sinh 2 file `test-results.trx`: `487,999 bytes` vÃ  `130,111 bytes`).
    - `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output out/publish-test`: thÃ nh cÃ´ng, táº¡o `BookstorePOS.Wpf.exe` (`151,552 bytes`), tá»•ng gÃ³i `30` file (`7.93 MB`), sau Ä‘Ã³ xÃ³a sáº¡ch thÆ° má»¥c táº¡m `out/` trÆ°á»›c khi commit.
  - `[CHÃˆN HÃŒNH 4.2: áº¢nh chá»¥p GitHub Actions CI Build & Test xanh (build-and-test & publish-wpf)]`

## Deployment Workflow
BookstorePOS is packaged and delivered as a **Windows x64 Desktop Application** (`net8.0-windows`, framework-dependent) directly from GitHub Actions without manual developer machine builds:
1. **Automated Packaging (`publish-wpf` job):**
   - Triggered automatically on every green PR/push to `main` or manually via **Actions â†’ CI/CD Build, Test & Publish â†’ Run workflow (`workflow_dispatch`)**.
   - Produces the downloadable ZIP artifact **`BookstorePOS-win-x64`** containing:
     - `BookstorePOS.Wpf.exe` (`151,552 bytes`) and all compiled `BookstorePOS.*` / EF Core / SQLite runtime libraries (`30` files, `~7.93 MB` uncompressed before docs).
     - `.env.example` (safe configuration template with blank `GEMINI_API_KEY`).
     - `README-RUN.txt` (quick-start and runtime prerequisites guide).
2. **Target Workstation Deployment Steps:**
   - **Prerequisites:** Windows 10/11 (x64) with **.NET 8 Desktop Runtime (x64)** installed.
   - **Install & Launch:** Download `BookstorePOS-win-x64.zip` from GitHub Actions Artifacts, extract to any writable folder, and run `BookstorePOS.Wpf.exe`.
   - **Automatic Local Database Initialization:** On first launch, `CustomerModuleFactory.CreateForSqliteFromEnvironment` invokes `BookstoreDatabaseInitializer` to create/upgrade the 9-table SQLite database at `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` and idempotently seed the default Admin account (`admin` / `Admin@123`).
   - **Optional AI Activation:** To enable live Google Gemini recommendations, copy `.env.example` to `.env` alongside `BookstorePOS.Wpf.exe` and supply `GEMINI_API_KEY`. Without `.env` (or with an empty key), the desktop app operates seamlessly in offline Local Fallback mode.
3. **Repository Hygiene:** `.gitignore` explicitly blocks `out/`, `publish/`, `.env`, `.env.local`, `*.db*`, and `TestResults/`, preventing build outputs, local databases, or API keys from ever entering Git history.
- `[CHÃˆN HÃŒNH 4.3: Artifact BookstorePOS-win-x64 trÃªn GitHub Actions]`

## Collaboration and Automation
- **Branch Strategy & Protection:**
  - `main` is protected and requires passing CI (`build-and-test`) via Pull Request before merging. Direct pushes to `main` are avoided; every feature (`FEAT-00` through `FEAT-06`) and pipeline upgrade (`CICD-01`) lives on its own `feat/*` branch (PR `#1` â†’ `#7` merged cleanly, followed by `feat/CICD-01-publish-artifact`).
- **Makerâ€“Checker Separation of Duties (`AGENTS.md`):**
  - **Master (Architect / PM):** Authors Specs (`docs/specs/`), Domain Contracts/DTOs/Stubs, Task definitions (`docs/tasks/T-xxx.md`), and maintains `docs/BOARD.md` and `docs/report/MAP.md`. Prohibited from writing application logic or tests.
  - **QA (Acceptance Tester):** Reads only Specs, Tasks, and Contracts; writes independent black-box xUnit acceptance tests (`310` tests across `FEAT-01..FEAT-06` in `tests/BookstorePOS.AcceptanceTests/`) without inspecting `src/` implementation code.
  - **Dev (Implementer):** Implements `Application`, `Infrastructure`, `Wpf`, and `81` internal unit tests (`tests/BookstorePOS.UnitTests/`) until all QA acceptance tests pass; strictly prohibited from editing, skipping, or weakening acceptance tests.
  - **Reviewer:** Audits `git diff`, Specs, CI results, and Living Report entries after CI turns green before issuing `APPROVE` or `REQUEST_CHANGES` (with a hard cap of `review_round < 2` before escalation).
- **Traceability & Living Reports:**
  - Every task file (`docs/tasks/T-000.md` through `T-013.md`) records structured per-role execution logs (`Vai`, `Model`, `Má»¥c Ä‘Ã­ch`, `File Ä‘á»•i`, `Káº¿t quáº£ test`, `File bÃ¡o cÃ¡o Ä‘Ã£ sá»­a`).
  - Technical evidence (ERD, Class/Sequence/Flowchart Mermaid diagrams, test matrices, commit tables, and CI YAML) is continuously maintained inside `docs/report/report1..4.md` as part of each PR's definition of done.

## Lessons Learned
1. **Spec-First Makerâ€“Checker Prevents Requirement Drift:** Having QA write `310` acceptance tests strictly against `Domain` contracts before Dev implemented each feature caught edge cases early (e.g., Unicode case-insensitive search, phone normalization across formatting styles, `LowStockThreshold = 0` persistence, and concurrent stock/loyalty races).
2. **Preserve CI Job Identifiers for Branch Protection Compatibility:** When upgrading `.github/workflows/ci.yml` from single-job CI to two-job CI/CD (`build-and-test` â†’ `publish-wpf`), keeping the exact job ID `build-and-test` ensured GitHub Branch Protection rules on `main` continued matching without manual reconfiguration.
3. **Avoid `.trx` Overwrites in Multi-Test-Project Solutions:** Running `dotnet test BookstorePOS.sln --logger "trx;LogFileName=test-results.trx"` without forcing a single shared `--results-directory` lets `AcceptanceTests` and `UnitTests` each emit their own `TestResults/test-results.trx`, which `actions/upload-artifact@v4` collects cleanly via `**/TestResults/*.trx`.
4. **Deterministic Concurrency & Backward-Compatible SQLite Upgrades:** Combining a shared per-database `SemaphoreSlim` (`SqliteWriteLockRegistry`), EF Core `IsolationLevel.Serializable` transactions, conditional SQL `ExecuteUpdateAsync`, and idempotent DDL in `BookstoreDatabaseInitializer` guaranteed zero overselling, zero negative loyalty points, and seamless local DB upgrades from 1 table (`FEAT-01`) to 9 tables (`FEAT-06`).
5. **Decouple External AI for Reliable Offline CI & Safe UX:** Abstracting Gemini behind `IAiTextGenerationClient`, enforcing an Anti-Hallucination Guardrail against live SQLite inventory, and providing a 4-signal Local Fallback allowed `76` AI tests (and all `391` solution tests) to run deterministically on GitHub Actions with zero network flakiness or exposed API keys.

## Appendix

### 1. Log `dotnet build`, `dotnet test` (`391/391`) & `dotnet publish` thá»±c táº¿ (`T-013`, Release, `2026-12-22`)
```text
> dotnet restore BookstorePOS.sln
  Determining projects to restore...
  All projects are up-to-date for restore.

> dotnet build BookstorePOS.sln --configuration Release --no-restore
  BookstorePOS.Domain -> ...\src\BookstorePOS.Domain\bin\Release\net8.0\BookstorePOS.Domain.dll
  BookstorePOS.Application -> ...\src\BookstorePOS.Application\bin\Release\net8.0\BookstorePOS.Application.dll
  BookstorePOS.Infrastructure -> ...\src\BookstorePOS.Infrastructure\bin\Release\net8.0\BookstorePOS.Infrastructure.dll
  BookstorePOS.UnitTests -> ...\tests\BookstorePOS.UnitTests\bin\Release\net8.0\BookstorePOS.UnitTests.dll
  BookstorePOS.AcceptanceTests -> ...\tests\BookstorePOS.AcceptanceTests\bin\Release\net8.0\BookstorePOS.AcceptanceTests.dll
  BookstorePOS.Wpf -> ...\src\BookstorePOS.Wpf\bin\Release\net8.0-windows\BookstorePOS.Wpf.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)
Time Elapsed 00:00:35.37

> dotnet test BookstorePOS.sln --configuration Release --no-build --logger "trx;LogFileName=test-results.trx"
Results File: ...\tests\BookstorePOS.UnitTests\TestResults\test-results.trx
Passed!  - Failed:     0, Passed:    81, Skipped:     0, Total:    81, Duration: 6 s - BookstorePOS.UnitTests.dll (net8.0)

Results File: ...\tests\BookstorePOS.AcceptanceTests\TestResults\test-results.trx
Passed!  - Failed:     0, Passed:   310, Skipped:     0, Total:   310, Duration: 19 s - BookstorePOS.AcceptanceTests.dll (net8.0)

Total: 391/391 Passed (0 Failed, 0 Skipped)

> dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output out/publish-test
  BookstorePOS.Wpf -> ...\out\publish-test\
Published EXE: ...\out\publish-test\BookstorePOS.Wpf.exe (151552 bytes)
Total files: 30, Total size: 7.93 MB
```

### 2. Cáº¥u hÃ¬nh GitHub Actions CI/CD hoÃ n chá»‰nh (`.github/workflows/ci.yml`)
```yaml
name: CI/CD Build, Test & Publish

on:
  push:
    branches: [ main ]
  pull_request:
    branches: [ main ]
  workflow_dispatch:

jobs:
  build-and-test:
    runs-on: windows-latest

    steps:
      - name: Checkout repository
        uses: actions/checkout@v4

      - name: Setup .NET 8 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.0.x'

      - name: Restore dependencies
        run: dotnet restore BookstorePOS.sln

      - name: Build solution (Release)
        run: dotnet build BookstorePOS.sln --configuration Release --no-restore

      - name: Run automated tests
        run: dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal --logger "trx;LogFileName=test-results.trx"

      - name: Upload test results
        if: always()
        uses: actions/upload-artifact@v4
        with:
          name: test-results
          path: '**/TestResults/*.trx'
          retention-days: 14
          if-no-files-found: warn

  publish-wpf:
    needs: build-and-test
    runs-on: windows-latest

    steps:
      - name: Checkout repository
        uses: actions/checkout@v4

      - name: Setup .NET 8 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.0.x'

      - name: Publish WPF Desktop App (win-x64)
        run: dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output publish/BookstorePOS-win-x64

      - name: Bundle environment template and run instructions
        shell: pwsh
        run: |
          Copy-Item -Path ".env.example" -Destination "publish/BookstorePOS-win-x64/.env.example" -Force
          @"
          BookstorePOS â€” Windows Desktop Release Package (win-x64, Framework-Dependent)
          ============================================================================

          1. Prerequisites
             - Windows 10/11 (x64)
             - .NET 8 Desktop Runtime (x64): https://dotnet.microsoft.com/en-us/download/dotnet/8.0

          2. Quick Start
             - Extract the ZIP archive and run BookstorePOS.Wpf.exe.
             - Default Admin account (seeded automatically on first launch):
                 Username: admin
                 Password: Admin@123
             - Local SQLite database location:
                 %LOCALAPPDATA%\BookstorePOS\bookstore_pos.db

          3. Optional Gemini AI Configuration (FEAT-05)
             - Copy .env.example to .env in this folder and set GEMINI_API_KEY.
             - Leave GEMINI_API_KEY empty (or omit .env) to run in offline Local Fallback mode.
             - Never commit or share your real .env file.
          "@ | Set-Content -Path "publish/BookstorePOS-win-x64/README-RUN.txt" -Encoding UTF8

      - name: Upload BookstorePOS-win-x64 artifact
        uses: actions/upload-artifact@v4
        with:
          name: BookstorePOS-win-x64
          path: publish/BookstorePOS-win-x64
          retention-days: 14
          if-no-files-found: error
```
