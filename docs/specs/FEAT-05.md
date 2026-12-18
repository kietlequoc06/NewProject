# SPEC: FEAT-05 — Trợ lý AI Gợi ý Sách tại Quầy & Phân tích Xu hướng Bán hàng (Gemini API + Local Fallback)

## 1. Mục tiêu & Gắn Rubric
- Tích hợp tính năng AI thực tế vào ứng dụng Desktop POS nhà sách theo đúng yêu cầu **Report 4 (20% trọng số Rubric AI)**:
  1. **Gợi ý sách tại quầy (`RecommendBooksAsync`):** Dựa trên các sách đang trong giỏ hàng (`CartBookIds`) và/hoặc nhu cầu khách hàng (`CustomerInterest`), gọi **Gemini API** (qua `IAiTextGenerationClient`, đọc `GEMINI_API_KEY`/`GEMINI_MODEL`/`AI_TIMEOUT_SECONDS` từ biến môi trường / `.env`, KHÔNG hardcode key) kèm **lớp chống bịa đặt (Anti-Hallucination Guardrail)** chỉ chấp nhận sách có thật & đủ điều kiện trong kho, và **tự động chuyển sang Fallback nội bộ (`LocalFallback`)** dựa trên đồng xuất hiện lịch sử hóa đơn (`SaleOrders`), cùng thể loại/tác giả, từ khóa và độ bán chạy khi offline, thiếu API key, lỗi mạng, timeout hoặc AI trả dữ liệu hỏng.
  2. **Tóm tắt xu hướng bán hàng thông minh cho Quản lý (`GetSalesTrendSummaryAsync`):** Tính chính xác tuyệt đối doanh thu, tổng hóa đơn, tổng sách bán và Top sách bán chạy từ dữ liệu `SaleOrders`/`SaleOrderItems` trong SQLite, sau đó dùng AI sinh đoạn nhận xét xu hướng (hoặc fallback cục bộ có cấu trúc khi offline) mà **không bao giờ để AI bịa số liệu**.
- **Gắn Rubric:** AI Feature Integration **20%** + Multithreading/Async (`async/await`, `CancellationToken`, không khóa UI WPF) + Report 4 (`AI Feature Integration`, `Appendix`).

## 2. Danh sách File Contract (QA ĐƯỢC PHÉP đọc — CẤM đọc các file cài đặt khác trong `src/`)
- `src/BookstorePOS.Domain/Enums/UserRole.cs`
- `src/BookstorePOS.Domain/Enums/PaymentMethod.cs`
- `src/BookstorePOS.Domain/Enums/RecommendationSource.cs`
- `src/BookstorePOS.Domain/Contracts/Common/OperationResult.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/AuthDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IAuthService.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IStaffService.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/CatalogDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/ICategoryService.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/IBookService.cs`
- `src/BookstorePOS.Domain/Contracts/Pos/PosDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Pos/IPosOrderService.cs`
- `src/BookstorePOS.Domain/Contracts/Inventory/InventoryDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Inventory/IInventoryService.cs`
- `src/BookstorePOS.Domain/Contracts/Inventory/ILowStockMonitor.cs`
- `src/BookstorePOS.Domain/Contracts/Ai/AiDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Ai/IAiTextGenerationClient.cs`
- `src/BookstorePOS.Domain/Contracts/Ai/IAiAssistantService.cs`
- `src/BookstorePOS.Domain/Contracts/Ai/IBookstoreAiEnvironment.cs`
- `src/BookstorePOS.Infrastructure/AiModuleFactory.cs`

### Điểm khởi tạo cho Kiểm thử Nghiệm thu (Acceptance Tests)
```csharp
await using var env = AiModuleFactory.CreateForSqlite($"Data Source={tempDbPath}", fakeAiClient, TimeSpan.FromSeconds(2));
await env.InitializeAsync();
// Dùng env.AiAssistantService cùng đầy đủ Auth/Catalog/Pos/Inventory services trên chung 1 SQLite DB.
```
- `CreateForSqlite` và `CreateForSqliteFromEnvironment`: nếu `connectionString` là `null`, rỗng hoặc chỉ khoảng trắng → ném `ArgumentException` (`ParamName == "connectionString"`).
- `CreateForSqlite`: nếu `aiTimeout` có giá trị `<= TimeSpan.Zero` → ném `ArgumentOutOfRangeException` (`ParamName == "aiTimeout"`).

