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
- **Tool:** GitHub Actions (`.github/workflows/ci.yml`), runner `windows-latest`, .NET 8 SDK (`8.0.x`).
- **Triggers:** `push` và `pull_request` vào nhánh `main`.
- **Steps:** Checkout (`actions/checkout@v4`) → Setup .NET 8 (`actions/setup-dotnet@v4`) → `dotnet restore BookstorePOS.sln` → `dotnet build BookstorePOS.sln --configuration Release --no-restore` → `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal`.
- **Luồng CI (Mermaid):**
  ```mermaid
  flowchart LR
      A["Trigger: push / PR -> main"] --> B["Checkout & Setup .NET 8"]
      B --> C["dotnet restore"]
      C --> D["dotnet build (Release)"]
      D --> E["dotnet test (Release)"]
  ```
- **Xác minh Smoke Test đầu tiên (`T-000` / `FEAT-00`, nhánh `feat/FEAT-00-smoke-test`):**
  - **Dịch vụ mẫu:** `ISystemHealthChecker` / `SystemHealthChecker.Check(string storeName)` trả về `SystemHealthStatus(true, trimmedName, "Bookstore POS ready")` hoặc ném `ArgumentException` (`ParamName = "storeName"`) khi đầu vào `null`/rỗng/chỉ khoảng trắng.
  - **Kết quả chạy cục bộ (`.NET 8.0.13`, Release, `2026-12-17`):**
    - `dotnet restore BookstorePOS.sln`: thành công (các project đã up-to-date).
    - `dotnet build BookstorePOS.sln --configuration Release --no-restore`: `Build succeeded` — `0 Warning(s)`, `0 Error(s)`, thời gian `4.68s` (build thành công cả 6 project: `Domain`, `Infrastructure`, `Application`, `Wpf`, `AcceptanceTests`, `UnitTests`).
    - `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal`: `Test Run Successful` — `Total tests: 5`, `Passed: 5`, `Failed: 0`, `Skipped: 0`, thời gian chạy test `1.1034s` (tổng VSTest `2.60s`). (`BookstorePOS.AcceptanceTests` hiện chưa có test vì `T-000` thuộc `track: fast`.)
  - `[TODO: Cập nhật kết quả chạy GitHub Actions thực tế sau khi mở PR cho feat/FEAT-00-smoke-test và bổ sung bước publish ở Tuần 4]`
  - `[CHÈN HÌNH 4.2: Ảnh chụp GitHub Actions CI Build & Test xanh trên PR feat/FEAT-00-smoke-test]`

## Deployment Workflow
`[TODO: Quy trình đóng gói Desktop App bằng dotnet publish và Artifact GitHub Actions]`

## Collaboration and Automation
`[TODO: Quy trình nhánh feat/*, Branch Protection trên main, Maker-Checker QA/Dev/Reviewer]`

## Lessons Learned
`[TODO]`

## Appendix

### Log `dotnet test` thực tế (`T-000` — Smoke Test, Release, `2026-12-17`)
```text
xUnit.net VSTest Adapter v3.1.4+50e68bbb8b (64-bit .NET 8.0.13)
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_StoreNameWithLeadingAndTrailingWhitespace_ReturnsTrimmedStoreName [244 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_NullOrWhitespaceStoreName_ThrowsArgumentException(invalidStoreName: null) [< 1 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_NullOrWhitespaceStoreName_ThrowsArgumentException(invalidStoreName: "") [< 1 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_NullOrWhitespaceStoreName_ThrowsArgumentException(invalidStoreName: "   ") [< 1 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_ValidStoreName_ReturnsHealthyStatus [< 1 ms]

Test Run Successful.
Total tests: 5
     Passed: 5
 Total time: 1.1034 Seconds
```

### Cấu hình GitHub Actions CI (`.github/workflows/ci.yml`)
```yaml
name: CI Build & Test

on:
  push:
    branches: [ main ]
  pull_request:
    branches: [ main ]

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
        run: dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal
```
`[TODO: Bổ sung log test các pha nghiệp vụ tiếp theo và cấu hình bước publish khi hoàn thiện]`
