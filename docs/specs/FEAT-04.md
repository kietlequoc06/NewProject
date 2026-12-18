# SPEC: FEAT-04 — Nhập kho (Phiếu nhập Transaction) & Cảnh báo Sách sắp hết hàng (Multithreading)

## 1. Mục tiêu & Gắn Rubric
- Xây dựng nghiệp vụ **Nhập kho (`StockReceipts` & `StockReceiptItems`)** cập nhật cộng tồn kho nguyên tử trong EF Core Transaction (chỉ `Admin`), kết hợp **Cảnh báo sách sắp hết hàng** và **Bộ giám sát nền đa luồng (`ILowStockMonitor`)** dùng `PeriodicTimer`/`Task.Run` + `CancellationToken` + thread-safe snapshot cập nhật giao diện WPF qua `Dispatcher` mà không khóa UI thread.
- **Gắn Rubric:** Nghiệp vụ lõi 40% (**EF Core Transaction** + **Multithreading techniques** + OOP + WPF MVVM) + Report 2 (ERD mở rộng 7 bảng) + Report 3 (`Implemented Features`, `Technical Implementation — Multithreading techniques`).

## 2. Danh sách File Contract (QA ĐƯỢC PHÉP đọc — CẤM đọc các file cài đặt khác trong `src/`)
- `src/BookstorePOS.Domain/Enums/UserRole.cs`
- `src/BookstorePOS.Domain/Enums/PaymentMethod.cs`
- `src/BookstorePOS.Domain/Contracts/Common/OperationResult.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/AuthDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IAuthService.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IStaffService.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/CatalogDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/ICategoryService.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/IBookService.cs`
- `src/BookstorePOS.Domain/Contracts/Pos/PosDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Pos/IPosOrderService.cs`
- `src/BookstorePOS.Domain/Entities/StockReceipt.cs`
- `src/BookstorePOS.Domain/Entities/StockReceiptItem.cs`
- `src/BookstorePOS.Domain/Contracts/Inventory/InventoryDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Inventory/IInventoryService.cs`
- `src/BookstorePOS.Domain/Contracts/Inventory/ILowStockMonitor.cs`
- `src/BookstorePOS.Domain/Contracts/Inventory/IBookstoreInventoryEnvironment.cs`
- `src/BookstorePOS.Infrastructure/InventoryModuleFactory.cs`

### Điểm khởi tạo cho Kiểm thử Nghiệm thu (Acceptance Tests)
```csharp
await using var env = InventoryModuleFactory.CreateForSqlite($"Data Source={tempDbPath}");
await env.InitializeAsync();
// Dùng env.InventoryService, env.LowStockMonitor cùng các service Auth/Catalog/Pos trên chung 1 SQLite DB.
```
- Nếu `connectionString` là `null`, rỗng hoặc chỉ khoảng trắng: `InventoryModuleFactory.CreateForSqlite` ném `ArgumentException` (`ParamName == "connectionString"`).

## 3. Tiêu chí nghiệm thu (Acceptance Criteria)

### AC-01: Khởi tạo CSDL (`InitializeAsync`)
1. Tạo đầy đủ các bảng `StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems` (unique index `StockReceipts.ReceiptCode`; FK `StockReceipts.StaffId -> StaffAccounts.Id`, `StockReceiptItems.StockReceiptId -> StockReceipts.Id`, `StockReceiptItems.BookId -> Books.Id`) và seed `admin`/`Admin@123` idempotent.
2. Trên DB mới, `StockReceipts` và `StockReceiptItems` khởi đầu trống (0 bản ghi).

### AC-02: Tạo Phiếu nhập kho nguyên tử (`IInventoryService.CreateStockReceiptAsync`)
1. **Phân quyền & Trạng thái nhân viên:**
   - Chỉ `Admin` đang hoạt động (`actor != null && actor.Role == UserRole.Admin`, `actor.StaffId` tồn tại và `IsActive == true` trong DB) mới được lập phiếu nhập. `actor == null`, `Cashier`, hoặc Admin đã bị khóa → `OperationResult.Fail(...)`.
2. **Validate đầu vào:**
   - `request == null` → fail.
   - `SupplierName` sau `Trim()` phải dài từ `2` đến `150` ký tự → fail nếu vi phạm.
   - `Notes`: tùy chọn (nếu `null`/rỗng/chỉ khoảng trắng → chuẩn hóa `null`; ngược lại `Trim()`).
   - `Items` phải khác `null` và có ít nhất 1 phần tử; không phần tử nào `null`.
   - Mỗi dòng item phải có `BookId > 0`, `Quantity > 0`, `UnitCost > 0` → fail nếu vi phạm.
   - **Không trùng `BookId` trong cùng 1 phiếu nhập:** Nếu `Items` có 2 dòng cùng `BookId` → trả `OperationResult.Fail(...)` (tránh xung đột 2 đơn giá nhập cho cùng 1 sách trong cùng phiếu).
   - Mọi `BookId` phải tồn tại trong `Books` và đang kinh doanh (`IsActive == true`) → fail nếu không tồn tại hoặc sách đã ngừng kinh doanh.
