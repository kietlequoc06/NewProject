# Report 4: AI + CI/CD + Testing Report (Integration Phase)

## AI Feature Integration

### 1. Tổng quan Kiến trúc AI (`FEAT-05`)
Hệ thống **BookstorePOS** tích hợp hai tính năng AI thực tế chạy bất đồng bộ (`async/await`, `CancellationToken`, không khóa UI thread WPF) thông qua hợp đồng `IAiAssistantService` và điểm khởi tạo `AiModuleFactory`:
1. **Trợ lý AI Gợi ý Sách tại Quầy (`RecommendBooksAsync` — `Admin` & `Cashier`):**
   - Nhận ngữ cảnh giỏ hàng hiện tại (`CartBookIds`), nhu cầu khách hàng (`CustomerInterest`), giới hạn `MaxResults` (`1..20`), và tùy chọn `OnlyInStock`.
   - Lọc tập sách ứng viên hợp lệ trong SQLite (`IsActive == true`, chưa nằm trong giỏ, còn tồn kho nếu `OnlyInStock == true`). Nếu không còn ứng viên nào, trả rỗng ngay mà không tiêu tốn lời gọi API.
   - Gọi **Google Gemini REST API** (`GeminiRestAiClient : IAiTextGenerationClient`) tại endpoint `https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent` với header bảo mật `x-goog-api-key`.
   - Bảo vệ đầu ra bằng **Lớp Chống Bịa Đặt (Anti-Hallucination Guardrail)** và tự động chuyển mượt sang **Thuật toán Local Fallback đa tín hiệu** khi offline, thiếu `GEMINI_API_KEY`, lỗi mạng/HTTP, timeout vượt `AI_TIMEOUT_SECONDS`, hoặc phản hồi JSON hỏng/chứa toàn mã sách bịa.
2. **Phân tích Xu hướng Bán hàng Thông minh (`GetSalesTrendSummaryAsync` — `Admin` only):**
   - Tính toán **chính xác tuyệt đối 100% từ SQLite** (`SaleOrders`, `SaleOrderItems`, `Books`): `TotalOrders`, `TotalBooksSold`, `TotalRevenue` (tổng `TotalAmount` sau chiết khấu), và `TopSellingBooks` (gom theo `BookId`, sắp xếp `QuantitySold` giảm dần → `Revenue` giảm dần → `BookId` tăng dần, kèm `CurrentStock` thực tế).
   - Gửi bộ số liệu thật đã tổng hợp cho Gemini AI để sinh đoạn nhận xét xu hướng và gợi ý nhập kho (hoặc tự động sinh nhận xét cục bộ có cấu trúc khi offline), đảm bảo **AI không bao giờ có thể bịa số liệu tài chính**.

### 2. Bảo mật Cấu hình & Tách biệt Kiểm thử
- **Không hardcode API key:** `EnvFileLoader` (`src/BookstorePOS.Infrastructure/Ai/EnvFileLoader.cs`) đọc `GEMINI_API_KEY`, `GEMINI_MODEL` (mặc định `gemini-2.5-flash`), và `AI_TIMEOUT_SECONDS` (mặc định `15` giây) từ biến môi trường hệ thống trước, sau đó mới đọc bổ sung từ file `.env` cục bộ (nếu có, không bao giờ ghi đè biến môi trường hệ thống và `.env` bị chặn bởi `.gitignore`).
- **Không rò rỉ khóa bí mật:** `GeminiRestAiClient` truyền API key qua HTTP header `x-goog-api-key` (không gắn lên URL query string) và không bao gồm key trong thông điệp ngoại lệ.
- **Khả năng kiểm thử xác định (Deterministic Testing):** Tách `IAiTextGenerationClient` cho phép kiểm thử nghiệm thu (`AiModuleFactory.CreateForSqlite`) tiêm fake client để mô phỏng đầy đủ các kịch bản Gemini hợp lệ, markdown-wrapped JSON, hallucination, lỗi HTTP, timeout và caller cancellation mà không phụ thuộc mạng hay lộ key trên CI.