### Định dạng JSON chuẩn giữa `IAiTextGenerationClient` và `IAiAssistantService`
- Đối với `RecommendBooksAsync`, client AI trả về JSON (có thể nằm trần hoặc bọc trong khối markdown ```` ```json ... ``` ````):
  ```json
  {
    "summary": "Tóm tắt ngắn gọn lý do gợi ý.",
    "recommendations": [
      { "bookId": 2, "reason": "Thường mua kèm với sách trong giỏ", "score": 0.95 }
    ]
  }
  ```
- Đối với `GetSalesTrendSummaryAsync`, client AI trả về chuỗi nhận xét ngắn gọn (plain text hoặc JSON `{ "insight": "..." }`).

## 3. Tiêu chí nghiệm thu (Acceptance Criteria)

### AC-01: Phân quyền & Validate đầu vào (`IAiAssistantService`)
1. **`RecommendBooksAsync(actor, request = null, ct)`:**
   - Cả `Admin` và `Cashier` đã đăng nhập đều dùng được tại quầy; `actor == null` → `OperationResult.Fail(...)`.
   - `request == null` → dùng mặc định `new BookRecommendationRequest()` (`MaxResults = 5`, `OnlyInStock = true`).
   - `MaxResults` hợp lệ trong `[1, 20]` → nếu `<= 0` hoặc `> 20` trả `OperationResult.Fail(...)`.
2. **`GetSalesTrendSummaryAsync(actor, request = null, ct)`:**
   - **Chỉ `Admin`** được xem; `actor == null` hoặc `Cashier` → `OperationResult.Fail(...)`.
   - `request == null` → dùng mặc định `new SalesTrendRequest()` (`TopCount = 5`).
   - `TopCount` hợp lệ trong `[1, 20]` → nếu `<= 0` hoặc `> 20` trả `OperationResult.Fail(...)`.
   - Nếu cả `FromUtc` và `ToUtc` đều có giá trị và `FromUtc > ToUtc` → trả `OperationResult.Fail(...)`.

### AC-02: Lọc Ứng viên, Gọi Gemini AI & Lớp Chống Bịa Đặt (Anti-Hallucination Guardrail)
1. **Tập ứng viên hợp lệ trong kho:**
   - Chỉ xét sách có `IsActive == true`.
   - Loại bỏ mọi sách đã có trong `request.CartBookIds`.
   - Nếu `request.OnlyInStock == true`: loại bỏ sách có `StockQuantity <= 0`; nếu `OnlyInStock == false`: cho phép cả sách `StockQuantity == 0` miễn `IsActive == true`.
   - Nếu tập ứng viên hợp lệ rỗng (0 sách) → trả `Succeeded = true` với `Recommendations` rỗng (KHÔNG cần gọi `IAiTextGenerationClient`).
2. **Khi `aiClient` khả dụng (`aiClient != null && aiClient.IsConfigured == true`):**
   - Gửi prompt chứa thông tin ngữ cảnh (sách trong giỏ nếu có, `CustomerInterest` nếu có, và danh sách ứng viên hợp lệ) tới `aiClient.GenerateContentAsync`.
   - Phân tích JSON trả về (hỗ trợ cả trường hợp bọc ```` ```json ... ``` ````).
   - **Anti-Hallucination:** Bỏ qua mọi mục có `bookId` không nằm trong tập ứng viên hợp lệ (sách không tồn tại, sách `IsActive == false`, sách hết hàng khi `OnlyInStock == true`, sách đã nằm trong `CartBookIds`, hoặc `bookId` bị lặp lại trong câu trả lời AI).
   - Cắt tối đa `MaxResults` phần tử, giữ nguyên `Reason` hợp lệ từ AI (nếu rỗng thì điền lý do mặc định không rỗng) và gắn đủ metadata thật từ DB (`Isbn`, `Title`, `Author`, `CategoryName`, `UnitPrice`, `StockQuantity`).
   - Nếu còn ít nhất 1 gợi ý hợp lệ → trả `Source = RecommendationSource.GeminiAi`, `UsedFallback = false`, `FallbackReason = null`.