3. **Transaction nguyên tử (All-or-Nothing) & Đồng thời:**
   - Cộng tồn kho `Book.StockQuantity += item.Quantity` (và cập nhật `Book.UpdatedAtUtc`) + lưu `StockReceipt` (sinh `ReceiptCode` duy nhất dạng `IMP-yyyyMMdd-XXXXXX`, `TotalCost = Sum(Quantity * UnitCost)`) + lưu `StockReceiptItems` (snapshot `Isbn`, `Title`, `Quantity`, `UnitCost`, `LineTotal = Quantity * UnitCost`) trong **1 transaction EF Core duy nhất**.
   - **Rollback toàn phần:** Nếu phiếu có Sách A hợp lệ (tồn `2`, nhập `5`) và Sách B không tồn tại hoặc `IsActive == false` → fail & rollback hoàn toàn: tồn kho Sách A vẫn là `2`, và **0 phiếu nhập** được lưu.
   - **Bất biến snapshot:** Sau khi nhập kho, nếu Admin sửa `Title`/`Isbn` của sách, phiếu nhập cũ đọc lại vẫn giữ nguyên `Isbn`, `Title`, `UnitCost`, `TotalCost` lúc nhập.
   - **An toàn đồng thời (`Task.WhenAll`):** Nhiều phiếu nhập chạy song song cho cùng 1 cuốn sách (ví dụ tồn ban đầu `5`, 4 phiếu nhập song song mỗi phiếu `+3`) → tất cả đều thành công không mất cập nhật, tồn kho cuối cùng đúng bằng `5 + 4*3 = 17`!

### AC-03: Tra cứu Lịch sử Phiếu nhập (`GetStockReceiptByIdAsync`, `GetStockReceiptsAsync`)
1. Chỉ `Admin` được xem; `actor == null` hoặc `Cashier` → fail.
2. `GetStockReceiptByIdAsync`: `receiptId <= 0` hoặc không tồn tại → fail; tồn tại → trả `StockReceiptDto` kèm đầy đủ `Items` và `StaffName`.
3. `GetStockReceiptsAsync(actor, filter = null)`:
   - Lọc theo `FromUtc` (`CreatedAtUtc >= FromUtc`), `ToUtc` (`CreatedAtUtc <= ToUtc`), `SupplierKeyword` (chứa chuỗi con không phân biệt hoa thường), `ReceiptCodeKeyword` (chứa chuỗi con không phân biệt hoa thường).
   - Sắp xếp mới nhất trước (`CreatedAtUtc` giảm dần, rồi `Id` giảm dần).

### AC-04: Danh sách Cảnh báo Sắp hết hàng & Bộ Giám sát nền Đa luồng (`GetLowStockBooksAsync` & `ILowStockMonitor`)
1. **`IInventoryService.GetLowStockBooksAsync(actor, includeInactive = false)`:**
   - Cho phép cả `Admin` và `Cashier` đã đăng nhập; `actor == null` → fail.
   - Trả tất cả sách có `StockQuantity <= LowStockThreshold` (mặc định `includeInactive = false` chỉ lấy `IsActive == true`; `includeInactive = true` lấy cả inactive).
   - `Deficit = Math.Max(0, LowStockThreshold - StockQuantity)`.
   - Sắp xếp ưu tiên khẩn cấp: `StockQuantity` **tăng dần** → `Title` **tăng dần** (không phân biệt hoa thường) → `BookId` **tăng dần**.
2. **`ILowStockMonitor` (Multithreading / Background Polling):**
   - Trước khi quét: `LatestAlerts` rỗng, `LastCheckedAtUtc == null`, `IsRunning == false`.
   - `RefreshNowAsync()`: quét ngay sách active đang sắp hết hàng (`StockQuantity <= LowStockThreshold`, cùng thứ tự sắp xếp như `GetLowStockBooksAsync`), cập nhật `LatestAlerts` & `LastCheckedAtUtc`, phát sự kiện `AlertsUpdated` với snapshot mới và trả về danh sách đó.
   - `Start(TimeSpan interval)`:
     - Nếu `interval <= TimeSpan.Zero`: ném `ArgumentOutOfRangeException` (`ParamName == "interval"`).
     - Khởi chạy tác vụ nền bất đồng bộ (không block thread gọi), đặt `IsRunning = true`, tự động quét định kỳ mỗi `interval` và phát `AlertsUpdated` khi cập nhật (ví dụ khi bán hàng POS làm tồn kho tụt xuống `<= LowStockThreshold`, vòng quét nền tiếp theo tự phát hiện và cập nhật `LatestAlerts`; khi nhập kho làm tồn vượt ngưỡng, vòng quét tiếp theo tự gỡ khỏi `LatestAlerts`!).
     - Gọi `Start(...)` khi đang chạy là idempotent (không tạo nhiều vòng lặp song song trùng lặp).
   - `StopAsync()`: dừng gọn tác vụ nền, đặt `IsRunning = false`, an toàn khi gọi nhiều lần (idempotent) và không còn phát `AlertsUpdated` sau khi dừng xong.
   - `DisposeAsync()` trên `IBookstoreInventoryEnvironment` tự dừng `LowStockMonitor` an toàn không ném ngoại lệ hay rò rỉ tài nguyên.