### 3. Sơ đồ Luồng xử lý AI, Guardrail & Local Fallback (Mermaid)
```mermaid
flowchart TD
    A["Yêu cầu gợi ý (CartBookIds, CustomerInterest, MaxResults)"] --> B{"Kiểm tra Auth & Input (1..20)"}
    B -- "Không hợp lệ" --> C["OperationResult.Fail"]
    B -- "Hợp lệ" --> D["Lọc ứng viên hợp lệ trong SQLite\n(IsActive, không ở giỏ, OnlyInStock)"]
    D --> E{"Có ứng viên > 0?"}
    E -- "Không" --> F["Trả danh sách rỗng\n(Không gọi AI API)"]
    E -- "Có" --> G{"aiClient != null và IsConfigured?"}
    G -- "Không" --> M["Local Fallback đa tín hiệu\n(Co-occurrence + Thể loại/Tác giả + Từ khóa + Bán chạy)"]
    G -- "Có" --> H["Gửi Prompt + Danh sách ứng viên tới Gemini REST API\n(Linked CancellationTokenSource với aiTimeout)"]
    H --> I{"Caller hủy token?"}
    I -- "Có" --> J["Ném OperationCanceledException"]
    I -- "Không, lỗi/timeout" --> M
    H -- "Thành công" --> K["AiResponseParser bóc markdown fence & parse JSON"]
    K -- "JSON rỗng/lỗi" --> M
    K -- "Hợp lệ" --> L["Anti-Hallucination Guardrail\nLoại bookId bịa / ngừng bán / hết hàng / trong giỏ / trùng lặp\nGắn metadata thật từ SQLite"]
    L --> N{"Còn >= 1 sách hợp lệ?"}
    N -- "Có" --> O["Trả kết quả (Source = GeminiAi, UsedFallback = false)"]
    N -- "Không" --> M
    M --> P["Trả kết quả (Source = LocalFallback, UsedFallback = true, FallbackReason)"]
```

### 4. Lớp Chống Bịa Đặt & Thuật toán Local Fallback Đa Tín Hiệu
- **Anti-Hallucination Guardrail (`AiAssistantService.ApplyAntiHallucinationGuardrail`):**
  - Mọi `bookId` AI đề xuất đều được tra cứu trên tập `eligibleById` (`Dictionary<int, AiBookSnapshot>`).
  - Loại bỏ triệt để: `bookId` không tồn tại, sách đã ngừng bán (`IsActive == false`), sách hết hàng khi `OnlyInStock == true`, sách đang có trong giỏ hàng (`CartBookIds`), và `bookId` bị AI lặp lại.
  - Điền metadata chính xác từ SQLite (`Isbn`, `Title`, `Author`, `CategoryName`, `UnitPrice`, `StockQuantity`) và đảm bảo `Reason` không rỗng.
- **Thuật toán Local Fallback Đa Tín Hiệu (`ComputeLocalFallbackRecommendations`):**

| Tín hiệu | Nguồn dữ liệu | Trọng số chấm điểm | Ý nghĩa nghiệp vụ |
|---|---|---|---|
| **Tín hiệu 1 — Co-occurrence** | `SaleOrders` & `SaleOrderItems` | `+50.0 × số hóa đơn mua kèm` | Ưu tiên cao nhất sách từng được khách mua cùng giỏ hàng hiện tại |
| **Tín hiệu 2 — Thể loại / Tác giả** | `Books` & `Categories` | `+25.0` cùng `CategoryId`, `+25.0` cùng `Author` | Giữ chất lượng gợi ý tốt ngay cả khi chưa có lịch sử hóa đơn |
| **Tín hiệu 3 — Nhu cầu khách** | `CustomerInterest` (không phân biệt hoa thường) | `+45.0` khớp cụm đầy đủ `Title`/`Author`, `+40.0` `CategoryName`; `+8..10` mỗi từ khóa | Khớp trực tiếp mong muốn khách nói tại quầy (hỗ trợ tiếng Việt, `C#`, `.NET`) |
| **Tín hiệu 4 — Độ phổ biến** | Tổng `Quantity` đã bán trên `SaleOrderItems` | `+5.0 + 3.0 × log2(1 + totalSold)` | Xếp hạng sách bán chạy lên đầu khi giỏ trống & chưa nhập nhu cầu |

