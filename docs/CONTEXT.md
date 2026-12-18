# CONTEXT.md — Bối cảnh kỹ thuật & Trạng thái dự án BookstorePOS

## 1. Trạng thái hiện tại
- **Pha hiện tại:** Pha 2 — Triển khai `FEAT-04` (Nhập kho Transaction & Giám sát Cảnh báo Tồn kho nền Đa luồng, `track: full`).
- **Đã hoàn thành:**
  - `FEAT-00` (`T-000`, PR `#1`): Smoke test & CI xanh (`5/5` unit test).
  - `FEAT-01` (`T-001`, `T-002`, PR `#2`): Auth, PBKDF2-SHA256, Staff Management, EF Core SQLite & WPF MVVM (`75/75` test pass).
  - `FEAT-02` (`T-003`, `T-004`, PR `#3`): Categories & Books, tìm kiếm nhanh & tab WPF Sách/Thể loại (`144/144` test pass).
  - `FEAT-03` (`T-005`, `T-006`, PR `#4`): POS Sales, EF Core `Serializable` Transaction + trừ tồn kho nguyên tử & an toàn đồng thời, `ReceiptWindow`, tab Bán hàng POS & Lịch sử Hóa đơn — **196/196 test pass** (`163` Acceptance + `33` Unit).
- **Mốc báo cáo gần nhất:** Report 1 — Project Proposal (`2026-12-24`), đang thiếu MSSV thực tế của 5 thành viên.

## 2. Kiến trúc Solution (`BookstorePOS.sln`) — Clean/Layered Dependency
Chiều phụ thuộc chuẩn (Dependency Inversion Principle): `Domain` ← `Application` ← `Infrastructure` ← `Wpf`.

| Project | Target Framework | Trách nhiệm |
|---|---|---|
| `src/BookstorePOS.Domain` | `net8.0` | Entities (`StaffAccount`, `Category`, `Book`, `SaleOrder`, `SaleOrderItem`, `StockReceipt`, `StockReceiptItem`), Enums, Contracts (Interfaces, DTOs) |
| `src/BookstorePOS.Application` | `net8.0` | Business Services (`AuthService`, `StaffService`, `CategoryService`, `BookService`, `PosOrderService`, `InventoryService`, `LowStockMonitor`), Security, Repository Interfaces |
| `src/BookstorePOS.Infrastructure` | `net8.0` | EF Core 8 `BookstoreDbContext` (`Microsoft.EntityFrameworkCore.Sqlite` 8.0.11), `BookstoreDatabaseInitializer`, Repositories, Composition Root Factories (`AuthModuleFactory`, `CatalogModuleFactory`, `PosModuleFactory`, `InventoryModuleFactory`) |
| `src/BookstorePOS.Wpf` | `net8.0-windows` | Giao diện Desktop WPF theo MVVM (`Views`, `ViewModels`, `Commands`, `Converters`), DB cục bộ tại `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` |
| `tests/BookstorePOS.AcceptanceTests` | `net8.0` | Test nghiệm thu độc lập theo Spec & Contract (xUnit — chỉ QA viết, Dev CẤM sửa) |
| `tests/BookstorePOS.UnitTests` | `net8.0` | Unit test nội bộ (xUnit — Dev viết) |

## 3. Quyết định kỹ thuật đã chốt
1. **Desktop POS thuần:** Chỉ phục vụ nhân viên đứng quầy (`Admin` & `Cashier`), không bán sách online.
2. **Database mặc định:** EF Core 8 + SQLite; dùng chung `BookstoreDatabaseInitializer` (`EnsureCreatedAsync` + `CREATE TABLE/INDEX IF NOT EXISTS` idempotent) để luôn tương thích ngược với DB WPF cục bộ.
3. **Composition Root cho Acceptance Tests:** Mỗi phân hệ mở rộng một Factory (`AuthModuleFactory`, `CatalogModuleFactory`, `PosModuleFactory`, `InventoryModuleFactory`) giúp QA test End-to-End không đọc mã cài đặt `src/` và giữ tương thích ngược 100%.
4. **Tính toàn vẹn Transaction & Đồng thời (`FEAT-03`, `FEAT-04`):** Cả trừ tồn kho POS lẫn cộng tồn kho Nhập kho dùng EF Core Transaction + cập nhật tồn kho nguyên tử + khóa ghi theo đường dẫn SQLite (`SemaphoreSlim`) đảm bảo không âm kho và không mất cập nhật.
5. **Multithreading (`FEAT-04`):** `ILowStockMonitor` chạy định kỳ bằng `PeriodicTimer` + `CancellationToken` + snapshot an toàn luồng và cập nhật UI WPF qua `Dispatcher.InvokeAsync`.
6. **AI tích hợp (`FEAT-05`):** Gọi Gemini API (`GEMINI_API_KEY` từ `.env`) kèm fallback nội bộ theo lịch sử hóa đơn khi offline, chạy `async/await`.

## 4. Rủi ro & Điểm cần kiểm tra (`[CẦN KIỂM TRA]`)
- MSSV của 5 thành viên nhóm đang để `[TODO: MSSV]` trong `docs/PROJECT.md` và `docs/report/report1-proposal.md`.
- Xác nhận lại với giảng viên về việc dùng SQLite thay SQL Server và ngôn ngữ UI (Tiếng Việt / Tiếng Anh).
