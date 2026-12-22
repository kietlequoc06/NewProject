# Report 1: Project Proposal Report (Initiation Phase)

## Project Title
**Bookstore Counter POS & Management System (Desktop Application)**

## Team Members and Roles
> Update the 5 `[TODO: MSSV]` cells with actual student IDs before exporting `Report 1_Project_Proposal.docx`.

| No. | Student ID | Student Name | Role |
|---|---|---|---|
| 1 | `[TODO: MSSV]` | Lê Quốc Kiệt | Team Leader / System Architecture, CI/CD & Integration |
| 2 | `[TODO: MSSV]` | Lê Thanh Nhiều | Developer — Core POS Sales & Inventory Management |
| 3 | `[TODO: MSSV]` | Nguyễn Văn Phước Hậu | Developer — EF Core Database, Catalog & Auth/RBAC |
| 4 | `[TODO: MSSV]` | Cu Tí | Developer — WPF MVVM UI, Customer Loyalty & Reporting |
| 5 | `[TODO: MSSV]` | Cu Tèo | Developer — AI Feature Integration & Automated Testing (xUnit) |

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
5. **Four Milestone Reports:** Completed Reports 1–4 documenting proposal, analysis/design (UML, ERD, UI flow, CI/CD plan), core development, and AI + CI/CD + testing.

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
- **Architecture:** Clean/Layered Architecture (`Domain` ← `Application` ← `Infrastructure` ← `Wpf`) with MVVM on the WPF UI layer.
- **Data Access:** Entity Framework Core 8 + SQLite (`Microsoft.EntityFrameworkCore.Sqlite` `8.0.11`) with ACID `Serializable` transactions and unique/FK constraints.
- **Security:** Salted PBKDF2-HMAC-SHA256 password hashing (`100,000` iterations, constant-time comparison); zero hardcoded secrets or API keys (`.env` / environment variables only).
- **Multithreading & Async:** `async/await` across DB and HTTP calls, `PeriodicTimer` + `CancellationToken` background low-stock polling, and `Dispatcher.InvokeAsync` UI marshalling.

## Initial Implementation Plan
| Phase | Target Date `[CẦN KIỂM TRA]` | Milestone | Key Activities & Responsibilities |
|---|---|---|---|
| **Week 1 — Initiation** | `2026-12-24` | **Report 1** (Proposal) | Repository setup, `.NET 8` solution scaffolding, GitHub Actions CI smoke test (`T-000`), finalize Proposal Report 1 (All members; Lead: Lê Quốc Kiệt). |
| **Week 2 — Analysis & Design** | `2026-12-31` | **Report 2** (Analysis & Design) | Define UML diagrams (Use Case, Class, Sequence), ERD & schema, UI flows, CI/CD plan, and feature Contracts (`FEAT-01..03`) (All members). |
| **Week 3 — Core Development** | `2027-01-07` | **Report 3** (Core Features) | Implement & test `FEAT-01` (Auth/Staff), `FEAT-02` (Catalog), `FEAT-03` (POS Transactions), `FEAT-04` (Inventory & Multithreading), and `FEAT-06` (Customer Loyalty) with WPF MVVM UI. |
| **Week 4 — Integration & Packaging** | `2027-01-14` | **Report 4** (AI + CI/CD + Testing) | Implement `FEAT-05` (Gemini AI + Anti-Hallucination + Local Fallback), upgrade CI/CD to publish `BookstorePOS-win-x64` artifact (`CICD-01`), complete full regression testing & final report export. |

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
- Microsoft Learn — *.NET 8 & Windows Presentation Foundation (WPF) Documentation*: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/
- Microsoft Learn — *Entity Framework Core 8 & SQLite Database Provider*: https://learn.microsoft.com/en-us/ef/core/
- xUnit.net — *Unit & Acceptance Testing Framework for .NET*: https://xunit.net/
- GitHub Docs — *GitHub Actions Workflows & Artifacts*: https://docs.github.com/en/actions
- Google AI for Developers — *Gemini API REST Reference*: https://ai.google.dev/api
- Project GitHub Repository: https://github.com/kietlequoc06/NewProject