### 5. Cấu trúc Prompt & Định dạng JSON Chuẩn
- **Prompt gửi Gemini (`RecommendBooksAsync`):** Bao gồm vai trò trợ lý nhà sách, ngữ cảnh sách đang có trong giỏ hàng, nhu cầu khách hàng (`CustomerInterest`), danh sách ứng viên hợp lệ (`bookId`, `Title`, `Author`, `Category`, `Price`, `Stock`), và ràng buộc chỉ chọn `bookId` trong danh sách.
- **JSON kỳ vọng (hỗ trợ cả JSON trần và khối markdown ```` ```json ... ``` ````):**
  ```json
  {
    "summary": "Gợi ý các sách lập trình phù hợp nhất cho khách.",
    "recommendations": [
      { "bookId": 2, "reason": "Bổ sung thực hành kiến trúc sạch", "score": 0.96 }
    ]
  }
  ```
- **JSON/Plain-text cho Xu hướng Bán hàng (`GetSalesTrendSummaryAsync`):** Chấp nhận cả plain text hoặc `{ "insight": "..." }` (có/không bọc markdown fence).

### 6. Đoạn mã Minh họa (Timeout/Cancellation Isolation & Anti-Hallucination Guardrail)
```csharp
// Phân biệt rõ Caller Cancellation (ném OperationCanceledException) vs AI Timeout nội bộ (chuyển LocalFallback)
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
    throw; // Tôn trọng hủy chủ động từ caller
}
catch (OperationCanceledException)
{
    return (false, null, $"Hết thời gian chờ phản hồi Gemini AI ({_aiTimeout.TotalSeconds:0.##}s).");
}
```

### 7. Tích hợp Giao diện Desktop WPF MVVM (`src/BookstorePOS.Wpf`)
- **`App.xaml.cs`:** Khởi tạo môi trường ứng dụng qua `AiModuleFactory.CreateForSqliteFromEnvironment(...)` dùng chung SQLite DB cục bộ.
- **Tab `Bán hàng POS` (`PosViewModel` + `MainWindow.xaml`):** Tích hợp panel **Trợ lý AI gợi ý sách tại quầy** (ô nhập nhu cầu khách, nút **Gợi ý sách AI** chạy `async/await` không đơ giao diện, badge phân biệt `Gemini AI` / `Fallback nội bộ`, lý do gợi ý và nút **+ Thêm vào giỏ** 1 click).
- **Tab `Phân tích AI & Xu hướng` (`AiInsightsViewModel` — chỉ `Admin`):** Bộ lọc khoảng ngày & Top sách (`3/5/10/20`), 3 thẻ KPI (`Tổng hóa đơn`, `Tổng sách đã bán`, `Tổng doanh thu`), khung nhận xét xu hướng AI/Fallback kèm nguồn dữ liệu, và bảng Top sách bán chạy đối chiếu tồn kho thực tế.
- `[CHÈN HÌNH 4.1: Giao diện Trợ lý AI Gợi ý Sách tại Quầy POS & Phân tích Xu hướng]`

### 8. Kết quả Kiểm thử Tự động cho Phân hệ AI (`FEAT-05`, Release, `2026-12-18`)
| Bộ kiểm thử | Phạm vi xác minh `FEAT-05` | Passed | Failed | Skipped | Total |
|---|---|---:|---:|---:|---:|
| `AiAssistantAcceptanceTests` (`AcceptanceTests`, QA `T-009`) | Validation Factory/Input, RBAC (`Admin`/`Cashier`), lọc ứng viên, Gemini JSON & Markdown fence, Anti-Hallucination Guardrail, Fallback tự động (null/unconfigured/HTTP/timeout/malformed/all-hallucinated), tôn trọng `CancellationToken`, 4 tín hiệu Local Fallback, tổng hợp Xu hướng Bán hàng & lọc ngày | **56** | 0 | 0 | **56** |
| `AiInfrastructureAndParserTests` (`UnitTests`, Dev `T-010`) | `AiResponseParser` (fence/JSON/insight), `EnvFileLoader` (`.env`, ưu tiên biến môi trường OS, mặc định an toàn), `GeminiRestAiClient` (header `x-goog-api-key`, ghép multi-part, lỗi HTTP không rò rỉ key), `AiModuleFactory.CreateForSqliteFromEnvironment` offline | **20** | 0 | 0 | **20** |
| **Tổng riêng `FEAT-05`** | **AI Assistant & Sales Trend** | **76** | **0** | **0** | **76** |
| **Toàn bộ Solution (`BookstorePOS.sln`)** | **262 Acceptance + 58 Unit (Release, 0 Warning, 0 Error)** | **320** | **0** | **0** | **320** |

