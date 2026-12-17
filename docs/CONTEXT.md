# CONTEXT.md — Bối cảnh kỹ thuật & Trạng thái dự án BookstorePOS

## 1. Trạng thái hiện tại
- **Pha hiện tại:** Pha 1 — Triển khai tính năng lõi đầu tiên `FEAT-01` (Đăng nhập, Phân quyền & Quản lý nhân viên, `track: full`).
- **Đã hoàn thành:** Pha 0 & `T-000` (`FEAT-00`, PR `#1` đã merge vào `main`, CI xanh với 5/5 unit test).
- **Mốc báo cáo gần nhất:** Report 1 — Project Proposal (`2026-12-24`), đang thiếu MSSV thực tế của 5 thành viên.

## 2. Kiến trúc Solution (`BookstorePOS.sln`) — Clean/Layered Dependency
Chiều phụ thuộc chuẩn (Dependency Inversion Principle): `Domain` ← `Application` ← `Infrastructure` ← `Wpf`.

| Project | Target Framework | Trách nhiệm |
|---|---|---|
| `src/BookstorePOS.Domain` | `net8.0` | Entities, Enums, Contracts (Interfaces, DTOs) — không phụ thuộc UI/DB |
| `src/BookstorePOS.Application` | `net8.0` | Business Services & Repository Interfaces (phụ thuộc `Domain`) |
| `src/BookstorePOS.Infrastructure` | `net8.0` | EF Core 8 `BookstoreDbContext`, SQLite provider, Repositories, Seed & Composition Root Factories (phụ thuộc `Domain`, `Application`) |
| `src/BookstorePOS.Wpf` | `net8.0-windows` | Giao diện Desktop WPF theo MVVM (`Views`, `ViewModels`, `Commands`, `Converters`) |
| `tests/BookstorePOS.AcceptanceTests` | `net8.0` | Test nghiệm thu độc lập theo Spec & Contract (xUnit — chỉ QA viết, Dev CẤM sửa) |
| `tests/BookstorePOS.UnitTests` | `net8.0` | Unit test nội bộ & smoke test (xUnit — Dev viết) |

## 3. Quyết định kỹ thuật đã chốt
1. **Desktop POS thuần:** Chỉ phục vụ nhân viên đứng quầy (`Admin` & `Cashier`), không bán sách online.
2. **Database mặc định:** EF Core 8 + SQLite (chạy ngay không cần SQL Server LocalDB trên máy cục bộ và CI `windows-latest`; tách lớp sẵn để dễ đổi provider nếu trường yêu cầu).
3. **Composition Root cho Acceptance Tests:** `AuthModuleFactory.CreateForSqlite(connectionString)` trả về `IBookstoreAuthEnvironment` giúp QA test End-to-End không cần đọc mã cài đặt `src/`.
4. **AI tích hợp (`FEAT-05`):** Gọi Gemini API (`GEMINI_API_KEY` từ `.env`) kèm **fallback nội bộ** theo lịch sử mua / thể loại sách khi offline hoặc chưa cấu hình key, luôn chạy bất đồng bộ (`async/await`) để không đơ UI WPF.
5. **CI/CD:** GitHub Actions chạy trên `windows-latest` (`restore -> build Release -> test Release`).

## 4. Rủi ro & Điểm cần kiểm tra (`[CẦN KIỂM TRA]`)
- MSSV của 5 thành viên nhóm đang để `[TODO: MSSV]` trong `docs/PROJECT.md` và `docs/report/report1-proposal.md`.
- Xác nhận lại với giảng viên về việc dùng SQLite thay SQL Server và ngôn ngữ UI (Tiếng Việt / Tiếng Anh).
