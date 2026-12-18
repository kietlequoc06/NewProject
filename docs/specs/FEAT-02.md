# SPEC: FEAT-02 — Quản lý Sách & Thể loại + Tìm kiếm nhanh tại Quầy

## 1. Mục tiêu & Gắn Rubric
- Xây dựng quản lý danh mục **Thể loại (`Categories`)** và **Sách (`Books`)** có quan hệ 1–N trong EF Core + SQLite, hỗ trợ tìm kiếm nhanh tại quầy theo ISBN/tên sách/tác giả/thể loại/trạng thái sắp hết hàng, phân quyền chặt chẽ (`Admin` quản trị CRUD, `Cashier` tra cứu & tìm kiếm).
- **Gắn Rubric:** Nghiệp vụ lõi 40% (OOP, EF Core quan hệ 1–N + unique index, WPF MVVM, `async/await`) + Report 2 (ERD & Schema `Categories`/`Books`, Class Diagram) + Report 3 (Core Feature Development).

## 2. Danh sách File Contract (QA ĐƯỢC PHÉP đọc — CẤM đọc các file cài đặt khác trong `src/`)
- `src/BookstorePOS.Domain/Enums/UserRole.cs`
- `src/BookstorePOS.Domain/Contracts/Common/OperationResult.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/AuthDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IAuthService.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IStaffService.cs`
- `src/BookstorePOS.Domain/Entities/Category.cs`
- `src/BookstorePOS.Domain/Entities/Book.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/CatalogDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/ICategoryService.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/IBookService.cs`
- `src/BookstorePOS.Domain/Contracts/Catalog/IBookstoreCatalogEnvironment.cs`
- `src/BookstorePOS.Infrastructure/CatalogModuleFactory.cs`

### Điểm khởi tạo cho Kiểm thử Nghiệm thu (Acceptance Tests)
```csharp
await using var env = CatalogModuleFactory.CreateForSqlite($"Data Source={tempDbPath}");
await env.InitializeAsync();
// env.AuthService, env.StaffService, env.CategoryService, env.BookService sẵn sàng dùng chung 1 SQLite DB.
```
- Nếu `connectionString` là `null`, rỗng hoặc chỉ khoảng trắng: `CatalogModuleFactory.CreateForSqlite` ném `ArgumentException` (`ParamName == "connectionString"`).

## 3. Tiêu chí nghiệm thu (Acceptance Criteria)

### AC-01: Khởi tạo CSDL (`InitializeAsync`)
1. Tạo đầy đủ bảng `StaffAccounts`, `Categories`, `Books` (khóa ngoại `Books.CategoryId -> Categories.Id`) trên SQLite và seed tài khoản `admin`/`Admin@123` idempotent giống `FEAT-01`.
2. Trên DB mới tạo, bảng `Categories` và `Books` khởi đầu **trống (0 bản ghi)** để đảm bảo trạng thái khởi tạo xác định cho kiểm thử.
3. Gọi `InitializeAsync()` nhiều lần liên tiếp phải idempotent (không lỗi, không tạo trùng).

### AC-02: Quản lý Thể loại (`ICategoryService`)
1. **`CreateCategoryAsync(actor, request)`:**
   - **Phân quyền:** Chỉ `Admin` (`actor != null && actor.Role == UserRole.Admin`). `actor == null` hoặc `Cashier` → `OperationResult.Fail(...)`.
   - **Validate:**
     - `request == null` → fail.
     - `Name` sau khi `Trim()` dài từ `2` đến `100` ký tự → fail nếu vi phạm.
     - `Description`: nếu null hoặc chỉ khoảng trắng → chuẩn hóa thành `null`; ngược lại `Trim()`.
   - **Không trùng lặp:** Không cho phép tạo 2 thể loại trùng `Name` không phân biệt hoa/thường sau khi trim (ví dụ `"Văn học"` và `"  văn học "`).
   - **Thành công:** Trả về `CategoryDto(Id > 0, trimmedName, normalizedDescription, IsActive: true)`, lưu bền vững trong SQLite.
2. **`UpdateCategoryAsync(actor, request)`:**
   - Chỉ `Admin`.
   - `request == null` hoặc `request.Id <= 0` hoặc không tìm thấy thể loại → fail.
   - Validate `Name` (`2..100` sau trim), chống trùng tên (không phân biệt hoa/thường) với thể loại **khác** (`Id != request.Id`); giữ nguyên tên hiện tại (kể cả đổi chữ hoa/thường của chính nó) thì hợp lệ.
   - Cập nhật `Name`, `Description`, `IsActive` và trả về `CategoryDto` sau cập nhật.