## CI/CD Pipeline Setup
- **Tool & Environment:** GitHub Actions (`.github/workflows/ci.yml`), runner `windows-latest`, .NET 8 SDK (`8.0.x` via `actions/setup-dotnet@v4`).
- **Triggers:**
  - `push` to `main`
  - `pull_request` targeting `main`
  - `workflow_dispatch` (manual trigger allowing the PO/team to build and package a release artifact on demand for demo or submission)
- **Pipeline Architecture (Two Dependent Jobs):**
  1. **Job 1 — `build-and-test` (Required Check for `main` Branch Protection):**
     - `actions/checkout@v4` → `actions/setup-dotnet@v4` (`8.0.x`).
     - `dotnet restore BookstorePOS.sln`.
     - `dotnet build BookstorePOS.sln --configuration Release --no-restore` (enforces `0 Error(s)` across all 6 projects including `net8.0-windows` WPF).
     - `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal --logger "trx;LogFileName=test-results.trx"` (produces per-project `.trx` reports under `tests/BookstorePOS.AcceptanceTests/TestResults/test-results.trx` and `tests/BookstorePOS.UnitTests/TestResults/test-results.trx` without filename collisions).
     - `actions/upload-artifact@v4` (`if: always()`): uploads `**/TestResults/*.trx` as artifact **`test-results`** (`retention-days: 14`).
  2. **Job 2 — `publish-wpf` (`needs: build-and-test`):**
     - Runs **only** after all `391` automated tests in `build-and-test` pass.
     - Executes `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output publish/BookstorePOS-win-x64`.
     - Copies `.env.example` and generates `README-RUN.txt` inside `publish/BookstorePOS-win-x64` (never bundling `.env` or local `*.db` files).
     - `actions/upload-artifact@v4`: uploads `publish/BookstorePOS-win-x64` as artifact **`BookstorePOS-win-x64`** (`retention-days: 14`, `if-no-files-found: error`).
- **Luồng CI/CD đầy đủ (Mermaid):**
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
- **Tiến trình Xác minh Cục bộ & CI:**
  - **Mốc khởi động (`T-000` / `FEAT-00`, `2026-12-17`):** `SystemHealthChecker` smoke test (`5/5` Unit tests passed, `0 Warning(s)`, `0 Error(s)`), xác nhận workflow CI chạy xanh từ PR `#1`.
  - **Mốc hoàn thiện CI/CD (`T-013` / `CICD-01`, `2026-12-22`, Release):**
    - `dotnet restore BookstorePOS.sln`: thành công (`All projects are up-to-date for restore`).
    - `dotnet build BookstorePOS.sln --configuration Release --no-restore`: **`Build succeeded` — `0 Warning(s)`, `0 Error(s)`** (`00:00:35.37`, cả 6 project).
    - `dotnet test BookstorePOS.sln --configuration Release --no-build --logger "trx;LogFileName=test-results.trx"`: **`391/391 Passed`** (`310` `BookstorePOS.AcceptanceTests` trong `19 s` + `81` `BookstorePOS.UnitTests` trong `6 s`; sinh 2 file `test-results.trx`: `487,999 bytes` và `130,111 bytes`).
    - `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output out/publish-test`: thành công, tạo `BookstorePOS.Wpf.exe` (`151,552 bytes`), tổng gói `30` file (`7.93 MB`), sau đó xóa sạch thư mục tạm `out/` trước khi commit.
  - `[CHÈN HÌNH 4.2: Ảnh chụp GitHub Actions CI Build & Test xanh (build-and-test & publish-wpf)]`

## Deployment Workflow
BookstorePOS is packaged and delivered as a **Windows x64 Desktop Application** (`net8.0-windows`, framework-dependent) directly from GitHub Actions without manual developer machine builds:
1. **Automated Packaging (`publish-wpf` job):**
   - Triggered automatically on every green PR/push to `main` or manually via **Actions → CI/CD Build, Test & Publish → Run workflow (`workflow_dispatch`)**.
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
- `[CHÈN HÌNH 4.3: Artifact BookstorePOS-win-x64 trên GitHub Actions]`

