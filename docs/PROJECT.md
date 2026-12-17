# Đề tài Dự án: Hệ thống Quản lý Nhà sách tại Quầy (PROJECT.md)

## 1. Tên đề tài
- **Tiếng Anh (cho báo cáo):** Bookstore Counter POS & Management System (Desktop Application)
- **Tiếng Việt:** Hệ thống Quản lý Nhà sách (Ứng dụng Desktop cho nhân viên đứng quầy)

## 2. Mục tiêu & Phạm vi
### Trong phạm vi (In-Scope)
Ứng dụng Desktop Windows hỗ trợ nhân viên thu ngân và quản lý nhà sách vận hành trực tiếp tại quầy:
- **2 vai trò người dùng:**
  - `Admin` (Quản lý): toàn quyền quản trị tài khoản, sách/thể loại, nhập kho, khách hàng, báo cáo doanh thu & phân tích xu hướng AI.
  - `Cashier` (Nhân viên thu ngân): bán hàng tại quầy (POS), tra cứu sách, xem gợi ý sách từ AI để tư vấn khách, quản lý khách hàng thành viên cơ bản, xem hóa đơn do mình lập.
- **Nghiệp vụ cốt lõi:** Quản lý danh mục sách & tồn kho, Bán hàng tại quầy & xuất hóa đơn, Nhập hàng & cảnh báo sắp hết hàng, Quản lý khách hàng thành viên, Thống kê doanh thu, và Trợ lý AI gợi ý sách tại quầy.

### Ngoài phạm vi (Out-of-Scope)
- Không xây dựng website bán sách online / thương mại điện tử cho khách tự đặt hàng từ xa.
- Không tích hợp cổng thanh toán trực tuyến (VNPay/MoMo/thẻ ngân hàng thật) — chỉ ghi nhận phương thức thanh toán tại quầy (Tiền mặt / Chuyển khoản / Thẻ).
- Không hỗ trợ đồng bộ đa chi nhánh thời gian thực qua cloud.

## 3. Thành viên nhóm & Vai trò dự kiến
> Cập nhật MSSV thực tế tại các mục `[TODO: MSSV]` trước khi xuất Report 1.

| STT | MSSV | Họ và tên | Vai trò dự kiến |
|---|---|---|---|
| 1 | `[TODO: MSSV]` | Lê Quốc Kiệt | Team Leader / Kiến trúc hệ thống, CI/CD & Tích hợp |
| 2 | `[TODO: MSSV]` | Lê Thanh Nhiều | Developer — Nghiệp vụ POS Bán hàng & Nhập kho |
| 3 | `[TODO: MSSV]` | Nguyễn Văn Phước Hậu | Developer — Database (EF Core), Sách/Thể loại & Phân quyền |
| 4 | `[TODO: MSSV]` | Cu Tí | Developer — Giao diện WPF, Khách hàng & Thống kê |
| 5 | `[TODO: MSSV]` | Cu Tèo | Developer — Tích hợp AI & Kiểm thử tự động (xUnit) |

## 4. Danh sách Tính năng (MoSCoW) gắn Rubric
### Must Have (Bắt buộc — Không cắt)
| Mã | Tính năng | Gắn Rubric | Mốc báo cáo |
|---|---|---|---|
| `FEAT-01` | Đăng nhập, Phân quyền (`Admin`/`Cashier`) & Quản lý nhân viên | Lõi 40% (OOP, EF Core, WPF) | Report 2, 3 |
| `FEAT-02` | Quản lý Sách & Thể loại (CRUD, tìm nhanh theo ISBN/tên/tác giả, trạng thái tồn kho) | Lõi 40% (EF Core, WPF) | Report 2, 3 |
| `FEAT-03` | Bán hàng tại quầy POS (giỏ hàng, chiết khấu, kiểm tra & trừ tồn kho nguyên tử trong transaction, lưu & xuất hóa đơn) | Lõi 40% (Nghiệp vụ chính) | Report 2, 3 |
| `FEAT-04` | Nhập kho & Cảnh báo sách sắp hết hàng (phiếu nhập cộng tồn kho + tác vụ bất đồng bộ/Multithreading theo dõi tồn kho thấp) | Lõi 40% (EF Core, Multithreading) | Report 3 |
| `FEAT-05` | Trợ lý AI gợi ý sách tại quầy (tư vấn sách theo yêu cầu khách / gợi ý sách mua kèm dựa trên giỏ hàng qua Gemini API + fallback nội bộ theo lịch sử hóa đơn khi offline, chạy bất đồng bộ) | AI 20% + Multithreading | Report 4 |

