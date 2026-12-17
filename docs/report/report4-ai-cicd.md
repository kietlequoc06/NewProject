# Report 4: AI + CI/CD + Testing Report (Integration Phase)

## AI Feature Integration
`[TODO: Mô tả FEAT-05 AI gợi ý sách tại quầy, Gemini API + fallback nội bộ, sơ đồ luồng, code mẫu, CHÈN HÌNH 4.1]`

## CI/CD Pipeline Setup
- **Tool:** GitHub Actions (`.github/workflows/ci.yml`), runner `windows-latest`, .NET 8 SDK (`8.0.x`).
- **Triggers:** `push` và `pull_request` vào nhánh `main`.
- **Steps:** Checkout (`actions/checkout@v4`) → Setup .NET 8 (`actions/setup-dotnet@v4`) → `dotnet restore BookstorePOS.sln` → `dotnet build BookstorePOS.sln --configuration Release --no-restore` → `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal`.
- **Luồng CI (Mermaid):**
  ```mermaid
  flowchart LR
      A["Trigger: push / PR -> main"] --> B["Checkout & Setup .NET 8"]
      B --> C["dotnet restore"]
      C --> D["dotnet build (Release)"]
      D --> E["dotnet test (Release)"]
  ```
- **Xác minh Smoke Test đầu tiên (`T-000` / `FEAT-00`, nhánh `feat/FEAT-00-smoke-test`):**
  - **Dịch vụ mẫu:** `ISystemHealthChecker` / `SystemHealthChecker.Check(string storeName)` trả về `SystemHealthStatus(true, trimmedName, "Bookstore POS ready")` hoặc ném `ArgumentException` (`ParamName = "storeName"`) khi đầu vào `null`/rỗng/chỉ khoảng trắng.
  - **Kết quả chạy cục bộ (`.NET 8.0.13`, Release, `2026-12-17`):**
    - `dotnet restore BookstorePOS.sln`: thành công (các project đã up-to-date).
    - `dotnet build BookstorePOS.sln --configuration Release --no-restore`: `Build succeeded` — `0 Warning(s)`, `0 Error(s)`, thời gian `4.68s` (build thành công cả 6 project: `Domain`, `Infrastructure`, `Application`, `Wpf`, `AcceptanceTests`, `UnitTests`).
    - `dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal`: `Test Run Successful` — `Total tests: 5`, `Passed: 5`, `Failed: 0`, `Skipped: 0`, thời gian chạy test `1.1034s` (tổng VSTest `2.60s`). (`BookstorePOS.AcceptanceTests` hiện chưa có test vì `T-000` thuộc `track: fast`.)
  - `[TODO: Cập nhật kết quả chạy GitHub Actions thực tế sau khi mở PR cho feat/FEAT-00-smoke-test và bổ sung bước publish ở Tuần 4]`
  - `[CHÈN HÌNH 4.2: Ảnh chụp GitHub Actions CI Build & Test xanh trên PR feat/FEAT-00-smoke-test]`

## Deployment Workflow
`[TODO: Quy trình đóng gói Desktop App bằng dotnet publish và Artifact GitHub Actions]`

## Collaboration and Automation
`[TODO: Quy trình nhánh feat/*, Branch Protection trên main, Maker-Checker QA/Dev/Reviewer]`

## Lessons Learned
`[TODO]`

## Appendix

### Log `dotnet test` thực tế (`T-000` — Smoke Test, Release, `2026-12-17`)
```text
xUnit.net VSTest Adapter v3.1.4+50e68bbb8b (64-bit .NET 8.0.13)
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_StoreNameWithLeadingAndTrailingWhitespace_ReturnsTrimmedStoreName [244 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_NullOrWhitespaceStoreName_ThrowsArgumentException(invalidStoreName: null) [< 1 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_NullOrWhitespaceStoreName_ThrowsArgumentException(invalidStoreName: "") [< 1 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_NullOrWhitespaceStoreName_ThrowsArgumentException(invalidStoreName: "   ") [< 1 ms]
  Passed BookstorePOS.UnitTests.SystemHealthCheckerTests.Check_ValidStoreName_ReturnsHealthyStatus [< 1 ms]

Test Run Successful.
Total tests: 5
     Passed: 5
 Total time: 1.1034 Seconds
```

### Cấu hình GitHub Actions CI (`.github/workflows/ci.yml`)
```yaml
name: CI Build & Test

on:
  push:
    branches: [ main ]
  pull_request:
    branches: [ main ]

jobs:
  build-and-test:
    runs-on: windows-latest

    steps:
      - name: Checkout repository
        uses: actions/checkout@v4

      - name: Setup .NET 8 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '8.0.x'

      - name: Restore dependencies
        run: dotnet restore BookstorePOS.sln

      - name: Build solution (Release)
        run: dotnet build BookstorePOS.sln --configuration Release --no-restore

      - name: Run automated tests
        run: dotnet test BookstorePOS.sln --configuration Release --no-build --verbosity normal
```
`[TODO: Bổ sung log test các pha nghiệp vụ tiếp theo và cấu hình bước publish khi hoàn thiện]`
