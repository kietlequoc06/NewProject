# SPEC: FEAT-01 — Đăng nhập, Phân quyền (`Admin`/`Cashier`) & Quản lý Nhân viên

## 1. Mục tiêu & Gắn Rubric
- Xây dựng hệ thống xác thực, phân quyền theo vai trò (`Admin` / `Cashier`) và quản lý tài khoản nhân viên lưu trữ bằng **EF Core + SQLite**, kèm màn hình đăng nhập & quản lý nhân viên trên **WPF (MVVM)**.
- **Gắn Rubric:** Nghiệp vụ lõi 40% (OOP, EF Core, WPF, `async/await` không block UI) + Report 2 (Database Design, Use Case/Class Diagram) + Report 3 (Core Feature Development).

## 2. Danh sách File Contract (QA ĐƯỢC PHÉP đọc — CẤM đọc các file cài đặt khác trong `src/`)
- `src/BookstorePOS.Domain/Enums/UserRole.cs`
- `src/BookstorePOS.Domain/Entities/StaffAccount.cs`
- `src/BookstorePOS.Domain/Contracts/Common/OperationResult.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/AuthDtos.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IAuthService.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IStaffService.cs`
- `src/BookstorePOS.Domain/Contracts/Auth/IBookstoreAuthEnvironment.cs`
- `src/BookstorePOS.Infrastructure/AuthModuleFactory.cs`

### Điểm khởi tạo cho Kiểm thử Nghiệm thu (Acceptance Tests)
```csharp
await using var env = AuthModuleFactory.CreateForSqlite($"Data Source={tempDbPath}");
await env.InitializeAsync();
// Sử dụng env.AuthService và env.StaffService để kiểm chứng toàn bộ hành vi End-to-End trên SQLite.
```
- Nếu `connectionString` truyền vào `CreateForSqlite` bị `null`, rỗng hoặc chỉ khoảng trắng: ném `ArgumentException` (`ParamName = "connectionString"`).

## 3. Tiêu chí nghiệm thu (Acceptance Criteria)

### AC-01: Khởi tạo DB & Tài khoản Admin mặc định (`InitializeAsync`)
1. Khi gọi `InitializeAsync()` lần đầu trên CSDL SQLite mới, hệ thống tự tạo lược đồ bảng `StaffAccounts` và seed sẵn 1 tài khoản quản trị mặc định:
   - `Username`: `"admin"`
   - `Password`: `"Admin@123"` (BẮT BUỘC lưu dạng hash có salt, KHÔNG lưu mật khẩu thuần trong DB)
   - `FullName`: `"System Administrator"`
   - `Role`: `UserRole.Admin`
   - `IsActive`: `true`
2. Gọi `InitializeAsync()` nhiều lần liên tiếp phải **idempotent** (không tạo trùng tài khoản `admin`, không lỗi).

### AC-02: Đăng nhập (`IAuthService.LoginAsync`)
1. `Username` được cắt khoảng trắng đầu/cuối và so khớp **không phân biệt hoa/thường** (`"  ADMIN  "` khớp `"admin"`).
2. Mật khẩu so khớp **có phân biệt hoa/thường** (không trim).
3. Nếu `request` là `null`, hoặc `Username`/`Password` bị `null`/rỗng/chỉ khoảng trắng: trả về `AuthResult(Succeeded: false, Session: null, ErrorMessage: <không rỗng>)`.
4. Nếu tài khoản không tồn tại hoặc sai mật khẩu: trả về `AuthResult(Succeeded: false, Session: null, ErrorMessage: <không rỗng>)`.
5. Nếu đúng tên đăng nhập & mật khẩu nhưng `IsActive == false`: từ chối đăng nhập, trả về `AuthResult(Succeeded: false, Session: null, ErrorMessage: <không rỗng, nêu rõ tài khoản bị khóa/vô hiệu hóa>)`.
6. Nếu hợp lệ & đang hoạt động: trả về `AuthResult(Succeeded: true, Session: AuthSession(StaffId > 0, Username, FullName, Role), ErrorMessage: null)`.

### AC-03: Kiểm tra phân quyền (`IAuthService.HasPermission`)
1. `session == null` → `false`.
2. `session.Role == UserRole.Admin` → `true` với cả `UserRole.Admin` lẫn `UserRole.Cashier`.
3. `session.Role == UserRole.Cashier` → `true` với `UserRole.Cashier`, `false` với `UserRole.Admin`.

### AC-04: Tạo tài khoản nhân viên (`IStaffService.CreateStaffAsync`)
1. **Phân quyền:** Chỉ `actor` có `Role == UserRole.Admin` mới được tạo. Nếu `actor == null` hoặc `actor.Role != UserRole.Admin` → `OperationResult.Fail(...)`.
2. **Validate đầu vào:**
   - `request == null` → fail.
   - `Username` sau khi trim phải dài từ `3` đến `50` ký tự và **không chứa khoảng trắng ở giữa** → fail nếu vi phạm.
   - `Password` không `null`/rỗng và dài tối thiểu `6` ký tự → fail nếu vi phạm.
   - `FullName` sau khi trim không rỗng → fail nếu vi phạm.
   - `Role` phải là giá trị hợp lệ của `UserRole` (`Enum.IsDefined`) → fail nếu không hợp lệ.
