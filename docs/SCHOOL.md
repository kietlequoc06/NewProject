# Quy định Môn học & Rubric (SCHOOL.md)

> Tài liệu này lưu các yêu cầu cố định của môn học được trích từ 4 file template trong `docs/templates/` và các giả định đã thống nhất với PO. Các mục cần đối chiếu thêm với đề bài/syllabus của giảng viên được đánh dấu `[CẦN KIỂM TRA]`.

## 1. Thông tin chung
- **Môn học:** `[TODO: Điền mã & tên môn học]`
- **Loại ứng dụng:** Desktop Application (Windows) dành cho nhân viên đứng quầy (POS).
- **Ngôn ngữ báo cáo:** Tiếng Anh (theo đúng 4 mẫu `.docx` trong `docs/templates/`).
- **Ngôn ngữ giao diện (UI):** Tiếng Việt `[CẦN KIỂM TRA: đổi sang tiếng Anh nếu giảng viên yêu cầu]`.

## 2. Yêu cầu Công nghệ bắt buộc (trích từ Template)
- **Ngôn ngữ & Framework:** C# / .NET 8 (`net8.0` cho tầng nghiệp vụ/dữ liệu/test; `net8.0-windows` cho WPF UI). *(Máy cục bộ đang có .NET SDK 10.0.405 và Runtime .NET 8.0.13 / 10.0.16).*
- **UI Framework:** WPF (Windows Presentation Foundation) — áp dụng MVVM / tách lớp rõ ràng.
- **Lập trình hướng đối tượng (OOP):** Thể hiện rõ Encapsulation, Inheritance, Polymorphism, Abstraction / Interfaces.
- **Truy cập dữ liệu (ORM):** Entity Framework Core (EF Core) — Code-First + Migrations.
- **Cơ sở dữ liệu:** SQLite (`Microsoft.EntityFrameworkCore.Sqlite`) mặc định để chạy ổn định trên mọi máy và CI `[CẦN KIỂM TRA: đổi sang SQL Server nếu giảng viên bắt buộc SQL Server]`.
- **Đa luồng / Bất đồng bộ (Multithreading):** `async/await`, `Task.Run`, `CancellationToken` cho truy vấn DB, gọi AI không khóa UI, và tác vụ nền kiểm tra tồn kho thấp.
- **Tích hợp AI (bắt buộc ở Report 4):** Gọi API/mô hình AI (hoặc thuật toán gợi ý) có kiến trúc rõ ràng, xử lý lỗi/fallback, kèm ảnh chụp và mã nguồn minh họa.
- **Quản lý mã nguồn & CI/CD (bắt buộc ở Report 2, 3, 4):** GitHub repository, lịch sử commit minh bạch theo từng thành viên, GitHub Actions pipeline tự động build & chạy test (và đóng gói).

## 3. Các mốc Báo cáo & Hạn nộp (Giả định 4 tuần từ 2026-12-17)
| Mốc | File mẫu trong `docs/templates/` | Hạn dự kiến `[CẦN KIỂM TRA]` | Nội dung chính |
|---|---|---|---|
| **Report 1** | `Report 1_Project_Proposal.docx` | `2026-12-24` | Đề xuất đề tài, nhóm, mục tiêu, phạm vi, kế hoạch, công cụ, rủi ro |
| **Report 2** | `Report 2_System_Analysis_Design.docx` | `2026-12-31` | Tổng quan hệ thống, UML (Use Case, Class, Sequence), ERD & Schema, UI Mockup, Kế hoạch CI/CD |
| **Report 3** | `Report 3_Core_Feature_Development.docx` | `2027-01-07` | Tiến độ, tính năng lõi, triển khai OOP/EF Core/WPF/Multithreading, thách thức, Git commits, chất lượng code, kiểm thử |
| **Report 4** | `Report 4_AI_CICD_Testing.docx` | `2027-01-14` | Tích hợp AI, cấu hình CI/CD pipeline, quy trình triển khai, phối hợp tự động hóa, bài học kinh nghiệm, phụ lục log test |

## 4. Rubric chấm điểm (Giả định — `[CẦN KIỂM TRA]`)
| Tiêu chí | Tỷ trọng dự kiến | Gắn với báo cáo |
|---|---|---|
| Nghiệp vụ lõi POS + OOP + EF Core + WPF + Multithreading | 40% | Report 3 |
| Phân tích & Thiết kế (Proposal, UML, ERD, UI Mockup) | 20% | Report 1 & 2 |
| Tích hợp tính năng AI thực tế, ổn định | 20% | Report 4 |
| CI/CD + Kiểm thử tự động + Git History + Đủ 4 báo cáo | 20% | Report 2, 3, 4 |

## 5. Ràng buộc chất lượng
- Không bịa số liệu, không dán ảnh giả, không dùng API/package chưa kiểm chứng.
- Mọi tính năng trong `PROJECT.md` phải gắn trực tiếp với ít nhất một tiêu chí rubric ở trên.
- Lịch sử Git và phần đóng góp từng thành viên phải thể hiện rõ trên repo.
