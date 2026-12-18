using BookstorePOS.Domain.Entities;

namespace BookstorePOS.Application.Abstractions;

public interface IBookRepository
{
    Task<Book?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<Book?> FindByNormalizedIsbnAsync(
        string normalizedIsbn,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByNormalizedIsbnAsync(
        string normalizedIsbn,
        int? excludeId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Book>> SearchAsync(
        int? categoryId,
        bool includeInactive,
        bool lowStockOnly,
        CancellationToken cancellationToken = default);

    Task<Book> AddAsync(
        Book book,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        Book book,
        CancellationToken cancellationToken = default);
}