### AC-05: Giao diện WPF Nhập kho & Cảnh báo Tồn kho nền (Dev thực hiện & kiểm thử thủ công)
- Chuyển `App.xaml.cs` sang `InventoryModuleFactory` và khởi chạy `LowStockMonitor.Start(...)` khi mở `MainWindow` (dừng gọn khi đăng xuất/đóng cửa sổ).
- Hiển thị badge/banner **"Cảnh báo sắp hết hàng (N)"** trên thanh đầu `MainWindow` cập nhật tự động từ `LowStockMonitor.AlertsUpdated` qua `Dispatcher.InvokeAsync` (không block UI thread).
- Thêm tab **Nhập kho & Cảnh báo** (`InventoryViewModel`):
  - Khu vực danh sách sách sắp hết hàng + nút **Quét lại ngay** (`RefreshNowAsync`) cho cả `Admin` & `Cashier`.
  - Khu vực lập **Phiếu nhập kho** (chọn sách, nhập SL & giá vốn, nhà cung cấp, ghi chú) + **Lịch sử Phiếu nhập** chỉ hiện với `Admin`; nhập xong tự đồng bộ tồn kho sang tab Sách, tab POS và làm mới cảnh báo.

## 4. Ví dụ Vào → Ra cụ thể (gồm biên & lỗi)
| Tình huống | Đầu vào | Kết quả mong đợi |
|---|---|---|
| `Admin` lập phiếu nhập hợp lệ | Sách A tồn `2`, nhập `Qty = 10, UnitCost = 45,000`, NCC `"NXB Tre"` | `Succeeded = true`, `TotalCost = 450,000`, `ReceiptCode != ""`, tồn Sách A thành `12` |
| `Cashier` đòi lập/xem phiếu nhập | `CreateStockReceiptAsync(cashier, ...)` / `GetStockReceiptsAsync(cashier)` | `Succeeded = false` |
| Trùng `BookId` trong 1 phiếu | `Items = [(BookA, 5, 40000), (BookA, 3, 42000)]` | `Succeeded = false`, tồn kho không đổi |
| Rollback toàn phần | Sách A hợp lệ (tồn `2`, nhập `5`) + Sách B ngừng kinh doanh (`IsActive = false`) | `Succeeded = false`, tồn Sách A vẫn `2`, 0 phiếu nhập |
| Nhập kho đồng thời (`Task.WhenAll`) | Sách A tồn `5`, 4 phiếu nhập song song mỗi phiếu `+3` | Cả 4 thành công, tồn cuối cùng = `17` |
| Sắp xếp cảnh báo tồn kho thấp | Sách X (`Stock=0, Thresh=5`), Sách Y (`Stock=2, Thresh=5`), Sách Z (`Stock=5, Thresh=5`), Sách W (`Stock=6, Thresh=5`) | Trả `[X (Deficit=5), Y (Deficit=3), Z (Deficit=0)]`, không có `W` |
| `LowStockMonitor.Start(TimeSpan.Zero)` | `interval <= TimeSpan.Zero` | Ném `ArgumentOutOfRangeException` (`ParamName = "interval"`) |
| Giám sát nền tự phát hiện sau POS bán hàng | Chạy `LowStockMonitor.Start(50ms)` → bán POS làm sách tụt xuống `<= Threshold` → nhập kho lại vượt ngưỡng | `LatestAlerts` & `AlertsUpdated` tự thêm sách đó rồi tự gỡ khi nhập kho xong; `StopAsync()` dừng sạch |
| `CreateForSqlite("")` | Chuỗi kết nối rỗng/khoảng trắng | Ném `ArgumentException` (`ParamName = "connectionString"`) |

## 5. Báo cáo bị ảnh hưởng (Living Report)
Dev cập nhật dữ liệu kỹ thuật thô (KHÔNG sửa `docs/report/MAP.md`) vào:
- `docs/report/report2-design.md`: Mở rộng ERD lên 7 bảng (`StockReceipts`, `StockReceiptItems`), bổ sung schema và Class Diagram phần Inventory & LowStockMonitor.
- `docs/report/report3-development.md`: Cập nhật `Implemented Features` (`FEAT-04`), bổ sung chi tiết mục **`Technical Implementation → Multithreading Techniques`** (`PeriodicTimer`, `CancellationToken`, `SemaphoreSlim`, `Dispatcher.InvokeAsync`, thread-safe snapshot), cập nhật `Testing Activities` và placeholder `[CHÈN HÌNH 3.4: Màn hình Nhập kho & Cảnh báo Sắp hết hàng]`.
