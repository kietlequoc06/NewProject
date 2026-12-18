# SPEC: FEAT-03 — Bán hàng tại Quầy POS (Giỏ hàng, Trừ tồn kho Transaction & Xuất Hóa đơn)

## 1. Mục tiêu & Gắn Rubric
- Xây dựng nghiệp vụ trọng tâm của hệ thống nhà sách tại quầy: lập hóa đơn bán hàng (giỏ hàng, gộp sách trùng mã, tính chiết khấu, tính tiền thối), **kiểm tra & trừ tồn kho nguyên tử trong EF Core Transaction** (chống âm kho khi thiếu hàng hoặc bán đồng thời), lưu bất biến snapshot giá/tên sách, phân quyền tra cứu lịch sử hóa đơn (`Admin` xem tất cả, `Cashier` chỉ xem hóa đơn do mình lập), và xuất biên lai tại quầy trên WPF MVVM.
- **Gắn Rubric:** Nghiệp vụ lõi 40% (EF Core Transaction, Concurrency/Multithreading safety, OOP, WPF MVVM) + Report 2 (Sequence Diagram luồng POS bán hàng, ERD bảng `SaleOrders` & `SaleOrderItems`) + Report 3 (Core Feature Development).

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
- `src/BookstorePOS.Domain/Entities/SaleOrder.cs`
- `src/BookstorePOS.Domain/Entities/SaleOrderItem.cs`
- `src/BookstorePOS.Domain/Contracts/Pos/PosDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Pos/IPosOrderService.cs`
- `src/BookstorePOS.Domain/Contracts/Pos/IBookstorePosEnvironment.cs`
- `src/BookstorePOS.Infrastructure/PosModuleFactory.cs`

### Điểm khởi tạo cho Kiểm thử Nghiệm thu (Acceptance Tests)
```csharp
await using var env = PosModuleFactory.CreateForSqlite($"Data Source={tempDbPath}");
await env.InitializeAsync();
// Dùng env.AuthService, env.StaffService, env.CategoryService, env.BookService, env.PosOrderService trên cùng 1 SQLite DB.
```
- Nếu `connectionString` là `null`, rỗng hoặc chỉ khoảng trắng: `PosModuleFactory.CreateForSqlite` ném `ArgumentException` (`ParamName == "connectionString"`).

## 3. Tiêu chí nghiệm thu (Acceptance Criteria)

### AC-01: Khởi tạo CSDL (`InitializeAsync`)
1. Tạo đầy đủ các bảng `StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems` (khóa ngoại `SaleOrders.StaffId -> StaffAccounts.Id`, `SaleOrderItems.SaleOrderId -> SaleOrders.Id`, `SaleOrderItems.BookId -> Books.Id`; unique index trên `SaleOrders.OrderCode`) và seed `admin`/`Admin@123` idempotent.
2. Trên DB mới, `SaleOrders` và `SaleOrderItems` khởi đầu trống (0 bản ghi).

### AC-02: Validate & Tính toán Lập Hóa đơn (`IPosOrderService.CreateOrderAsync`)
1. **Phân quyền & Trạng thái nhân viên:**
   - Cả `Admin` và `Cashier` đã đăng nhập đều lập được hóa đơn; `actor == null` → fail.
   - `actor.StaffId` phải tồn tại trong `StaffAccounts` và đang `IsActive == true` → nếu nhân viên đã bị khóa tài khoản sau khi đăng nhập thì từ chối lập hóa đơn (`Succeeded = false`).
