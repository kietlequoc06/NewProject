# SPEC: FEAT-06 — Quản lý Khách hàng Thành viên, Tích điểm & Lịch sử Mua tại Quầy

## 1. Mục tiêu & Gắn Rubric
- Bổ sung tính năng **Should (`FEAT-06`)**: quản lý khách hàng thành viên (đăng ký mới tại quầy, tra cứu nhanh theo SĐT/tên, phân quyền chỉnh sửa/khóa), **tích điểm & đổi điểm nguyên tử trong cùng EF Core Transaction với bán hàng POS**, và xem lịch sử mua hàng của từng thành viên trên giao diện WPF MVVM.
- **Gắn Rubric:** Nghiệp vụ lõi 40% (EF Core 9 bảng chuẩn hóa 3NF, Transaction nguyên tử đa bảng `Books` + `SaleOrders` + `Customers` + `CustomerOrderRecords`, Concurrency safety chống âm điểm, OOP, WPF MVVM) + Report 2 (ERD mở rộng 9 bảng) + Report 3 (`Implemented Features`, `Testing Activities`).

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
- `src/BookstorePOS.Domain/Entities/Customer.cs`
- `src/BookstorePOS.Domain/Entities/CustomerOrderRecord.cs`
- `src/BookstorePOS.Domain/Contracts/Customers/CustomerDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Customers/ICustomerService.cs`
- `src/BookstorePOS.Domain/Contracts/Customers/IBookstoreCustomerEnvironment.cs`
- `src/BookstorePOS.Infrastructure/CustomerModuleFactory.cs`

### Điểm khởi tạo cho Kiểm thử Nghiệm thu (Acceptance Tests)
```csharp
await using var env = CustomerModuleFactory.CreateForSqlite($"Data Source={tempDbPath}");
await env.InitializeAsync();
// Dùng env.CustomerService cùng toàn bộ các service Auth/Catalog/Pos/Inventory/Ai trên cùng 1 SQLite DB.
```
- `CreateForSqlite` & `CreateForSqliteFromEnvironment`: nếu `connectionString` là `null`/rỗng/khoảng trắng → ném `ArgumentException` (`ParamName == "connectionString"`).
- `CreateForSqlite`: nếu `aiTimeout` có giá trị `<= TimeSpan.Zero` → ném `ArgumentOutOfRangeException` (`ParamName == "aiTimeout"`).

## 3. Tiêu chí nghiệm thu (Acceptance Criteria)

### AC-01: Khởi tạo CSDL (`InitializeAsync`)
1. Tạo đầy đủ 9 bảng (`StaffAccounts`, `Categories`, `Books`, `SaleOrders`, `SaleOrderItems`, `StockReceipts`, `StockReceiptItems`, `Customers`, `CustomerOrderRecords`) với:
   - `Customers`: unique index trên `NormalizedPhoneNumber`.
   - `CustomerOrderRecords`: FK `CustomerId -> Customers.Id` (`Restrict`), FK `SaleOrderId -> SaleOrders.Id` (`Restrict`, unique index trên `SaleOrderId` đảm bảo 1 hóa đơn chỉ gắn tối đa 1 thành viên).
2. Trên DB mới, `Customers` và `CustomerOrderRecords` khởi đầu trống (0 bản ghi); `InitializeAsync()` idempotent khi gọi nhiều lần.

### AC-02: Quản lý Hồ sơ Khách hàng Thành viên (`Create`, `Update`, `SetActive`, `Get`, `Search`)
1. **Chuẩn hóa số điện thoại (`PhoneNumber` → `NormalizedPhoneNumber`):**
   - Loại bỏ khoảng trắng, dấu gạch ngang `-`, dấu chấm `.` khỏi `PhoneNumber` sau khi trim.
   - Sau chuẩn hóa phải chỉ gồm chữ số `0-9` (tùy chọn có 1 dấu `+` ở đầu) và phần chữ số dài từ `9` đến `15` chữ số → fail nếu vi phạm (ví dụ `"123"`, `"090abc1234"`, `"090+1234567"`).
   - Trùng số điện thoại sau chuẩn hóa (ví dụ `"0901 234 567"` và `"0901-234-567"` và `"0901234567"`) → fail!
