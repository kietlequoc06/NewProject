using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;

namespace BookstorePOS.Domain.Contracts.Catalog;

public interface ICategoryService
{
    Task<OperationResult<CategoryDto>> CreateCategoryAsync(
        AuthSession? actor,
        CreateCategoryRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<CategoryDto>> UpdateCategoryAsync(
        AuthSession? actor,
        UpdateCategoryRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<CategoryDto>>> GetCategoriesAsync(
        AuthSession? actor,
        bool includeInactive = false,
        CancellationToken cancellationToken = default);
}