### AC-03: Tự động Fallback Nội bộ (`LocalFallback`) & Tôn trọng `CancellationToken`
1. Hệ thống tự động chuyển sang **Local Fallback** (trả `Succeeded = true`, `Source = RecommendationSource.LocalFallback`, `UsedFallback = true`, `FallbackReason` không rỗng) trong mọi trường hợp sau:
   - `aiClient == null` hoặc `aiClient.IsConfigured == false`.
   - `aiClient.GenerateContentAsync` ném lỗi mạng / lỗi API (`HttpRequestException`, `InvalidOperationException`, `TimeoutException`, v.v.).
   - `aiClient.GenerateContentAsync` chạy vượt quá `aiTimeout` đã cấu hình.
   - `aiClient.GenerateContentAsync` trả chuỗi rỗng, JSON sai cú pháp, hoặc chỉ chứa toàn `bookId` bịa đặt/không hợp lệ.
2. **Tôn trọng hủy chủ động từ caller:** Nếu chính `cancellationToken` mà caller truyền vào `RecommendBooksAsync` / `GetSalesTrendSummaryAsync` đã bị hủy (`cancellationToken.IsCancellationRequested`), hệ thống phải ném `OperationCanceledException` (KHÔNG nuốt thành fallback).
3. **Chất lượng thuật toán Local Fallback (đa tín hiệu trên dữ liệu thật):**
   - **Tín hiệu 1 — Đồng xuất hiện lịch sử mua (`Co-occurrence`):** Sách từng được bán trong cùng hóa đơn (`SaleOrders`) với sách trong `CartBookIds` được ưu tiên xếp hạng cao hơn sách không có liên hệ.
   - **Tín hiệu 2 — Cùng Thể loại / Cùng Tác giả:** Sách cùng `CategoryId` hoặc cùng `Author` với sách trong `CartBookIds` được xếp hạng cao hơn sách khác thể loại/tác giả khi chưa có lịch sử mua kèm.
   - **Tín hiệu 3 — Khớp nhu cầu khách (`CustomerInterest`):** Sách có `Title`, `CategoryName` hoặc `Author` khớp từ khóa `CustomerInterest` (không phân biệt hoa thường) được xếp hạng cao hơn sách không khớp.
   - **Tín hiệu 4 — Độ phổ biến bán chạy:** Sách bán được nhiều bản trong lịch sử hóa đơn được ưu tiên khi không có giỏ hàng hay nhu cầu cụ thể.
   - Mọi mục gợi ý trả về đều thuộc tập ứng viên hợp lệ, không trùng `BookId`, tối đa `MaxResults`, có `Reason` không rỗng và `RelevanceScore >= 0`.

### AC-04: Tóm tắt Xu hướng Bán hàng Thông minh (`GetSalesTrendSummaryAsync`)
1. Tính chính xác tuyệt đối từ `SaleOrders` & `SaleOrderItems` (trong khoảng `FromUtc..ToUtc` inclusive nếu truyền):
   - `TotalOrders`: tổng số hóa đơn.
   - `TotalBooksSold`: tổng `Quantity` đã bán.
   - `TotalRevenue`: tổng `TotalAmount` của các hóa đơn.
   - `TopSellingBooks`: gom theo `BookId`, sắp xếp `QuantitySold` giảm dần → `Revenue` giảm dần → `BookId` tăng dần, cắt tối đa `TopCount`, kèm `CurrentStock` hiện tại từ bảng `Books`.
2. Nếu `aiClient` khả dụng và trả chuỗi nhận xét hợp lệ → `Source = RecommendationSource.GeminiAi`, `UsedFallback = false`, `InsightText` là nội dung AI (và các số liệu `TotalOrders`, `TotalBooksSold`, `TotalRevenue`, `TopSellingBooks` vẫn lấy 100% từ DB thật!).
3. Nếu `aiClient` không cấu hình / lỗi / timeout / trả rỗng → tự động fallback (`Source = RecommendationSource.LocalFallback`, `UsedFallback = true`, `FallbackReason != null`) với `InsightText` không rỗng tóm tắt đúng tình hình (kể cả khi chưa có hóa đơn nào: `TotalOrders = 0`, `TotalRevenue = 0`, `TopSellingBooks` rỗng).

