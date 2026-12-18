# CONTEXT.md — Bối cảnh kỹ thuật & Trạng thái dự án BookstorePOS

## 1. Trạng thái hiện tại
- **Pha hiện tại:** Pha 2 — Triển khai nghiệp vụ trọng tâm `FEAT-03` (Bán hàng tại quầy POS, Transaction trừ tồn kho nguyên tử & Xuất hóa đơn, `track: full`).
- **Đã hoàn thành:**
  - `FEAT-00` (`T-000`, PR `#1`): Smoke test & CI xanh (`5/5` unit test).
  - `FEAT-01` (`T-001`, `T-002`, PR `#2`): Auth, PBKDF2-SHA256, Staff Management, EF Core SQLite & WPF MVVM (`75/75` test pass).
  - `FEAT-02` (`T-003`, `T-004`, PR `#3`): Categories & Books (quan hệ 1–N, unique index, tìm kiếm đa tiêu chí, bảo toàn tồn kho, nâng cấp DB cũ an toàn, tab WPF Sách & Thể loại) — **144/144 test pass** (`119` Acceptance + `25` Unit).
- **Mốc báo cáo gần nhất:** Report 1 — Project Proposal (`2026-12-24`), đang thiếu MSSV thực tế của 5 thành viên.

## 2. Kiến trúc Solution (`BookstorePOS.sln`) — Clean/Layered Dependency
Chiều phụ thuộc chuẩn (Dependency Inversion Principle): `Domain` ← `Application` ← `Infrastructure` ← `Wpf`.

| Project | Target Framework | Trách nhiệm |
|---|---|---|
| `src/BookstorePOS.Domain` | `net8.0` | Entities (`StaffAccount`, `Category`, `Book`, `SaleOrder`, `SaleOrderItem`), Enums (`UserRole`, `PaymentMethod`), Contracts (Interfaces, DTOs) |
| `src/BookstorePOS.Application` | `net8.0` | Business Services (`AuthService`, `StaffService`, `CategoryService`, `BookService`, `PosOrderService`), Security, Repository Interfaces |
| `src/BookstorePOS.Infrastructure` | `net8.0` | EF Core 8 `BookstoreDbContext` (`Microsoft.EntityFrameworkCore.Sqlite` 8.0.11), `BookstoreDatabaseInitializer`, Repositories, Composition Root Factories (`AuthModuleFactory`, `CatalogModuleFactory`, `PosModuleFactory`) |
| `src/BookstorePOS.Wpf` | `net8.0-windows` | Giao diện Desktop WPF theo MVVM (`Views`, `ViewModels`, `Commands`, `Converters`), DB cục bộ tại `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` |
| `tests/BookstorePOS.AcceptanceTests` | `net8.0` | Test nghiệm thu độc lập theo Spec & Contract (xUnit — chỉ QA viết, Dev CẤM sửa) |
| `tests/BookstorePOS.UnitTests` | `net8.0` | Unit test nội bộ (xUnit — Dev viết) |

## 3. Quyết định kỹ thuật đã chốt
1. **Desktop POS thuần:** Chỉ phục vụ nhân viên đứng quầy (`Admin` & `Cashier`), không bán sách online.
2. **Database mặc định:** EF Core 8 + SQLite; dùng chung `BookstoreDatabaseInitializer` (`EnsureCreatedAsync` + `CREATE TABLE/INDEX IF NOT EXISTS` idempotent) để luôn tương thích ngược với DB WPF cục bộ.
3. **Composition Root cho Acceptance Tests:** Mỗi phân hệ mở rộng một Factory (`AuthModuleFactory`, `CatalogModuleFactory`, `PosModuleFactory`) giúp QA test End-to-End không đọc mã cài đặt `src/` và giữ tương thích ngược 100%.
4. **Tính toàn vẹn giao dịch POS (`FEAT-03`):** Trừ tồn kho + tạo `SaleOrder`/`SaleOrderItems` chạy trong EF Core Transaction nguyên tử (all-or-nothing), chụp snapshot ISBN/Tên/Đơn giá tại thời điểm bán, đảm bảo không âm kho khi nhiều thu ngân bán đồng thời.
5. **AI tích hợp (`FEAT-05`):** Gọi Gemini API (`GEMINI_API_KEY` từ `.env`) kèm fallback nội bộ theo lịch sử hóa đơn khi offline, chạy `async/await`.

## 4. Rủi ro & Điểm cần kiểm tra (`[CẦN KIỂM TRA]`)
- MSSV của 5 thành viên nhóm đang để `[TODO: MSSV]` trong `docs/PROJECT.md` và `docs/report/report1-proposal.md`.
- Xác nhận lại với giảng viên về việc dùng SQLite thay SQL Server và ngôn ngữ UI (Tiếng Việt / Tiếng Anh).
