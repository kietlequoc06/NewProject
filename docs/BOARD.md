# BOARD.md — Bảng theo dõi Spec & Task (BookstorePOS)

> Chỉ Master cập nhật bảng này. Trạng thái hợp lệ: `backlog` | `ready` | `in_progress` | `in_review` | `changes_requested` | `done` | `blocked`.

## 1. Danh sách Tính năng (Features)
| Feature | Ưu tiên | Mô tả ngắn | Spec | Mốc báo cáo | Trạng thái |
|---|---|---|---|---|---|
| `FEAT-00` | Pha 0 | Smoke Test khung .NET 8 + CI GitHub Actions | [FEAT-00.md](specs/FEAT-00.md) | Report 4 (CI) | `done` |
| `FEAT-01` | Must | Đăng nhập, Phân quyền (`Admin`/`Cashier`) & Nhân viên | [FEAT-01.md](specs/FEAT-01.md) | Report 2, 3 | `done` |
| `FEAT-02` | Must | Quản lý Sách & Thể loại + tìm kiếm nhanh | [FEAT-02.md](specs/FEAT-02.md) | Report 2, 3 | `done` |
| `FEAT-03` | Must | Bán hàng tại quầy POS (giỏ hàng, tồn kho transaction, hóa đơn) | [FEAT-03.md](specs/FEAT-03.md) | Report 2, 3 | `done` |
| `FEAT-04` | Must | Nhập kho & Cảnh báo tồn kho thấp (Multithreading/async) | [FEAT-04.md](specs/FEAT-04.md) | Report 2, 3 | `done` |
| `FEAT-05` | Must | Trợ lý AI gợi ý sách tại quầy & xu hướng (Gemini API + fallback nội bộ) | [FEAT-05.md](specs/FEAT-05.md) | Report 4 | `done` |
| `FEAT-06` | Should | Quản lý Khách hàng thành viên, tích điểm & lịch sử mua | [FEAT-06.md](specs/FEAT-06.md) | Report 2, 3 | `done` |
| `FEAT-07` | Should | Thống kê doanh thu & tóm tắt xu hướng bán chạy *(đã tích hợp trọn vẹn trong `FEAT-05`)* | [FEAT-05.md](specs/FEAT-05.md) | Report 3, 4 | `done` |
| `CICD-01` | Must (Report 4) | Nâng cấp CI/CD đóng gói `dotnet publish` & Artifact Windows Desktop | [CICD-01.md](specs/CICD-01.md) | Report 2, 3, 4 | `in_progress` |
| `FEAT-08` | Could | Xuất hóa đơn/báo cáo PDF/CSV & đổi trả nâng cao | *(Cắt theo ngưỡng)* | Report 3 | `backlog` |
| `FEAT-09` | Could | Phím tắt thu ngân & bộ lọc nâng cao | *(Cắt theo ngưỡng)* | Report 3 | `backlog` |

## 2. Danh sách Task
| Task | Feature | Track | Assignee | Depends On | Branch | Status | Review Round | PR |
|---|---|---|---|---|---|---|---|---|
| [T-000](tasks/T-000.md) | `FEAT-00` | `fast` | `dev` | `-` | `feat/FEAT-00-smoke-test` | `done` | `0` | `#1` |
| [T-001](tasks/T-001.md) | `FEAT-01` | `full` | `qa` | `-` | `feat/FEAT-01-auth-staff` | `done` | `0` | `#2` |
| [T-002](tasks/T-002.md) | `FEAT-01` | `full` | `dev` | `T-001` | `feat/FEAT-01-auth-staff` | `done` | `0` | `#2` |
| [T-003](tasks/T-003.md) | `FEAT-02` | `full` | `qa` | `-` | `feat/FEAT-02-books-categories` | `done` | `0` | `#3` |
| [T-004](tasks/T-004.md) | `FEAT-02` | `full` | `dev` | `T-003` | `feat/FEAT-02-books-categories` | `done` | `0` | `#3` |
| [T-005](tasks/T-005.md) | `FEAT-03` | `full` | `qa` | `-` | `feat/FEAT-03-pos-sales` | `done` | `0` | `#4` |
| [T-006](tasks/T-006.md) | `FEAT-03` | `full` | `dev` | `T-005` | `feat/FEAT-03-pos-sales` | `done` | `0` | `#4` |
| [T-007](tasks/T-007.md) | `FEAT-04` | `full` | `qa` | `-` | `feat/FEAT-04-inventory-alerts` | `done` | `0` | `#5` |
| [T-008](tasks/T-008.md) | `FEAT-04` | `full` | `dev` | `T-007` | `feat/FEAT-04-inventory-alerts` | `done` | `0` | `#5` |
| [T-009](tasks/T-009.md) | `FEAT-05` | `full` | `qa` | `-` | `feat/FEAT-05-ai-assistant` | `done` | `0` | `#6` |
| [T-010](tasks/T-010.md) | `FEAT-05` | `full` | `dev` | `T-009` | `feat/FEAT-05-ai-assistant` | `done` | `0` | `#6` |
| [T-011](tasks/T-011.md) | `FEAT-06` | `full` | `qa` | `-` | `feat/FEAT-06-customers-loyalty` | `done` | `0` | `#7` |
| [T-012](tasks/T-012.md) | `FEAT-06` | `full` | `dev` | `T-011` | `feat/FEAT-06-customers-loyalty` | `done` | `0` | `#7` |
| [T-013](tasks/T-013.md) | `CICD-01` | `fast` | `dev` | `-` | `feat/CICD-01-publish-artifact` | `ready` | `0` | `-` |
