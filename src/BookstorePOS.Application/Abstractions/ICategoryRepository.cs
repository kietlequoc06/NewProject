using BookstorePOS.Domain.Entities;

namespace BookstorePOS.Application.Abstractions;

public interface ICategoryRepository
{
    Task<Category?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByNormalizedNameAsync(
        string normalizedName,
        int? excludeId = null,
        CancellationToken cancellationToken = default);

    Task<Category> AddAsync(
        Category category,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        Category category,
        CancellationToken cancellationToken = default);
}