### AC-05: Tích hợp Gemini REST Client thật & Giao diện WPF (Dev thực hiện & kiểm thử thủ công)
- Cài đặt `GeminiRestAiClient : IAiTextGenerationClient` gọi Gemini REST API (`https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent`), đọc `GEMINI_API_KEY`, `GEMINI_MODEL` (mặc định `gemini-2.5-flash`), `AI_TIMEOUT_SECONDS` (mặc định `15`) từ biến môi trường (và hỗ trợ nạp file `.env` cục bộ nếu có, KHÔNG commit `.env` hay hardcode key).
- Chuyển `App.xaml.cs` sang `AiModuleFactory.CreateForSqliteFromEnvironment(...)`.
- Giao diện WPF MVVM (`async/await` không block UI):
  - Ngay trong tab **Bán hàng POS**: thêm panel **Trợ lý AI gợi ý sách tại quầy** (ô nhập nhu cầu khách, nút **Gợi ý sách AI** dựa theo giỏ hàng hiện tại + nhu cầu, hiển thị nguồn `Gemini AI` / `Fallback nội bộ`, lý do gợi ý, và nút **+ Thêm vào giỏ** 1 click!).
  - Thêm tab **Phân tích AI & Xu hướng** (`Admin` only): lọc khoảng ngày, xem KPI (`Tổng hóa đơn`, `Tổng sách bán`, `Tổng doanh thu`), bảng Top sách bán chạy và đoạn nhận xét xu hướng AI/Fallback.

## 4. Ví dụ Vào → Ra cụ thể (gồm biên & lỗi)
| Tình huống | Đầu vào | Kết quả mong đợi |
|---|---|---|
| Không có `GEMINI_API_KEY` (`aiClient == null`) | Giỏ có Sách A; lịch sử có 3 hóa đơn mua kèm Sách A + Sách B | `Succeeded = true`, `Source = LocalFallback`, `UsedFallback = true`, Sách B đứng đầu gợi ý, Sách A KHÔNG xuất hiện |
| Gemini AI trả hợp lệ kèm 1 `bookId` bịa & 1 `bookId` hết hàng | AI trả `[9999 (bịa), BookOutOfStock, BookValid, BookValid (trùng)]`, `OnlyInStock = true` | `Succeeded = true`, `Source = GeminiAi`, `UsedFallback = false`, kết quả chỉ chứa duy nhất `[BookValid]` |
| Gemini AI lỗi mạng / JSON hỏng / timeout | `aiClient` ném `HttpRequestException` hoặc trả `"not json"` hoặc delay > `aiTimeout` | `Succeeded = true`, `Source = LocalFallback`, `UsedFallback = true`, `FallbackReason != null`, vẫn trả gợi ý hợp lệ |
| Caller hủy `CancellationToken` | `cts.Cancel()` trước/trong khi gọi `RecommendBooksAsync` | Ném `OperationCanceledException` |
| Gợi ý theo nhu cầu khách (offline) | `CustomerInterest = "Lập trình C#"`, không có giỏ hàng | Sách có tiêu đề/thể loại chứa `"Lập trình C#"` xếp trên sách tiểu thuyết không liên quan |
| `Cashier` gọi `GetSalesTrendSummaryAsync` | `actor = cashierSession` | `Succeeded = false` (từ chối quyền) |
| `Admin` xem xu hướng khi có 2 hóa đơn | Hóa đơn 1 (`180,000`, 2 cuốn), Hóa đơn 2 (`100,000`, 1 cuốn) | `TotalOrders = 2`, `TotalBooksSold = 3`, `TotalRevenue = 280,000`, `TopSellingBooks` chuẩn xác |
| `MaxResults = 0` hoặc `21` | `new BookRecommendationRequest(MaxResults: 0)` | `Succeeded = false` |
| `CreateForSqlite("", ...)` / `aiTimeout = TimeSpan.Zero` | Tham số rỗng / timeout `<= 0` | Ném `ArgumentException` (`connectionString`) / `ArgumentOutOfRangeException` (`aiTimeout`) |

## 5. Báo cáo bị ảnh hưởng (Living Report)
Dev cập nhật dữ liệu kỹ thuật thô (KHÔNG sửa `docs/report/MAP.md`) vào:
- `docs/report/report4-ai-cicd.md`: Hoàn thiện mục **`AI Feature Integration`** (kiến trúc Gemini REST API + Anti-Hallucination Guardrail + Hybrid Local Fallback algorithm, sơ đồ Mermaid luồng xử lý AI, cấu trúc prompt/JSON, đoạn mã minh họa, bảng kết quả test AI & placeholder `[CHÈN HÌNH 4.1: Giao diện Trợ lý AI Gợi ý Sách tại Quầy POS & Phân tích Xu hướng]`).
- `docs/report/report3-development.md`: Cập nhật bảng tổng hợp test mới nhất trong `Testing Activities`.
