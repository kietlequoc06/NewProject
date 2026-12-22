# MAP.md — Bản đồ Living Report (4 Mẫu `.docx` ↔ `docs/report/*.md`)

> Chỉ Master sửa file này. Trạng thái từng mục: `empty` | `draft` | `ready` | `exported`.
> Ngôn ngữ xuất báo cáo cuối cùng: **Tiếng Anh** (khớp 4 template trong `docs/templates/`).
> File tổng hợp toàn bộ 4 báo cáo: `docs/report/full_report.md`.

## Report 1: Project Proposal (`docs/templates/Report 1_Project_Proposal.docx`) — Hạn: `2026-12-24`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| Project Title | `docs/report/report1-proposal.md#project-title` | `ready` | Pha 0 / `PROJECT.md` |
| Team Members and Roles | `docs/report/report1-proposal.md#team-members-and-roles` | `draft` | Chờ PO điền 5 `[TODO: MSSV]` |
| Objectives and Expected Outcomes | `docs/report/report1-proposal.md#objectives-and-expected-outcomes` | `ready` | Master hoàn thiện |
| Scope and Technical Requirements | `docs/report/report1-proposal.md#scope-and-technical-requirements` | `ready` | `SCHOOL.md`, `PROJECT.md` |
| Initial Implementation Plan | `docs/report/report1-proposal.md#initial-implementation-plan` | `ready` | Master hoàn thiện |
| Resources and Tools | `docs/report/report1-proposal.md#resources-and-tools` | `ready` | Phiên bản kiểm chứng thực tế |
| Risk Assessment | `docs/report/report1-proposal.md#risk-assessment` | `ready` | Master hoàn thiện |
| References (Optional) | `docs/report/report1-proposal.md#references` | `ready` | Master hoàn thiện |

## Report 2: System Analysis & Architectural Design (`docs/templates/Report 2_System_Analysis_Design.docx`) — Hạn: `2026-12-31`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| System Overview | `docs/report/report2-design.md#system-overview` | `ready` | `FEAT-01..06` đầy đủ |
| UML Diagrams (Use Case, Class, Sequence) | `docs/report/report2-design.md#uml-diagrams` | `ready` | Đủ Mermaid (chờ chèn hình 2.1–2.3) |
| Database Design (ERD, Schema, Tables) | `docs/report/report2-design.md#database-design` | `ready` | ERD 9 bảng hoàn chỉnh (chờ chèn hình 2.4) |
| User Interface (UI) Mockups | `docs/report/report2-design.md#user-interface-ui-mockups` | `ready` | Đủ mô tả 7 tab/luồng (chờ chèn hình 2.5) |
| CI/CD Planning | `docs/report/report2-design.md#cicd-planning` | `ready` | `T-013` (`CICD-01` PR #8 xong) |
| Team Contributions | `docs/report/report2-design.md#team-contributions` | `draft` | Đủ phân công 5 thành viên (chờ điền MSSV) |

## Report 3: Core Feature Development (`docs/templates/Report 3_Core_Feature_Development.docx`) — Hạn: `2027-01-07`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| Development Progress Overview | `docs/report/report3-development.md#development-progress-overview` | `ready` | `T-013` (5/5 Must + 2/2 Should xong) |
| Implemented Features | `docs/report/report3-development.md#implemented-features` | `ready` | `FEAT-01..06` xong (chờ chèn hình 3.1–3.5) |
| Technical Implementation (OOP, EF Core, WPF, Multithreading) | `docs/report/report3-development.md#technical-implementation` | `ready` | `T-002..T-012` xong |
| Challenges and Solutions | `docs/report/report3-development.md#challenges-and-solutions` | `ready` | `T-002..T-012` xong |
| Git Commit History | `docs/report/report3-development.md#git-commit-history` | `ready` | `T-013` (đủ PR #1..#8 & commit hash thật) |
| Code Quality and Documentation | `docs/report/report3-development.md#code-quality-and-documentation` | `ready` | `T-013` |
| Testing Activities | `docs/report/report3-development.md#testing-activities` | `ready` | `391/391` pass (chờ ghi nhận test thủ công UI) |
| Next Steps | `docs/report/report3-development.md#next-steps` | `ready` | `T-013` |

## Report 4: AI + CI/CD + Testing (`docs/templates/Report 4_AI_CICD_Testing.docx`) — Hạn: `2027-01-14`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| AI Feature Integration | `docs/report/report4-ai-cicd.md#ai-feature-integration` | `ready` | `T-010` (`FEAT-05`, chờ chèn hình 4.1) |
| CI/CD Pipeline Setup | `docs/report/report4-ai-cicd.md#cicd-pipeline-setup` | `ready` | `T-013` (PR #8 xong, chờ chèn hình 4.2) |
| Deployment Workflow | `docs/report/report4-ai-cicd.md#deployment-workflow` | `ready` | `T-013` (`BookstorePOS-win-x64`, chờ chèn hình 4.3) |
| Collaboration and Automation | `docs/report/report4-ai-cicd.md#collaboration-and-automation` | `ready` | `T-013` |
| Lessons Learned | `docs/report/report4-ai-cicd.md#lessons-learned` | `ready` | `T-013` |
| Appendix (Test Logs, Pipeline YAML) | `docs/report/report4-ai-cicd.md#appendix` | `ready` | `T-013` (`391/391` log + final `.github/workflows/ci.yml`) |