2. **Validate giỏ hàng & thanh toán:**
   - `request == null` hoặc `request.Items == null` hoặc `request.Items.Count == 0` → fail.
   - Mọi phần tử trong `request.Items` phải khác `null`, có `BookId > 0` và `Quantity > 0` → fail nếu vi phạm.
   - **Gộp dòng trùng `BookId`:** Nếu `request.Items` chứa nhiều dòng có cùng `BookId` (ví dụ `(BookId=1, Qty=2)` và `(BookId=1, Qty=3)`), hệ thống tự cộng gộp thành **1 dòng duy nhất** với `Quantity = 5` trước khi kiểm tra tồn kho và lưu `SaleOrderItems`.
   - Mọi sách trong giỏ phải **tồn tại** và đang hoạt động (**`IsActive == true`**) → fail nếu sách không tồn tại hoặc đã ngừng kinh doanh.
   - `DiscountPercent` phải trong khoảng `[0, 100]` → fail nếu `< 0` hoặc `> 100`.
   - `PaymentMethod` phải là giá trị hợp lệ của enum (`Enum.IsDefined`) → fail nếu không hợp lệ.
   - `CustomerName`: tùy chọn (nếu `null`/rỗng/chỉ khoảng trắng → chuẩn hóa thành `null`, ngược lại `Trim()`).
3. **Công thức tính tiền:**
   - `LineTotal = UnitPrice * Quantity`
   - `Subtotal = Sum(LineTotal)`
   - `DiscountAmount = Math.Round(Subtotal * DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero)`
   - `TotalAmount = Subtotal - DiscountAmount`
   - `AmountPaid >= TotalAmount` → fail nếu `AmountPaid < TotalAmount`.
   - `ChangeAmount = AmountPaid - TotalAmount`.
4. **Kết quả thành công:**
   - Sinh `OrderCode` không rỗng, duy nhất cho mỗi hóa đơn (ví dụ dạng `INV-yyyyMMdd-XXXXXX`).
   - Trả về `OperationResult<SaleOrderDto>.Ok(...)` với `Id > 0`, `StaffId == actor.StaffId`, `StaffName` khớp tên nhân viên, `Items` đầy đủ thông tin, lưu bền vững trong SQLite khi mở lại environment mới.

### AC-03: Tính Nguyên tử Transaction, Snapshot & An toàn Đồng thời (Trọng tâm lõi)
1. **Trừ tồn kho chính xác:** Sau khi `CreateOrderAsync` thành công, `StockQuantity` của từng sách trong DB giảm đúng bằng tổng `Quantity` đã mua (và `IsLowStock` cập nhật tương ứng khi đọc lại qua `IBookService`).
2. **Rollback toàn phần khi thiếu tồn kho (All-or-Nothing):**
   - Nếu giỏ hàng gồm Sách A (tồn `10`, mua `2`) và Sách B (tồn `1`, mua `5`) → `CreateOrderAsync` phải trả `Succeeded = false`, **KHÔNG lưu hóa đơn** vào `SaleOrders`, và tồn kho Sách A vẫn nguyên **`10`**, Sách B vẫn nguyên **`1`**.
   - Tương tự nếu Sách A hợp lệ nhưng Sách B ngừng kinh doanh (`IsActive == false`) hoặc tổng số lượng gộp của cùng một `BookId` vượt tồn kho (ví dụ tồn `3`, giỏ có 2 dòng cùng `BookId` với `Qty = 2` và `Qty = 2` → tổng `4 > 3`) → fail & rollback hoàn toàn.
3. **Bất biến Snapshot hóa đơn:** Sau khi hóa đơn đã tạo, nếu `Admin` sửa `Title`, `Isbn` hoặc `UnitPrice` của sách qua `IBookService.UpdateBookAsync`, hóa đơn cũ đọc lại qua `GetOrderByIdAsync` / `GetOrderByCodeAsync` **VẪN GIỮ nguyên** `Isbn`, `Title`, `UnitPrice`, `LineTotal` và `TotalAmount` tại thời điểm bán.
4. **An toàn đồng thời (Concurrency):** Khi nhiều lệnh `CreateOrderAsync` chạy song song (`Task.WhenAll`) mua cùng một cuốn sách chỉ còn tồn `1` (mỗi lệnh mua `1`), chỉ **ĐÚNG 1 lệnh thành công**, các lệnh còn lại fail do không đủ tồn kho, tổng số hóa đơn tạo được là `1`, và tồn kho cuối cùng trong DB là **`0`** (không bao giờ âm).