2. **`CreateCustomerAsync(actor, request)`:**
   - Cả `Admin` và `Cashier` đã đăng nhập đều tạo được thành viên tại quầy; `actor == null` → fail.
   - `request == null` → fail.
   - `FullName` sau `Trim()` dài `2..150` ký tự → fail nếu vi phạm.
   - `PhoneNumber`: hợp lệ theo quy tắc chuẩn hóa & không trùng lặp.
   - `Email`: tùy chọn (null/rỗng/khoảng trắng → `null`; nếu có phải trim, dài `<= 150` và chứa ký tự `@` có phần trước và sau hợp lệ, không chứa khoảng trắng).
   - Thành công: trả `CustomerDto` với `Id > 0`, `LoyaltyPoints == 0`, `TotalSpent == 0m`, `IsActive == true`, lưu bền vững trên SQLite.
3. **`UpdateCustomerAsync(actor, request)` & `SetCustomerActiveAsync(actor, customerId, isActive)`:**
   - **Chỉ `Admin`** được sửa hoặc khóa/mở khóa hồ sơ khách hàng; `actor == null` hoặc `Cashier` → fail.
   - `UpdateCustomerAsync`: validate `Id > 0`/tồn tại, `FullName`, `PhoneNumber` (chống trùng với khách hàng KHÁC `Id != request.Id`; giữ nguyên SĐT của chính mình kể cả đổi định dạng dấu cách/gạch thì hợp lệ), `Email`; **bảo toàn `LoyaltyPoints` và `TotalSpent`** (không bị reset về 0!).
   - `SetCustomerActiveAsync`: `customerId <= 0` hoặc không tồn tại → fail; cập nhật `IsActive` thành công.
4. **Tra cứu & Tìm kiếm (`GetCustomerByIdAsync`, `GetCustomerByPhoneAsync`, `SearchCustomersAsync`):**
   - Cả `Admin` và `Cashier` đã đăng nhập đều xem được; `actor == null` → fail.
   - `GetCustomerByPhoneAsync(actor, phoneNumber)`: chuẩn hóa `phoneNumber` trước khi tra cứu (ví dụ tạo bằng `"0901234567"` nhưng tra bằng `"0901-234-567"` vẫn tìm ra!).
   - `SearchCustomersAsync(actor, filter = null)`: mặc định `IncludeInactive = false`; lọc `Keyword` (chuỗi con không phân biệt hoa thường trên `FullName`, `PhoneNumber`, `NormalizedPhoneNumber`, hoặc `Email`); sắp xếp tăng dần theo `FullName` (không phân biệt hoa thường) rồi `Id` tăng dần.

### AC-03: Bán hàng cho Thành viên, Đổi điểm & Tích điểm Nguyên tử (`CreateMemberOrderAsync`)
1. **Phân quyền & Validate:**
   - Cả `Admin` và `Cashier` đang hoạt động (`IsActive == true` trong DB) đều thực hiện được; `actor == null` hoặc nhân viên bị khóa → fail.
   - `request == null` hoặc `CustomerId <= 0` → fail.
   - Khách hàng phải **tồn tại** và đang **`IsActive == true`** → fail nếu không tồn tại hoặc đã bị vô hiệu hóa.
   - Validate giỏ hàng, gộp dòng trùng `BookId`, `DiscountPercent [0..100]`, `PaymentMethod` hợp lệ giống `FEAT-03`.
   - **`PointsToRedeem`:**
     - `PointsToRedeem < 0` → fail.
     - `PointsToRedeem > customer.LoyaltyPoints` → fail (không đủ điểm).
