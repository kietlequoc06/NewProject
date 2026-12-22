# SPEC: CICD-01 — Nâng cấp Pipeline CI/CD Tự động Đóng gói Desktop App (`dotnet publish` + Artifact)

## 1. Mục tiêu & Gắn Rubric
- Hoàn thiện pipeline GitHub Actions trong `.github/workflows/ci.yml` từ CI cơ bản (`restore -> build -> test`) lên **CI/CD đầy đủ** đáp ứng trọn vẹn **Report 4 (`CI/CD Pipeline Setup`, `Deployment Workflow`, `Collaboration and Automation`, `Appendix`)**:
  1. **Job 1 (`build-and-test`):** Chạy trên `windows-latest`, .NET 8 SDK (`8.0.x`), `dotnet restore`, `dotnet build --configuration Release --no-restore`, `dotnet test --configuration Release --no-build --verbosity normal --logger "trx;LogFileName=test-results.trx"` và upload test results artifact (`test-results`).
  2. **Job 2 (`publish-wpf`, `needs: build-and-test`):** Chỉ chạy sau khi toàn bộ 391+ test xanh! Thực hiện `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output publish/BookstorePOS-win-x64`, kèm sao chép `.env.example` và file hướng dẫn chạy `README-RUN.txt` vào gói phát hành, nén/upload thành GitHub Actions Artifact tên `BookstorePOS-win-x64` (`actions/upload-artifact@v4`, `retention-days: 14`).
  3. Hỗ trợ kích hoạt thêm bằng `workflow_dispatch` để PO có thể chạy đóng gói thủ công bất cứ lúc nào khi cần demo/nộp bài.

## 2. Tiêu chí nghiệm thu
1. `.github/workflows/ci.yml` hợp lệ cú pháp YAML, giữ nguyên tên job `build-and-test` (để tương thích với Branch Protection trên `main`!).
2. Lệnh cục bộ chạy xanh 100%:
   - `dotnet restore BookstorePOS.sln`
   - `dotnet build BookstorePOS.sln --configuration Release --no-restore` (`0 Warning, 0 Error`)
   - `dotnet test BookstorePOS.sln --configuration Release --no-build` (`391/391 Passed`)
   - `dotnet publish src/BookstorePOS.Wpf/BookstorePOS.Wpf.csproj --configuration Release --runtime win-x64 --self-contained false --output out/publish-test` (thành công, sinh ra `BookstorePOS.Wpf.exe`, sau khi kiểm tra xóa sạch thư mục tạm `out/` để không commit file build lên Git!).
3. Không sửa bất kỳ file nào trong `tests/BookstorePOS.AcceptanceTests/` và không sửa `docs/report/MAP.md`.

## 3. Báo cáo bị ảnh hưởng (Living Report)
Dev cập nhật dữ liệu kỹ thuật thô (tiếng Anh khớp 4 template `.docx`, KHÔNG bịa số liệu/ảnh, KHÔNG sửa `MAP.md`) vào:
- `docs/report/report2-design.md`: Hoàn thiện mục `CI/CD Planning` (trình bày kiến trúc nhánh `feat/*` → PR → `build-and-test` → `publish-wpf` → Artifact).
- `docs/report/report3-development.md`: Hoàn thiện mục `Git Commit History` (liệt kê đúng PR #1 → #7 & commit hash thật từ `git log`), `Code Quality and Documentation` (quy ước Clean Architecture, MVVM, 0 warnings, Maker–Checker), và `Next Steps`.
- `docs/report/report4-ai-cicd.md`: Hoàn thiện các mục `CI/CD Pipeline Setup`, `Deployment Workflow`, `Collaboration and Automation`, `Lessons Learned`, và `Appendix` (cập nhật log `dotnet test` thực tế 391/391 pass và toàn văn `.github/workflows/ci.yml` mới, giữ placeholder `[CHÈN HÌNH 4.2]` và `[CHÈN HÌNH 4.3: Artifact BookstorePOS-win-x64 trên GitHub Actions]`).