## Collaboration and Automation
- **Branch Strategy & Protection:**
  - `main` is protected and requires passing CI (`build-and-test`) via Pull Request before merging. Direct pushes to `main` are avoided; every feature (`FEAT-00` through `FEAT-06`) and pipeline upgrade (`CICD-01`) lives on its own `feat/*` branch (PR `#1` → `#7` merged cleanly, followed by `feat/CICD-01-publish-artifact`).
- **Maker–Checker Separation of Duties (`AGENTS.md`):**
  - **Master (Architect / PM):** Authors Specs (`docs/specs/`), Domain Contracts/DTOs/Stubs, Task definitions (`docs/tasks/T-xxx.md`), and maintains `docs/BOARD.md` and `docs/report/MAP.md`. Prohibited from writing application logic or tests.
  - **QA (Acceptance Tester):** Reads only Specs, Tasks, and Contracts; writes independent black-box xUnit acceptance tests (`310` tests across `FEAT-01..FEAT-06` in `tests/BookstorePOS.AcceptanceTests/`) without inspecting `src/` implementation code.
  - **Dev (Implementer):** Implements `Application`, `Infrastructure`, `Wpf`, and `81` internal unit tests (`tests/BookstorePOS.UnitTests/`) until all QA acceptance tests pass; strictly prohibited from editing, skipping, or weakening acceptance tests.
  - **Reviewer:** Audits `git diff`, Specs, CI results, and Living Report entries after CI turns green before issuing `APPROVE` or `REQUEST_CHANGES` (with a hard cap of `review_round < 2` before escalation).
- **Traceability & Living Reports:**
  - Every task file (`docs/tasks/T-000.md` through `T-013.md`) records structured per-role execution logs (`Vai`, `Model`, `Mục đích`, `File đổi`, `Kết quả test`, `File báo cáo đã sửa`).
  - Technical evidence (ERD, Class/Sequence/Flowchart Mermaid diagrams, test matrices, commit tables, and CI YAML) is continuously maintained inside `docs/report/report1..4.md` as part of each PR's definition of done.

## Lessons Learned
1. **Spec-First Maker–Checker Prevents Requirement Drift:** Having QA write `310` acceptance tests strictly against `Domain` contracts before Dev implemented each feature caught edge cases early (e.g., Unicode case-insensitive search, phone normalization across formatting styles, `LowStockThreshold = 0` persistence, and concurrent stock/loyalty races).
2. **Preserve CI Job Identifiers for Branch Protection Compatibility:** When upgrading `.github/workflows/ci.yml` from single-job CI to two-job CI/CD (`build-and-test` → `publish-wpf`), keeping the exact job ID `build-and-test` ensured GitHub Branch Protection rules on `main` continued matching without manual reconfiguration.
3. **Avoid `.trx` Overwrites in Multi-Test-Project Solutions:** Running `dotnet test BookstorePOS.sln --logger "trx;LogFileName=test-results.trx"` without forcing a single shared `--results-directory` lets `AcceptanceTests` and `UnitTests` each emit their own `TestResults/test-results.trx`, which `actions/upload-artifact@v4` collects cleanly via `**/TestResults/*.trx`.
4. **Deterministic Concurrency & Backward-Compatible SQLite Upgrades:** Combining a shared per-database `SemaphoreSlim` (`SqliteWriteLockRegistry`), EF Core `IsolationLevel.Serializable` transactions, conditional SQL `ExecuteUpdateAsync`, and idempotent DDL in `BookstoreDatabaseInitializer` guaranteed zero overselling, zero negative loyalty points, and seamless local DB upgrades from 1 table (`FEAT-01`) to 9 tables (`FEAT-06`).
5. **Decouple External AI for Reliable Offline CI & Safe UX:** Abstracting Gemini behind `IAiTextGenerationClient`, enforcing an Anti-Hallucination Guardrail against live SQLite inventory, and providing a 4-signal Local Fallback allowed `76` AI tests (and all `391` solution tests) to run deterministically on GitHub Actions with zero network flakiness or exposed API keys.

## Appendix

### 1. Log `dotnet build`, `dotnet test` (`391/391`) & `dotnet publish` thực tế (`T-013`, Release, `2026-12-22`)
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

### 2. Cấu hình GitHub Actions CI/CD hoàn chỉnh (`.github/workflows/ci.yml`)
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
          BookstorePOS — Windows Desktop Release Package (win-x64, Framework-Dependent)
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