### AC-04: Tra cứu & Phân quyền Lịch sử Hóa đơn (`GetOrderByIdAsync`, `GetOrderByCodeAsync`, `GetOrdersAsync`)
1. `actor == null` → fail ở mọi hàm đọc.
2. **`Admin`:**
   - Xem được mọi hóa đơn của tất cả nhân viên qua `GetOrderByIdAsync`, `GetOrderByCodeAsync` (trim + không phân biệt hoa thường), và `GetOrdersAsync`.
   - `GetOrdersAsync` hỗ trợ lọc kết hợp `FromUtc` (`CreatedAtUtc >= FromUtc`), `ToUtc` (`CreatedAtUtc <= ToUtc`), `StaffId`, và `OrderCodeKeyword` (chứa chuỗi con không phân biệt hoa thường).
3. **`Cashier`:**
   - Chỉ được xem hóa đơn do chính mình lập (`order.StaffId == actor.StaffId`).
   - Gọi `GetOrderByIdAsync` hoặc `GetOrderByCodeAsync` trên hóa đơn của nhân viên khác → trả `Succeeded = false` (từ chối quyền).
   - Gọi `GetOrdersAsync` với `filter == null` hoặc `filter.StaffId == null` hoặc `filter.StaffId == actor.StaffId` → chỉ trả các hóa đơn do chính `actor` lập.
   - Gọi `GetOrdersAsync` với `filter.StaffId` khác `actor.StaffId` → trả `Succeeded = false` (từ chối quyền).
4. **Thứ tự sắp xếp `GetOrdersAsync`:** Mới nhất lên trước (`CreatedAtUtc` giảm dần, rồi `Id` giảm dần).
5. Không tìm thấy `orderId <= 0` / không tồn tại hoặc `orderCode` rỗng / không tồn tại → trả `Succeeded = false`.

### AC-05: Xuất Biên lai Hóa đơn (`FormatReceiptTextAsync`)
1. Áp dụng đúng phân quyền như `GetOrderByIdAsync` (`actor == null` → fail; `Cashier` không được xuất biên lai hóa đơn của người khác; `orderId` không tồn tại → fail).
2. Trả về chuỗi biên lai text không rỗng chứa đầy đủ thông tin đối chiếu: `OrderCode`, `StaffName`, từng `Title` sách + `Quantity`, `Subtotal`, `TotalAmount`, `PaymentMethod`, `AmountPaid`, `ChangeAmount` (và `CustomerName` nếu hóa đơn có tên khách).

### AC-06: Giao diện WPF Quầy POS & Lịch sử Hóa đơn (Dev thực hiện & kiểm thử thủ công)
- Hoàn thiện tab **Bán hàng POS** trên `MainWindow` (MVVM, `async/await` không block UI):
  - Tìm sách nhanh (ISBN/Tên/Tác giả) → thêm vào giỏ hàng, tăng/giảm/xóa dòng trong giỏ.
  - Nhập tên khách (tùy chọn), `% chiết khấu`, chọn `PaymentMethod`, nhập `Tiền khách đưa` → hiển thị `Tạm tính`, `Giảm giá`, `Tổng thanh toán`, `Tiền thối` theo thời gian thực.
  - Bấm **Thanh toán & Xuất hóa đơn** → gọi `CreateOrderAsync`, hiển thị biên lai (`FormatReceiptTextAsync`) kèm nút lưu file `.txt`, tự động xóa giỏ & cập nhật tồn kho mới ở tab Sách.
- Thêm tab **Lịch sử Hóa đơn** (xem danh sách hóa đơn, tìm theo mã, xem lại biên lai; `Admin` xem tất cả, `Cashier` chỉ thấy hóa đơn của mình).

