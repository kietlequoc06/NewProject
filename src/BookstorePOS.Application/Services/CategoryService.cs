using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class CategoryService : ICategoryService
{
    private const int MinNameLength = 2;
    private const int MaxNameLength = 100;

    private readonly ICategoryRepository _categoryRepository;
    private readonly IAuthService _authService;

    public CategoryService(
        ICategoryRepository categoryRepository,
        IAuthService authService)
    {
        _categoryRepository = categoryRepository ?? throw new ArgumentNullException(nameof(categoryRepository));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
    }

    public async Task<OperationResult<CategoryDto>> CreateCategoryAsync(
        AuthSession? actor,
        CreateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<CategoryDto>.Fail("Chỉ quản trị viên (Admin) mới có quyền tạo thể loại sách.");
        }

        if (request is null)
        {
            return OperationResult<CategoryDto>.Fail("Thông tin tạo thể loại không hợp lệ.");
        }

        if (!TryValidateAndTrimName(request.Name, out var trimmedName, out var validationError))
        {
            return OperationResult<CategoryDto>.Fail(validationError);
        }

        var normalizedName = trimmedName.ToUpperInvariant();
        var exists = await _categoryRepository
            .ExistsByNormalizedNameAsync(normalizedName, excludeId: null, cancellationToken)
            .ConfigureAwait(false);

        if (exists)
        {
            return OperationResult<CategoryDto>.Fail($"Thể loại '{trimmedName}' đã tồn tại.");
        }

        var category = new Category
        {
            Name = trimmedName,
            NormalizedName = normalizedName,
            Description = NormalizeOptionalText(request.Description),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var saved = await _categoryRepository
            .AddAsync(category, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult<CategoryDto>.Ok(ToDto(saved));
    }

    public async Task<OperationResult<CategoryDto>> UpdateCategoryAsync(
        AuthSession? actor,
        UpdateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<CategoryDto>.Fail("Chỉ quản trị viên (Admin) mới có quyền cập nhật thể loại sách.");
        }

        if (request is null || request.Id <= 0)
        {
            return OperationResult<CategoryDto>.Fail("Thông tin cập nhật thể loại không hợp lệ.");
        }

        if (!TryValidateAndTrimName(request.Name, out var trimmedName, out var validationError))
        {
            return OperationResult<CategoryDto>.Fail(validationError);
        }

        var existing = await _categoryRepository
            .FindByIdAsync(request.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return OperationResult<CategoryDto>.Fail("Không tìm thấy thể loại cần cập nhật.");
        }

        var normalizedName = trimmedName.ToUpperInvariant();
        var duplicateExists = await _categoryRepository
            .ExistsByNormalizedNameAsync(normalizedName, excludeId: existing.Id, cancellationToken)
            .ConfigureAwait(false);

        if (duplicateExists)
        {
            return OperationResult<CategoryDto>.Fail($"Tên thể loại '{trimmedName}' đã tồn tại.");
        }

        existing.Name = trimmedName;
        existing.NormalizedName = normalizedName;
        existing.Description = NormalizeOptionalText(request.Description);
        existing.IsActive = request.IsActive;

        await _categoryRepository
            .UpdateAsync(existing, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult<CategoryDto>.Ok(ToDto(existing));
    }

    public async Task<OperationResult<IReadOnlyList<CategoryDto>>> GetCategoriesAsync(
        AuthSession? actor,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<IReadOnlyList<CategoryDto>>.Fail(
                "Vui lòng đăng nhập để xem danh sách thể loại.");
        }

        var categories = await _categoryRepository
            .GetAllAsync(includeInactive, cancellationToken)
            .ConfigureAwait(false);

        var sortedDtos = categories
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Id)
            .Select(ToDto)
            .ToList();

        return OperationResult<IReadOnlyList<CategoryDto>>.Ok(sortedDtos);
    }

    private static bool TryValidateAndTrimName(string? rawName, out string trimmedName, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            trimmedName = string.Empty;
            errorMessage = "Tên thể loại không được để trống.";
            return false;
        }

        trimmedName = rawName.Trim();
        if (trimmedName.Length < MinNameLength || trimmedName.Length > MaxNameLength)
        {
            errorMessage = $"Tên thể loại phải có độ dài từ {MinNameLength} đến {MaxNameLength} ký tự.";
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    private static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CategoryDto ToDto(Category category) =>
        new(category.Id, category.Name, category.Description, category.IsActive);
}
