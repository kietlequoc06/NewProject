# SPEC: FEAT-00 — Smoke Test Khung Dự án & CI Pipeline

## 1. Mục tiêu
Xác nhận toàn bộ vòng đời kỹ thuật của repo hoạt động thông suốt trước khi phát triển tính năng nghiệp vụ:
- Solution `.NET 8` (`BookstorePOS.sln`) gồm Domain, Infrastructure, Application, WPF và 2 project xUnit build thành công.
- 1 hàm nghiệp vụ mẫu tuân theo Contract chạy đúng và có ít nhất 1 test tự động (xUnit) xanh cục bộ lẫn trên GitHub Actions CI.

## 2. Contract (Master đã tạo sẵn stub)
- File interface: `src/BookstorePOS.Domain/Contracts/ISystemHealthChecker.cs`
  ```csharp
  public interface ISystemHealthChecker
  {
      SystemHealthStatus Check(string storeName);
  }
  ```
- File DTO: `src/BookstorePOS.Domain/Contracts/SystemHealthStatus.cs`
  ```csharp
  public sealed record SystemHealthStatus(bool IsHealthy, string StoreName, string Message);
  ```
- File stub cài đặt: `src/BookstorePOS.Application/Services/SystemHealthChecker.cs`

## 3. Tiêu chí nghiệm thu
1. `Check(storeName)` cắt khoảng trắng đầu/cuối của `storeName`.
2. Nếu `storeName` hợp lệ (không `null`, không rỗng/chỉ khoảng trắng): trả về `IsHealthy = true`, `StoreName = <đã trim>`, `Message = "Bookstore POS ready"`.
3. Nếu `storeName` là `null`, rỗng `""`, hoặc chỉ gồm khoảng trắng `"   "`: ném ngoại lệ `ArgumentException` (với `ParamName == "storeName"`).
4. Toàn bộ `dotnet build --configuration Release` và `dotnet test --configuration Release` xanh 100% cục bộ và trên GitHub Actions PR.

## 4. Ví dụ Vào → Ra cụ thể
| Đầu vào (`storeName`) | Kết quả mong đợi |
|---|---|
| `"Nha Sach Minh Khai"` | `SystemHealthStatus(true, "Nha Sach Minh Khai", "Bookstore POS ready")` |
| `"  POS Quay 1  "` | `SystemHealthStatus(true, "POS Quay 1", "Bookstore POS ready")` |
| `""` | Ném `ArgumentException` (`ParamName = "storeName"`) |
| `"   "` | Ném `ArgumentException` (`ParamName = "storeName"`) |
| `null` | Ném `ArgumentException` (`ParamName = "storeName"`) |

## 5. Báo cáo bị ảnh hưởng (Living Report)
- `docs/report/report4-ai-cicd.md` (mục `CI/CD Pipeline Setup` & `Appendix`: ghi nhận kết quả chạy `dotnet test` đầu tiên xác minh pipeline hoạt động).