### Should Have (Nên có — Làm ngay sau Must)
| Mã | Tính năng | Gắn Rubric | Mốc báo cáo |
|---|---|---|---|
| `FEAT-06` | Quản lý Khách hàng thành viên (CRUD, tra cứu theo SĐT, tích điểm & xem lịch sử mua) | Lõi 40% | Report 3 |
| `FEAT-07` | Thống kê doanh thu & Tóm tắt xu hướng bán chạy (lọc theo ngày/tháng, top sách bán chạy, tóm tắt AI cho Admin) | Lõi 40% + AI 20% | Report 3, 4 |

### Could Have (Cắt bỏ trước nếu sắp trễ)
| Mã | Tính năng | Gắn Rubric | Ghi chú |
|---|---|---|---|
| `FEAT-08` | Xuất hóa đơn & báo cáo ra file CSV/PDF định dạng đẹp; xử lý đổi trả hóa đơn | Điểm cộng UX | Cắt đầu tiên nếu trễ |
| `FEAT-09` | Phím tắt thu ngân & bộ lọc nâng cao | Điểm cộng UX | Cắt đầu tiên nếu trễ |

## 5. Kiến trúc & Ngăn xếp Kỹ thuật đề xuất
- **Solution structure (`BookstorePOS.sln`):**
  - `src/BookstorePOS.Domain`: Entities, Enums, Interfaces/Contracts (thuần OOP, không phụ thuộc UI/DB).
  - `src/BookstorePOS.Infrastructure`: `BookstoreDbContext` (EF Core + SQLite), Migrations, Repositories, Seed data.
  - `src/BookstorePOS.Application`: Services nghiệp vụ (Auth, Book, Order/POS, Inventory, Customer, Report, AI Recommendation + Fallback).
  - `src/BookstorePOS.Wpf`: Giao diện Desktop WPF theo mẫu MVVM (`ViewModels`, `Views`, `Commands`, `Converters`).
  - `tests/BookstorePOS.AcceptanceTests`: Test nghiệm thu độc lập (xUnit) kiểm chứng theo Spec & Contract (QA viết).
  - `tests/BookstorePOS.UnitTests`: Test nội bộ (xUnit) cho dịch vụ & ViewModel (Dev bổ sung).
- **CI/CD tối thiểu (GitHub Actions trên `windows-latest`):**
  1. `dotnet restore`
  2. `dotnet build --configuration Release --no-restore` (build toàn bộ solution kể cả WPF)
  3. `dotnet test --configuration Release --no-build` (chạy toàn bộ test nghiệm thu + unit test bằng SQLite in-memory/temp DB, không cần cài SQL Server trên runner)
  4. (Ở Tuần 4 / Report 4) Thêm bước `dotnet publish` đóng gói bản chạy thử làm Artifact trên GitHub Actions.

## 6. Ngưỡng cắt giảm khi trễ tiến độ
- Nếu kết thúc **Tuần 2 (`2026-12-31`)** chưa chốt xong thiết kế & `FEAT-01/02`: cắt ngay `FEAT-08`, `FEAT-09`.
- Nếu kết thúc **Tuần 3 (`2027-01-07`)** chưa xong toàn bộ `Should`: giữ trọn 5 tính năng **Must** (`FEAT-01` → `FEAT-05`) chạy mượt + CI xanh + đủ 4 báo cáo; giảm `FEAT-07` về bảng thống kê cơ bản (không cần biểu đồ phức tạp).