3. **`GetCategoriesAsync(actor, includeInactive = false)`:**
   - Yêu cầu đã đăng nhập (`actor != null`, cả `Admin` và `Cashier` đều xem được); `actor == null` → fail.
   - `includeInactive = false` chỉ trả thể loại `IsActive == true`; `includeInactive = true` trả tất cả.
   - Sắp xếp tăng dần theo `Name` (không phân biệt hoa/thường), sau đó theo `Id` tăng dần.

### AC-03: Tạo, Sửa & Ngừng kinh doanh Sách (`IBookService`)
1. **`CreateBookAsync(actor, request)`:**
   - Chỉ `Admin`; `actor == null` hoặc `Cashier` → fail.
   - **Validate:**
     - `request == null` → fail.
     - `Isbn` sau khi `Trim()` dài `3..32` ký tự và **không chứa khoảng trắng ở giữa** → fail nếu vi phạm.
     - Trùng `Isbn` (không phân biệt hoa/thường sau trim, ví dụ `"ISBN-001"` và `"isbn-001"`) → fail.
     - `Title` sau khi `Trim()` dài `1..200` ký tự → fail.
     - `Author` sau khi `Trim()` dài `1..150` ký tự → fail.
     - `Publisher`: tùy chọn (null hoặc chỉ khoảng trắng → `null`, ngược lại `Trim()`).
     - `CategoryId` phải tồn tại trong `Categories` và đang hoạt động (`IsActive == true`) → fail nếu không tồn tại hoặc thể loại đã bị vô hiệu hóa.
     - `UnitPrice > 0` → fail nếu `<= 0`.
     - `InitialStock >= 0` → fail nếu `< 0`.
     - `LowStockThreshold >= 0` → fail nếu `< 0`.
   - **Thành công:** Trả `BookDto` với `Id > 0`, `CategoryName` khớp tên thể loại, `StockQuantity == InitialStock`, `IsLowStock == (StockQuantity <= LowStockThreshold)`, `IsActive == true`, tồn tại bền vững khi mở lại DB SQLite mới.
2. **`UpdateBookAsync(actor, request)`:**
   - Chỉ `Admin`; `request == null` hoặc `request.Id <= 0` hoặc không tồn tại sách → fail.
   - Validate tương tự tạo mới (`Isbn`, `Title`, `Author`, `UnitPrice > 0`, `LowStockThreshold >= 0`); chống trùng `Isbn` với sách **khác** (`Id != request.Id`).
   - Nếu đổi sang `CategoryId` mới: thể loại mới phải tồn tại và `IsActive == true`; nếu giữ nguyên `CategoryId` hiện tại của sách thì hợp lệ miễn thể loại đó tồn tại.
   - **Bảo toàn tồn kho:** `UpdateBookAsync` **KHÔNG** làm thay đổi `StockQuantity` hiện tại của sách; tính lại `IsLowStock = (StockQuantity <= LowStockThreshold)`.
3. **`SetBookActiveAsync(actor, bookId, isActive)`:**
   - Chỉ `Admin`; `bookId <= 0` hoặc không tồn tại → fail; cập nhật `IsActive` thành công.

### AC-04: Tra cứu & Tìm kiếm nhanh Sách (`IBookService`)
1. Mọi hàm đọc (`GetBookByIdAsync`, `GetBookByIsbnAsync`, `SearchBooksAsync`) cho phép cả `Admin` và `Cashier` đã đăng nhập; `actor == null` → fail.
2. `GetBookByIdAsync(actor, bookId)`: không tồn tại → fail; tồn tại → trả `BookDto` kèm `CategoryName` và `IsLowStock`.
3. `GetBookByIsbnAsync(actor, isbn)`: trim & không phân biệt hoa/thường; `isbn` null/rỗng/không tồn tại → fail.
4. `SearchBooksAsync(actor, filter = null)`:
   - Nếu `filter == null`: tương đương `new BookSearchFilter()` (`IncludeInactive = false`, `LowStockOnly = false`).
   - `Keyword` (sau trim, nếu không rỗng): lọc các sách có `Isbn` HOẶC `Title` HOẶC `Author` chứa chuỗi con `Keyword` (không phân biệt hoa/thường).
   - `CategoryId`: nếu có giá trị thì chỉ trả sách thuộc `CategoryId` đó.
   - `IncludeInactive`: `false` chỉ trả `IsActive == true`; `true` trả cả active lẫn inactive.
   - `LowStockOnly`: `true` chỉ trả sách có `StockQuantity <= LowStockThreshold`.
   - Sắp xếp tăng dần theo `Title` (không phân biệt hoa/thường), sau đó theo `Id` tăng dần.

