# MAP.md — Bản đồ Living Report (4 Mẫu `.docx` ↔ `docs/report/*.md`)

> Chỉ Master sửa file này. Trạng thái từng mục: `empty` | `draft` | `ready` | `exported`.
> Ngôn ngữ xuất báo cáo cuối cùng: **Tiếng Anh** (khớp 4 template trong `docs/templates/`).

## Report 1: Project Proposal (`docs/templates/Report 1_Project_Proposal.docx`) — Hạn: `2026-12-24`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| Project Title | `docs/report/report1-proposal.md#project-title` | `draft` | Pha 0 / `PROJECT.md` |
| Team Members and Roles | `docs/report/report1-proposal.md#team-members-and-roles` | `draft` | `[TODO: MSSV]` |
| Objectives and Expected Outcomes | `docs/report/report1-proposal.md#objectives-and-expected-outcomes` | `draft` | `PROJECT.md` |
| Scope and Technical Requirements | `docs/report/report1-proposal.md#scope-and-technical-requirements` | `draft` | `SCHOOL.md`, `PROJECT.md` |
| Initial Implementation Plan | `docs/report/report1-proposal.md#initial-implementation-plan` | `draft` | Master |
| Resources and Tools | `docs/report/report1-proposal.md#resources-and-tools` | `draft` | Pha 0 / `T-000` |
| Risk Assessment | `docs/report/report1-proposal.md#risk-assessment` | `empty` | Trước 24/12 |
| References (Optional) | `docs/report/report1-proposal.md#references` | `empty` | Trước 24/12 |

## Report 2: System Analysis & Architectural Design (`docs/templates/Report 2_System_Analysis_Design.docx`) — Hạn: `2026-12-31`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| System Overview | `docs/report/report2-design.md#system-overview` | `draft` | `T-002` (RBAC) + Tuần 2 |
| UML Diagrams (Use Case, Class, Sequence) | `docs/report/report2-design.md#uml-diagrams` | `draft` | `T-002..T-008` (Auth, Catalog, POS Sequence, Inventory xong) |
| Database Design (ERD, Schema, Tables) | `docs/report/report2-design.md#database-design` | `ready` | `T-002..T-012` (ERD 9 bảng hoàn chỉnh) |
| User Interface (UI) Mockups | `docs/report/report2-design.md#user-interface-ui-mockups` | `empty` | PO chụp ảnh app / Mockup |
| CI/CD Planning | `docs/report/report2-design.md#cicd-planning` | `draft` | `T-013` (`CICD-01`) |
| Team Contributions | `docs/report/report2-design.md#team-contributions` | `empty` | Tuần 2 |

## Report 3: Core Feature Development (`docs/templates/Report 3_Core_Feature_Development.docx`) — Hạn: `2027-01-07`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| Development Progress Overview | `docs/report/report3-development.md#development-progress-overview` | `empty` | Tuần 3 |
| Implemented Features | `docs/report/report3-development.md#implemented-features` | `ready` | `FEAT-01..06` xong (chờ chèn hình 3.1..3.5) |
| Technical Implementation (OOP, EF Core, WPF, Multithreading) | `docs/report/report3-development.md#technical-implementation` | `ready` | `T-002..T-012` xong |
| Challenges and Solutions | `docs/report/report3-development.md#challenges-and-solutions` | `ready` | `T-002..T-012` xong |
| Git Commit History | `docs/report/report3-development.md#git-commit-history` | `draft` | `T-013` (tổng hợp PR #1..#7) |
| Code Quality and Documentation | `docs/report/report3-development.md#code-quality-and-documentation` | `draft` | `T-013` |
| Testing Activities | `docs/report/report3-development.md#testing-activities` | `ready` | `T-001..T-012` (`391/391` pass) |
| Next Steps | `docs/report/report3-development.md#next-steps` | `draft` | `T-013` |

## Report 4: AI + CI/CD + Testing (`docs/templates/Report 4_AI_CICD_Testing.docx`) — Hạn: `2027-01-14`
| Mục trong Template `.docx` | File Markdown nguồn | Trạng thái | Nguồn/Task cập nhật |
|---|---|---|---|
| AI Feature Integration | `docs/report/report4-ai-cicd.md#ai-feature-integration` | `ready` | `T-010` (`FEAT-05` PR #6 xong, chờ chèn hình 4.1) |
| CI/CD Pipeline Setup | `docs/report/report4-ai-cicd.md#cicd-pipeline-setup` | `draft` | `T-000`, `T-013` (`CICD-01`) |
| Deployment Workflow | `docs/report/report4-ai-cicd.md#deployment-workflow` | `draft` | `T-013` (`dotnet publish` Artifact) |
| Collaboration and Automation | `docs/report/report4-ai-cicd.md#collaboration-and-automation` | `draft` | `T-013` |
| Lessons Learned | `docs/report/report4-ai-cicd.md#lessons-learned` | `draft` | `T-013` |
| Appendix (Test Logs, Pipeline YAML) | `docs/report/report4-ai-cicd.md#appendix` | `draft` | `T-013` (`391/391` log + final YAML) |