3. **Không trùng lặp:** Không cho phép tạo tài khoản trùng `Username` (không phân biệt hoa/thường, ví dụ `"Admin"` hoặc `"cashier01"` khi đã có `"CASHIER01"`).
4. **Lưu trữ & Đăng nhập ngay:** Khi thành công, trả về `OperationResult<StaffDto>.Ok(...)` với `Id > 0`, `IsActive = true`, dữ liệu tồn tại bền vững trong SQLite (khởi tạo lại `AuthModuleFactory.CreateForSqlite` trỏ cùng file DB vẫn đăng nhập được bằng tài khoản vừa tạo).

### AC-05: Danh sách nhân viên (`IStaffService.GetAllStaffAsync`)
1. Chỉ `Admin` được xem; `actor == null` hoặc `Cashier` → `OperationResult.Fail(...)`.
2. Trả về danh sách đầy đủ các `StaffDto` sắp xếp tăng dần theo `Id`.

### AC-06: Khóa / Mở khóa nhân viên (`IStaffService.SetStaffActiveAsync`)
1. Chỉ `Admin` được thực hiện; `actor == null` hoặc `Cashier` → `OperationResult.Fail(...)`.
2. **Chống tự khóa:** Admin KHÔNG thể tự vô hiệu hóa chính mình (`isActive == false && actor.StaffId == staffId`) → `OperationResult.Fail(...)`.
3. Nếu `staffId` không tồn tại → `OperationResult.Fail(...)`.
4. Khi khóa thành công (`isActive = false`), nhân viên đó không thể đăng nhập bằng `LoginAsync`; khi mở khóa lại (`isActive = true`), nhân viên đăng nhập lại bình thường.

### AC-07: Giao diện WPF (Dev thực hiện & kiểm thử thủ công)
- Màn hình `LoginWindow` (nhập Username/Password, gọi `LoginAsync` bằng `async/await` không block UI, hiển thị lỗi rõ ràng khi sai).
- Màn hình chính `MainWindow` hiển thị tên & vai trò người đang đăng nhập, nút Đăng xuất, và khu vực Quản lý Nhân viên (tạo mới + khóa/mở khóa) chỉ hiện/cho phép thao tác với `Admin`.

## 4. Ví dụ Vào → Ra cụ thể (gồm biên & lỗi)
| Tình huống | Đầu vào | Kết quả mong đợi |
|---|---|---|
| Đăng nhập Admin mặc định | `LoginAsync(new("admin", "Admin@123"))` | `Succeeded = true`, `Session.Role = UserRole.Admin` |
| Đăng nhập không phân biệt hoa thường & trim | `LoginAsync(new("  ADMIN ", "Admin@123"))` | `Succeeded = true`, `Session.Username = "admin"` |
| Sai hoa/thường mật khẩu | `LoginAsync(new("admin", "admin@123"))` | `Succeeded = false`, `Session = null`, `ErrorMessage != null` |
| Đầu vào rỗng | `LoginAsync(new("", "Admin@123"))` | `Succeeded = false`, `Session = null` |
| Quyền Admin vs Cashier | `HasPermission(adminSession, UserRole.Cashier)` / `HasPermission(cashierSession, UserRole.Admin)` | `true` / `false` |
| Cashier đòi tạo nhân viên | `CreateStaffAsync(cashierSession, new("nv01", "Pass123", "Nguyen A", UserRole.Cashier))` | `Succeeded = false` (không có quyền) |
| Trùng username khác hoa thường | Admin tạo `"Cashier01"` rồi tạo `"cashier01"` | Lần 1 `Succeeded = true`; Lần 2 `Succeeded = false` |
| Username ngắn / mật khẩu ngắn | `Username = "ab"` hoặc `Password = "12345"` | `Succeeded = false` |
| Username có khoảng trắng giữa | `Username = "nv 01"` | `Succeeded = false` |
| Admin tự khóa chính mình | `SetStaffActiveAsync(adminSession, adminSession.StaffId, false)` | `Succeeded = false` |
| Khóa Cashier rồi đăng nhập lại | `SetStaffActiveAsync(adminSession, cashierId, false)` → `LoginAsync` | Khóa `Succeeded = true`; `LoginAsync` trả về `Succeeded = false` |
| Mở khóa Cashier rồi đăng nhập lại | `SetStaffActiveAsync(adminSession, cashierId, true)` → `LoginAsync` | Mở `Succeeded = true`; `LoginAsync` trả về `Succeeded = true` |
| `CreateForSqlite("")` | Chuỗi kết nối rỗng/khoảng trắng | Ném `ArgumentException` (`ParamName = "connectionString"`) |

## 5. Báo cáo bị ảnh hưởng (Living Report)
Dev cập nhật dữ liệu kỹ thuật thô (KHÔNG sửa `docs/report/MAP.md`) vào:
- `docs/report/report2-design.md`: Bảng `StaffAccounts` trong mục `Database Design` và sơ đồ Class/Use Case phần Auth.
- `docs/report/report3-development.md`: Mục `Implemented Features` (`FEAT-01`), `Technical Implementation` (OOP + EF Core SQLite + Password Hashing + WPF Login MVVM), `Testing Activities` (số lượng test QA + Unit test pass), và placeholder `[CHÈN HÌNH 3.1: Màn hình Đăng nhập & Quản lý Nhân viên]`.