### AC-05: Giao diện WPF (Dev thực hiện & kiểm thử thủ công)
- Thêm tab **Sách & Thể loại** trên `MainWindow` (MVVM, `async/await` không block UI):
  - Thanh tìm kiếm nhanh theo từ khóa (ISBN/Tên/Tác giả), bộ lọc Thể loại và checkbox "Chỉ hiện sách sắp hết hàng" (dùng cho cả `Admin` và `Cashier`).
  - Biểu mẫu Thêm/Sửa/Ngừng kinh doanh Sách và Thêm/Sửa Thể loại chỉ mở cho `Admin` (`Cashier` chỉ xem & tra cứu).

## 4. Ví dụ Vào → Ra cụ thể (gồm biên & lỗi)
| Tình huống | Đầu vào | Kết quả mong đợi |
|---|---|---|
| Tạo thể loại hợp lệ (`Admin`) | `CreateCategoryAsync(admin, new("  Văn học ", "Tiểu thuyết"))` | `Succeeded = true`, `Name = "Văn học"`, `IsActive = true` |
| Trùng thể loại khác hoa thường | Tạo `"Văn học"` rồi tạo `"VĂN HỌC"` | Lần 2 `Succeeded = false` |
| `Cashier` đòi tạo thể loại / sách | `CreateCategoryAsync(cashier, ...)` / `CreateBookAsync(cashier, ...)` | `Succeeded = false` |
| Tạo sách giá `<= 0` hoặc tồn kho `< 0` | `UnitPrice = 0` hoặc `InitialStock = -1` | `Succeeded = false` |
| Tạo sách thuộc thể loại đã khóa | Category `IsActive = false` → `CreateBookAsync` | `Succeeded = false` |
| Trùng ISBN khác hoa thường | Tạo `"978-604-1"` rồi tạo `"978-604-1"` hoặc `"isbn-abc"` / `"ISBN-ABC"` | Lần 2 `Succeeded = false` |
| Biên `IsLowStock` | `StockQuantity = 5, LowStockThreshold = 5` vs `StockQuantity = 6, LowStockThreshold = 5` | `IsLowStock = true` vs `IsLowStock = false` |
| Cập nhật sách không làm mất tồn kho | Sách tồn `12`, gọi `UpdateBookAsync` đổi giá & hạ `LowStockThreshold = 15` | `StockQuantity` vẫn là `12`, `IsLowStock = true` |
| Tìm kiếm theo ISBN/Tên/Tác giả | `SearchBooksAsync(cashier, new(Keyword: "nguyen nhat anh"))` | Trả đúng sách có tác giả khớp không phân biệt hoa thường |
| Ẩn sách ngừng kinh doanh mặc định | `SetBookActiveAsync(admin, id, false)` → `SearchBooksAsync(cashier)` vs `IncludeInactive = true` | Mặc định không thấy; `IncludeInactive = true` có thấy |
| `CreateForSqlite("   ")` | Chuỗi kết nối rỗng/khoảng trắng | Ném `ArgumentException` (`ParamName = "connectionString"`) |

## 5. Báo cáo bị ảnh hưởng (Living Report)
Dev cập nhật dữ liệu kỹ thuật thô (KHÔNG sửa `docs/report/MAP.md`) vào:
- `docs/report/report2-design.md`: Bổ sung bảng `Categories`, `Books` và sơ đồ ERD quan hệ `Categories (1) -- (N) Books` vào `Database Design`; cập nhật `Class Diagram` phần Catalog.
- `docs/report/report3-development.md`: Cập nhật `Implemented Features` (`FEAT-02`), `Technical Implementation` (EF Core Navigation/Include + Unique Index + WPF Catalog MVVM), `Testing Activities` (số lượng test QA + Unit test pass), và placeholder `[CHÈN HÌNH 3.2: Màn hình Quản lý Sách & Thể loại]`.
