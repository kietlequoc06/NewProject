# CONTEXT.md — Bối cảnh kỹ thuật & Trạng thái dự án BookstorePOS

## 1. Trạng thái hiện tại
- **Pha hiện tại:** Đóng gói cuối kỳ — Toàn bộ tính năng (`FEAT-01..07`), CI/CD (`CICD-01`, PR `#8`), và 4 file báo cáo Markdown (`report1..4.md` + `full_report.md`) đã sẵn sàng để điền MSSV, chèn ảnh chụp màn hình và xuất 4 file `.docx`.
- **Đã hoàn thành (5/5 Must + 2/2 Should — 391/391 test xanh):**
  - `FEAT-00` (`T-000`, PR `#1`): Smoke test & CI xanh (`5/5` unit test).
  - `FEAT-01` (`T-001`, `T-002`, PR `#2`): Auth, PBKDF2-SHA256, Staff Management, EF Core SQLite & WPF MVVM (`75/75` test pass).
  - `FEAT-02` (`T-003`, `T-004`, PR `#3`): Categories & Books, tìm kiếm nhanh & tab WPF Sách/Thể loại (`144/144` test pass).
  - `FEAT-03` (`T-005`, `T-006`, PR `#4`): POS Sales, EF Core `Serializable` Transaction + trừ tồn kho nguyên tử & an toàn đồng thời, `ReceiptWindow` (`196/196` test pass).
  - `FEAT-04` (`T-007`, `T-008`, PR `#5`): Inventory Receipts Transaction + `SqliteWriteLockRegistry` dùng chung + `LowStockMonitor` đa luồng (`244/244` test pass).
  - `FEAT-05` & `FEAT-07` (`T-009`, `T-010`, PR `#6`): Trợ lý AI (`GeminiRestAiClient` + Anti-Hallucination Guardrail + Local Fallback 4 tín hiệu) & Tab Phân tích Xu hướng doanh thu (`320/320` test pass).
  - `FEAT-06` (`T-011`, `T-012`, PR `#7`): Quản lý Khách hàng Thành viên, chuẩn hóa SĐT, tích điểm/đổi điểm nguyên tử trong cùng transaction POS & lịch sử mua — **391/391 test pass** (`310` Acceptance + `81` Unit).
- **Mốc báo cáo gần nhất:** Report 1 — Project Proposal (`2026-12-24`), còn thiếu MSSV thực tế của 5 thành viên.

## 2. Kiến trúc Solution (`BookstorePOS.sln`) — Clean/Layered Dependency
Chiều phụ thuộc chuẩn (Dependency Inversion Principle): `Domain` ← `Application` ← `Infrastructure` ← `Wpf`.

| Project | Target Framework | Trách nhiệm |
|---|---|---|
| `src/BookstorePOS.Domain` | `net8.0` | Entities (9 bảng hoàn chỉnh), Enums (`UserRole`, `PaymentMethod`, `RecommendationSource`), Contracts (Interfaces, DTOs) |
| `src/BookstorePOS.Application` | `net8.0` | Business Services (`Auth`, `Staff`, `Category`, `Book`, `PosOrder`, `Inventory`, `LowStockMonitor`, `AiAssistant`, `Customer`), Security, Repository Interfaces |
| `src/BookstorePOS.Infrastructure` | `net8.0` | EF Core 8 `BookstoreDbContext` (`Microsoft.EntityFrameworkCore.Sqlite` 8.0.11), `BookstoreDatabaseInitializer`, `SqliteWriteLockRegistry`, Repositories, `GeminiRestAiClient`, Composition Root Factories (`Auth`, `Catalog`, `Pos`, `Inventory`, `Ai`, `Customer`) |
| `src/BookstorePOS.Wpf` | `net8.0-windows` | Giao diện Desktop WPF theo MVVM (7 tab chức năng đầy đủ), DB cục bộ tại `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` |
| `tests/BookstorePOS.AcceptanceTests` | `net8.0` | 310 test nghiệm thu độc lập theo Spec & Contract (xUnit — chỉ QA viết, Dev CẤM sửa) |
| `tests/BookstorePOS.UnitTests` | `net8.0` | 81 unit test nội bộ (xUnit — Dev viết) |

## 3. Quyết định kỹ thuật đã chốt
1. **Desktop POS thuần:** Chỉ phục vụ nhân viên đứng quầy (`Admin` & `Cashier`), không bán sách online.
2. **Database mặc định:** EF Core 8 + SQLite 9 bảng (3NF); `BookstoreDatabaseInitializer` idempotent đảm bảo tương thích ngược với DB WPF cục bộ.
3. **Tính toàn vẹn Transaction & Multithreading:** `SqliteWriteLockRegistry` + EF Core `Serializable` Transaction + cập nhật nguyên tử cho tồn kho & điểm thành viên; `LowStockMonitor` dùng `PeriodicTimer` + `CancellationToken` + `Dispatcher.InvokeAsync`.
4. **AI tích hợp an toàn (`FEAT-05`):** `GeminiRestAiClient` (đọc `.env`/biến môi trường, gửi key qua header `x-goog-api-key`) + Anti-Hallucination Guardrail + Local Fallback 4 tín hiệu.
5. **CI/CD (`CICD-01`):** GitHub Actions `windows-latest`: `build-and-test` (391/391 tests + `.trx` artifact) → `publish-wpf` (`dotnet publish win-x64` + `BookstorePOS-win-x64` artifact).

## 4. Rủi ro & Điểm cần kiểm tra (`[CẦN KIỂM TRA]`)
- MSSV của 5 thành viên nhóm đang để `[TODO: MSSV]` trong `docs/PROJECT.md` và `docs/report/report1-proposal.md`.
- Xác nhận lại với giảng viên về việc dùng SQLite thay SQL Server và ngôn ngữ UI (Tiếng Việt / Tiếng Anh).
