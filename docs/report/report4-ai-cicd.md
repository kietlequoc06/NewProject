# Report 4: AI + CI/CD + Testing Report (Integration Phase)

## AI Feature Integration
`[TODO: Mô tả FEAT-05 AI gợi ý sách tại quầy, Gemini API + fallback nội bộ, sơ đồ luồng, code mẫu, CHÈN HÌNH 4.1]`

## CI/CD Pipeline Setup
- **Tool:** GitHub Actions (`.github/workflows/ci.yml`), runner `windows-latest`, .NET 8 SDK.
- **Steps:** Checkout → Setup .NET 8 → `dotnet restore` → `dotnet build --configuration Release` → `dotnet test --configuration Release`.
- `[TODO: Cập nhật kết quả chạy CI thực tế sau T-000 và bước publish ở Tuần 4 + CHÈN HÌNH 4.2]`

## Deployment Workflow
`[TODO: Quy trình đóng gói Desktop App bằng dotnet publish và Artifact GitHub Actions]`

## Collaboration and Automation
`[TODO: Quy trình nhánh feat/*, Branch Protection trên main, Maker-Checker QA/Dev/Reviewer]`

## Lessons Learned
`[TODO]`

## Appendix
`[TODO: Log dotnet test thực tế và cấu hình pipeline YAML]`
