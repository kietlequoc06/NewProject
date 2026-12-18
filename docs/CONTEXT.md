# CONTEXT.md — Bối cảnh kỹ thuật & Trạng thái dự án BookstorePOS

## 1. Trạng thái hiện tại
- **Pha hiện tại:** Pha 3 (Integration & AI) — Triển khai tính năng Must cuối cùng **`FEAT-05`** (Trợ lý AI gợi ý sách tại quầy & Phân tích xu hướng bán hàng: Gemini API + Anti-Hallucination Guardrail + Local Fallback, `track: full`).
- **Đã hoàn thành (4/5 tính năng Must):**
  - `FEAT-00` (`T-000`, PR `#1`): Smoke test & CI xanh (`5/5` unit test).
  - `FEAT-01` (`T-001`, `T-002`, PR `#2`): Auth, PBKDF2-SHA256, Staff Management, EF Core SQLite & WPF MVVM (`75/75` test pass).
  - `FEAT-02` (`T-003`, `T-004`, PR `#3`): Categories & Books, tìm kiếm nhanh & tab WPF Sách/Thể loại (`144/144` test pass).
  - `FEAT-03` (`T-005`, `T-006`, PR `#4`): POS Sales, EF Core `Serializable` Transaction + trừ tồn kho nguyên tử & an toàn đồng thời, `ReceiptWindow` (`196/196` test pass).
  - `FEAT-04` (`T-007`, `T-008`, PR `#5`): Inventory Receipts Transaction + `SqliteWriteLockRegistry` dùng chung + `LowStockMonitor` đa luồng (`PeriodicTimer` + `CancellationToken` + `Dispatcher.InvokeAsync`) — **244/244 test pass** (`206` Acceptance + `38` Unit).
- **Mốc báo cáo gần nhất:** Report 1 — Project Proposal (`2026-12-24`), đang thiếu MSSV thực tế của 5 thành viên.

## 2. Kiến trúc Solution (`BookstorePOS.sln`) — Clean/Layered Dependency
Chiều phụ thuộc chuẩn (Dependency Inversion Principle): `Domain` ← `Application` ← `Infrastructure` ← `Wpf`.

| Project | Target Framework | Trách nhiệm |
|---|---|---|
| `src/BookstorePOS.Domain` | `net8.0` | Entities (7 bảng), Enums (`UserRole`, `PaymentMethod`, `RecommendationSource`), Contracts (Interfaces, DTOs) |
| `src/BookstorePOS.Application` | `net8.0` | Business Services (`Auth`, `Staff`, `Category`, `Book`, `PosOrder`, `Inventory`, `LowStockMonitor`, `AiAssistant`), Security, Repository Interfaces |
| `src/BookstorePOS.Infrastructure` | `net8.0` | EF Core 8 `BookstoreDbContext` (`Microsoft.EntityFrameworkCore.Sqlite` 8.0.11), `BookstoreDatabaseInitializer`, `SqliteWriteLockRegistry`, Repositories, `GeminiRestAiClient`, Composition Root Factories (`Auth`, `Catalog`, `Pos`, `Inventory`, `Ai`) |
| `src/BookstorePOS.Wpf` | `net8.0-windows` | Giao diện Desktop WPF theo MVVM (`Views`, `ViewModels`, `Commands`, `Converters`), DB cục bộ tại `%LOCALAPPDATA%\BookstorePOS\bookstore_pos.db` |
| `tests/BookstorePOS.AcceptanceTests` | `net8.0` | Test nghiệm thu độc lập theo Spec & Contract (xUnit — chỉ QA viết, Dev CẤM sửa) |
| `tests/BookstorePOS.UnitTests` | `net8.0` | Unit test nội bộ (xUnit — Dev viết) |

## 3. Quyết định kỹ thuật đã chốt
1. **Desktop POS thuần:** Chỉ phục vụ nhân viên đứng quầy (`Admin` & `Cashier`), không bán sách online.
2. **Database mặc định:** EF Core 8 + SQLite; `BookstoreDatabaseInitializer` idempotent đảm bảo tương thích ngược với DB WPF cục bộ.
3. **Composition Root cho Acceptance Tests:** Mỗi phân hệ mở rộng một Factory (`Auth` → `Catalog` → `Pos` → `Inventory` → `Ai`) giữ tương thích ngược 100% cho toàn bộ test trước.
4. **Tính toàn vẹn Transaction & Multithreading (`FEAT-03`, `FEAT-04`):** `SqliteWriteLockRegistry` + EF Core `Serializable` Transaction + `ExecuteUpdateAsync` nguyên tử; `LowStockMonitor` dùng `PeriodicTimer` + `CancellationToken` + `Volatile` snapshot + `Dispatcher.InvokeAsync`.
5. **AI tích hợp an toàn (`FEAT-05`):** Tách `IAiTextGenerationClient` (thực tế: `GeminiRestAiClient` đọc `.env`/biến môi trường; kiểm thử: fake client deterministic), áp dụng Anti-Hallucination Guardrail lọc sạch `bookId` ngoài kho/hết hàng/đã trong giỏ, và tự động fallback sang thuật toán đa tín hiệu (`Co-occurrence` + Thể loại/Tác giả + `CustomerInterest` + Độ bán chạy) khi offline/lỗi/timeout.

## 4. Rủi ro & Điểm cần kiểm tra (`[CẦN KIỂM TRA]`)
- MSSV của 5 thành viên nhóm đang để `[TODO: MSSV]` trong `docs/PROJECT.md` và `docs/report/report1-proposal.md`.
- Xác nhận lại với giảng viên về việc dùng SQLite thay SQL Server và ngôn ngữ UI (Tiếng Việt / Tiếng Anh).