2. **Công thức tính tiền & tích điểm:**
   - `Subtotal = Sum(UnitPrice * Quantity)`
   - `PercentDiscountAmount = Math.Round(Subtotal * DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero)`
   - `AfterPercentDiscount = Subtotal - PercentDiscountAmount`
   - **Quy đổi điểm:** `1 điểm = 1,000 VNĐ` → `LoyaltyDiscountAmount = PointsToRedeem * 1000m`.
   - Nếu `LoyaltyDiscountAmount > AfterPercentDiscount` → fail (không cho tiêu điểm vượt quá số tiền cần trả).
   - `DiscountAmount = PercentDiscountAmount + LoyaltyDiscountAmount` (trên `SaleOrder`).
   - `TotalAmount = Subtotal - DiscountAmount` (`== AfterPercentDiscount - LoyaltyDiscountAmount`).
   - `AmountPaid >= TotalAmount` → fail nếu thiếu tiền; `ChangeAmount = AmountPaid - TotalAmount`.
   - **Tích điểm mới:** `1 điểm cho mỗi 10,000 VNĐ` của `TotalAmount` → `PointsEarned = (int)Math.Floor(TotalAmount / 10000m)`.
3. **Transaction nguyên tử (All-or-Nothing) & Concurrency:**
   - Trong **1 EF Core Transaction duy nhất**: trừ tồn kho sách + tạo `SaleOrder` (gắn `CustomerName = customer.FullName`) & `SaleOrderItems` + tạo `CustomerOrderRecord` + cập nhật `customer.LoyaltyPoints = customer.LoyaltyPoints - PointsToRedeem + PointsEarned` và `customer.TotalSpent += TotalAmount`.
   - **Rollback toàn phần:** Nếu giỏ hàng có 1 sách thiếu tồn kho hoặc tiền khách đưa thiếu hoặc điểm không đủ → rollback hoàn toàn: tồn kho sách không đổi, `LoyaltyPoints` và `TotalSpent` của khách không đổi, 0 hóa đơn mới, 0 `CustomerOrderRecord` mới.
   - **Concurrency chống tiêu điểm âm (`Task.WhenAll`):** Nếu khách có `20` điểm và 2 giao dịch chạy song song cùng `PointsToRedeem = 20` (sách đủ tồn kho cho cả 2) → chỉ **ĐÚNG 1 giao dịch thành công**, giao dịch còn lại fail do không đủ điểm, và `LoyaltyPoints` không bao giờ âm!
   - Hóa đơn thành viên vẫn truy vấn được bình thường qua `IPosOrderService` (`GetOrderByIdAsync`, `GetOrderByCodeAsync`, `FormatReceiptTextAsync`).

### AC-04: Lịch sử Mua hàng của Thành viên (`GetCustomerPurchaseHistoryAsync`)
1. Cả `Admin` và `Cashier` đã đăng nhập đều xem được lịch sử mua của khách hàng thành viên (phục vụ tư vấn tại quầy); `actor == null` → fail.
2. `customerId <= 0` hoặc khách hàng không tồn tại → fail.
3. Trả về danh sách `SaleOrderDto` của đúng khách hàng đó (kèm đầy đủ `Items`), sắp xếp mới nhất trước (`CreatedAtUtc` giảm dần, rồi `Id` giảm dần); khách chưa mua đơn nào trả danh sách rỗng (`Succeeded = true`).

### AC-05: Giao diện WPF Khách hàng Thành viên & Tích điểm tại POS (Dev thực hiện & kiểm thử thủ công)
- Chuyển `App.xaml.cs` sang `CustomerModuleFactory.CreateForSqliteFromEnvironment(...)`.
- Thêm tab **Khách hàng** (`CustomerViewModel`): tìm nhanh theo tên/SĐT, đăng ký thành viên mới (`Admin` & `Cashier`), sửa/khóa thành viên (`Admin` only), xem điểm tích lũy, tổng chi tiêu và bảng **Lịch sử mua hàng** của khách đang chọn.
- Mở rộng tab **Bán hàng POS** (`PosViewModel`): thêm ô **Tìm thành viên theo SĐT** (hoặc chọn khách vãng lai), hiển thị tên + điểm hiện có, ô nhập **Số điểm muốn dùng** (hiển thị giảm giá `1 điểm = 1,000đ` và điểm dự kiến tích lũy theo thời gian thực), gọi `CreateMemberOrderAsync` khi đã chọn thành viên (hoặc `CreateOrderAsync` khi khách vãng lai), và tự động làm mới tab Khách hàng sau khi thanh toán!