## 4. Ví dụ Vào → Ra cụ thể (gồm biên & lỗi)
| Tình huống | Đầu vào | Kết quả mong đợi |
|---|---|---|
| Bán hàng thành công (có chiết khấu & tiền thối) | Sách A (`100,000`, tồn `10`, mua `2`), `DiscountPercent = 10`, `PaymentMethod = Cash`, `AmountPaid = 200,000` | `Succeeded = true`, `Subtotal = 200,000`, `DiscountAmount = 20,000`, `TotalAmount = 180,000`, `ChangeAmount = 20,000`, tồn Sách A còn `8` |
| Gộp dòng trùng `BookId` | `Items = [(BookA, 2), (BookA, 3)]`, Sách A tồn `10` | `Succeeded = true`, `order.Items.Count == 1`, `Quantity == 5`, tồn Sách A còn `5` |
| Gộp dòng trùng vượt tồn kho | `Items = [(BookA, 2), (BookA, 2)]`, Sách A tồn `3` | `Succeeded = false`, tồn Sách A vẫn là `3`, không tạo hóa đơn |
| Rollback toàn phần khi 1 sách thiếu kho | Sách A (tồn `10`, mua `2`) + Sách B (tồn `1`, mua `5`) | `Succeeded = false`, tồn A vẫn `10`, tồn B vẫn `1`, `0` hóa đơn mới |
| Tiền khách đưa thiếu | `TotalAmount = 100,000`, `AmountPaid = 99,999` | `Succeeded = false`, tồn kho không đổi |
| Chiết khấu ngoài biên | `DiscountPercent = -1` hoặc `100.01` | `Succeeded = false` |
| Chiết khấu `100%` | `DiscountPercent = 100`, `AmountPaid = 0` | `Succeeded = true`, `TotalAmount = 0`, `ChangeAmount = 0` |
| Bán sách ngừng kinh doanh | Sách `IsActive = false` | `Succeeded = false` |
| Nhân viên bị khóa giữa chừng | Admin khóa Cashier → Cashier dùng session cũ gọi `CreateOrderAsync` | `Succeeded = false` |
| Đổi giá sách sau khi bán | Bán sách giá `50,000` → Admin đổi giá thành `80,000` → đọc lại hóa đơn | Hóa đơn cũ vẫn giữ `UnitPrice = 50,000` |
| 2 thu ngân mua cùng cuốn cuối cùng | Sách tồn `1`, 2 `CreateOrderAsync` chạy `Task.WhenAll` | Đúng `1` thành công, `1` thất bại, tồn kho cuối cùng = `0` |
| `Cashier` xem hóa đơn người khác | Cashier B gọi `GetOrderByIdAsync` / `FormatReceiptTextAsync` trên hóa đơn của Cashier A | `Succeeded = false` |
| `CreateForSqlite("")` | Chuỗi kết nối rỗng/khoảng trắng | Ném `ArgumentException` (`ParamName = "connectionString"`) |

## 5. Báo cáo bị ảnh hưởng (Living Report)
Dev cập nhật dữ liệu kỹ thuật thô (KHÔNG sửa `docs/report/MAP.md`) vào:
- `docs/report/report2-design.md`: Bổ sung **Sequence Diagram** luồng bán hàng POS & trừ tồn kho transaction (`UML Diagrams`), bổ sung bảng `SaleOrders` & `SaleOrderItems` vào **ERD & Database Design**, cập nhật `Class Diagram` phần POS.
- `docs/report/report3-development.md`: Cập nhật `Implemented Features` (`FEAT-03`), `Technical Implementation` (EF Core Transaction + Rollback + Concurrency Safety + WPF POS MVVM), `Testing Activities` (số test pass thực tế), và placeholder `[CHÈN HÌNH 3.3: Màn hình Bán hàng Quầy POS & Biên lai Hóa đơn]`.
