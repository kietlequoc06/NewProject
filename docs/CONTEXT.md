# CONTEXT.md — Bối cảnh kỹ thuật & Trạng thái dự án BookstorePOS

## 1. Trạng thái hiện tại
- **Pha hiện tại:** Pha 1 — Triển khai tính năng lõi `FEAT-02` (Quản lý Sách & Thể loại + tìm kiếm nhanh, `track: full`).
- **Đã hoàn thành:**
  - `FEAT-00` (`T-000`, PR `#1`): Smoke test & CI xanh (`5/5` unit test).
  - `FEAT-01` (`T-001`, `T-002`, PR `#2`): EF Core 8 + SQLite (`BookstoreDbContext`, `StaffAccounts`), PBKDF2-SHA256 password hashing, `AuthService`, `StaffService`, WPF MVVM `LoginWindow`/`MainWindow` (`75/75` test pass: `54` Acceptance + `21` Unit).
- **Mốc báo cáo gần nhất:** Report 1 — Project Proposal (`2026-12-24`), đang thiếu MSSV thực tế của 5 thành viên.

## 2. Kiến trúc Solution (`BookstorePOS.sln`) — Clean/Layered Dependency
Chiều phụ thuộc chuẩn (Dependency Inversion Principle): `Domain` ← `Application` ← `Infrastructure` ← `Wpf`.

| Project | Target Framework | Trách nhiệm |
|---|---|---|
| `src/BookstorePOS.Domain` | `net8.0` | Entities (`StaffAccount`, `Category`, `Book`), Enums, Contracts (Interfaces, DTOs) |
| `src/BookstorePOS.Application` | `net8.0` | Business Services, Security (`Pbkdf2PasswordHasher`), Repository Interfaces |
| `src/BookstorePOS.Infrastructure` | `net8.0` | EF Core 8 `BookstoreDbContext` (`Microsoft.EntityFrameworkCore.Sqlite` 8.0.11), Repositories, Composition Root Factories (`AuthModuleFactory`, `CatalogModuleFactory`) |
| `src/BookstorePOS.Wpf` | `net8.0-windows` | Giao diện Desktop WPF theo MVVM (`Views`, `ViewModels`, `Commands`, `Converters`), DB cục bộ tại `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` |
| `tests/BookstorePOS.AcceptanceTests` | `net8.0` | Test nghiệm thu độc lập theo Spec & Contract (xUnit — chỉ QA viết, Dev CẤM sửa) |
| `tests/BookstorePOS.UnitTests` | `net8.0` | Unit test nội bộ (xUnit — Dev viết) |

## 3. Quyết định kỹ thuật đã chốt
1. **Desktop POS thuần:** Chỉ phục vụ nhân viên đứng quầy (`Admin` & `Cashier`), không bán sách online.
2. **Database mặc định:** EF Core 8 + SQLite (chạy ngay trên máy cục bộ và CI `windows-latest`; file DB runtime của WPF nằm ở `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` để không bẩn repo Git).
3. **Composition Root cho Acceptance Tests:** Mỗi phân hệ mở rộng một Factory (`AuthModuleFactory`, `CatalogModuleFactory`...) giúp QA test End-to-End không đọc mã cài đặt `src/` và giữ tương thích ngược 100% với các bộ test trước.
4. **Bảo toàn tồn kho sách:** `UpdateBookAsync` không ghi đè trực tiếp `StockQuantity`; tồn kho chỉ biến động qua tạo sách ban đầu (`InitialStock`), bán hàng POS (`FEAT-03`) và nhập kho (`FEAT-04`).
5. **AI tích hợp (`FEAT-05`):** Gọi Gemini API (`GEMINI_API_KEY` từ `.env`) kèm fallback nội bộ theo lịch sử hóa đơn khi offline, chạy `async/await`.

## 4. Rủi ro & Điểm cần kiểm tra (`[CẦN KIỂM TRA]`)
- MSSV của 5 thành viên nhóm đang để `[TODO: MSSV]` trong `docs/PROJECT.md` và `docs/report/report1-proposal.md`.
- Xác nhận lại với giảng viên về việc dùng SQLite thay SQL Server và ngôn ngữ UI (Tiếng Việt / Tiếng Anh).
