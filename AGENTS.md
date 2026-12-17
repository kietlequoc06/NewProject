# AGENTS.md — Quy tắc làm việc cho mọi Agent trong repo BookstorePOS

## 1. Nguồn sự thật (Đọc trước khi hành động)
- `docs/SCHOOL.md`: Quy định môn học, công nghệ bắt buộc, mốc báo cáo, rubric.
- `docs/PROJECT.md`: Đề tài, phạm vi, danh sách tính năng MoSCoW, kiến trúc.
- `docs/CONTEXT.md`: Trạng thái hiện tại, quyết định kiến trúc và cấu trúc code.
- `docs/BOARD.md`: Bảng theo dõi toàn bộ Spec & Task.
- `docs/report/MAP.md`: Bản đồ liên kết giữa 4 mẫu báo cáo `.docx` và các file `docs/report/*.md`.

## 2. Công nghệ & Lệnh kiểm tra chuẩn
- **Stack:** C# / .NET 8 (`net8.0` cho Domain/Infrastructure/Application/Tests; `net8.0-windows` cho WPF UI), EF Core 8 + SQLite, xUnit, GitHub Actions (`windows-latest`).
- **Build & Test bắt buộc trước khi push:**
  ```powershell
  dotnet restore BookstorePOS.sln
  dotnet build BookstorePOS.sln --configuration Release --no-restore
  dotnet test BookstorePOS.sln --configuration Release --no-build
  ```

## 3. Phân vai Maker–Checker (Giới hạn cứng)
1. **Master (Architect + PM):** Điều phối, viết Spec/Contract (interface, DTO, enum, chữ ký hàm, stub rỗng), tạo Task, quản lý `BOARD.md` & `report/MAP.md`. **CẤM** viết logic ứng dụng và **CẤM** viết test.
2. **QA (Acceptance Tester):** Chỉ đọc `AGENTS.md`, `docs/specs/FEAT-xx.md`, Task và Contract/interface. **CẤM** đọc mã cài đặt trong `src/` (trừ file Contract/Interface/DTO được liệt kê trong Spec). Viết test nghiệm thu vào `tests/BookstorePOS.AcceptanceTests/`.
3. **Dev (Implementer):** Cài đặt logic ứng dụng trong `src/` và UI trong `src/BookstorePOS.Wpf/` để làm xanh toàn bộ test QA; được thêm unit test nội bộ tại `tests/BookstorePOS.UnitTests/`. **CẤM** sửa, bỏ qua (`Skip`) hoặc xóa test trong `tests/BookstorePOS.AcceptanceTests/`.
4. **Reviewer:** Chạy sau khi CI xanh. **CẤM** sửa code. Đọc Spec, Test, `git diff` và các file `docs/report/*.md` liên quan để duyệt (`APPROVE`) hoặc yêu cầu sửa (`REQUEST_CHANGES`).

## 4. Nhánh Git, CI & Phân luồng Task
- Nhánh `main` luôn xanh và được bảo vệ. Mọi thay đổi tính năng làm trên nhánh `feat/FEAT-xx-<mo-ta>`.
- Chỉ mở/merge PR vào `main` khi CI xanh. Commit bằng danh tính Git hiện tại của PO.
- **Phân luồng:**
  - `track: full`: Nghiệp vụ lõi, auth/phân quyền, DB/transaction, AI, mục rubric nặng (`Master -> QA -> Dev -> CI -> Reviewer -> PO merge`).
  - `track: fast`: Task khởi động, CRUD nhỏ, UI phụ, config, docs (`Dev -> CI -> PO merge`).
- **Trạng thái Task:** `backlog -> ready -> in_progress -> in_review -> changes_requested -> done` (hoặc `blocked`). Nếu `review_round >= 2` vẫn chưa đạt -> chuyển `blocked` và báo PO.

## 5. Kỷ luật Dữ liệu & Báo cáo sống (Living Report)
- **Không bịa đặt:** Không bịa API, version package, số liệu hay ảnh chụp. Chưa chắc ghi `[CẦN KIỂM TRA]`, thiếu dữ liệu ghi `[TODO: ...]`.
- **Không dùng file log chung (`ai_log.md`):** Mọi vai ghi trực tiếp vào mục `## Nhật ký & Kết quả` trong file `docs/tasks/T-xxx.md` (gồm: vai, model, mục đích, tóm tắt việc làm, file đổi, kết quả test, file báo cáo đã sửa, giả định).
- **Living Report:**
  - Dev cập nhật dữ liệu kỹ thuật thô (bảng API/Service, luồng xử lý, kết quả test, sơ đồ Mermaid, chỗ chèn hình `[CHÈN HÌNH x.y: ...]`) vào đúng các file `docs/report/*.md` ghi trong `report_sections` của Task.
  - Dev/QA/Reviewer **KHÔNG** sửa `docs/report/MAP.md` (chỉ Master cập nhật).
  - Task chỉ được đánh dấu `done` khi các file trong `report_sections` đã cập nhật (hoặc ghi rõ `"không ảnh hưởng báo cáo"`).

## 6. Quy ước mã nguồn & Bảo mật
- Không bao giờ commit API key, mật khẩu thật hay file `.env` / `*.db` lên Git. Đọc cấu hình nhạy cảm qua biến môi trường (xem `.env.example`).
- Áp dụng OOP rõ ràng, `async/await` cho truy cập DB và gọi AI (không block UI thread WPF).
- Giữ phạm vi thay đổi gọn đúng Task được giao; không refactor lan man ngoài Spec.