## 4. Ví dụ Vào → Ra cụ thể (gồm biên & lỗi)
| Tình huống | Đầu vào | Kết quả mong đợi |
|---|---|---|
| Tạo & tra cứu SĐT khác định dạng | Tạo `"0901 234 567"`, tra `GetCustomerByPhoneAsync(cashier, "0901-234-567")` | Tạo `Succeeded = true` (`Points = 0, TotalSpent = 0`); tra cứu ra đúng khách đó |
| Trùng SĐT khác định dạng | Đã có `"0901234567"`, tạo `"0901.234.567"` | `Succeeded = false` |
| SĐT / Email sai định dạng | `"12345"` hoặc `Email = "khong-hop-le"` | `Succeeded = false` |
| `Cashier` đòi sửa/khóa khách hàng | `UpdateCustomerAsync(cashier, ...)` / `SetCustomerActiveAsync(cashier, id, false)` | `Succeeded = false` |
| Mua hàng tích điểm (`10,000đ = 1 điểm`) | Khách mua `255,000đ`, `DiscountPercent = 0`, `PointsToRedeem = 0`, `AmountPaid = 300,000` | `PointsEarned = 25`, `RemainingLoyaltyPoints = 25`, `TotalSpent = 255,000`, `ChangeAmount = 45,000` |
| Đổi điểm + tích điểm phần thực trả | Khách có `25` điểm, mua `120,000đ`, dùng `PointsToRedeem = 20` (`-20,000đ`), `AmountPaid = 100,000` | `LoyaltyDiscountAmount = 20,000`, `TotalAmount = 100,000`, `PointsEarned = 10`, `RemainingLoyaltyPoints = 25 - 20 + 10 = 15` |
| Đổi quá điểm hiện có hoặc vượt tiền đơn | Khách có `20` điểm dùng `21` điểm; hoặc đơn `15,000đ` đòi dùng `20` điểm (`20,000đ > 15,000đ`) | `Succeeded = false`, tồn kho và điểm giữ nguyên |
| Rollback toàn phần khi sách thiếu kho | Khách có `10` điểm, dùng `5` điểm nhưng sách mua vượt tồn kho | `Succeeded = false`, tồn kho giữ nguyên, `LoyaltyPoints` vẫn `10`, `TotalSpent` không đổi |
| 2 thu ngân tiêu trùng điểm đồng thời (`Task.WhenAll`) | Khách có `20` điểm, 2 lệnh song song mỗi lệnh `PointsToRedeem = 20` | Đúng `1` thành công, `1` thất bại, điểm không âm |
| Khách bị khóa (`IsActive = false`) | Admin khóa khách → gọi `CreateMemberOrderAsync` | `Succeeded = false` |

## 5. Báo cáo bị ảnh hưởng (Living Report)
Dev cập nhật dữ liệu kỹ thuật thô (KHÔNG sửa `docs/report/MAP.md`) vào:
- `docs/report/report2-design.md`: Mở rộng ERD lên **9 bảng** (`Customers`, `CustomerOrderRecords`), bổ sung schema & Class Diagram phần Customer/Loyalty.
- `docs/report/report3-development.md`: Cập nhật `Implemented Features` (`FEAT-06`), `Testing Activities` (tổng số test pass mới nhất) và placeholder `[CHÈN HÌNH 3.5: Màn hình Khách hàng Thành viên & Tích điểm tại POS]`.
