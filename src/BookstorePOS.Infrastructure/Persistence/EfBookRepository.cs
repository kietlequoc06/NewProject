using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class EfBookRepository : IBookRepository
{
    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;

    public EfBookRepository(DbContextOptions<BookstoreDbContext> dbContextOptions)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
    }

    public async Task<Book?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.Books
            .AsNoTracking()
            .Include(b => b.Category)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Book?> FindByNormalizedIsbnAsync(
        string normalizedIsbn,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.Books
            .AsNoTracking()
            .Include(b => b.Category)
            .FirstOrDefaultAsync(b => b.NormalizedIsbn == normalizedIsbn, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> ExistsByNormalizedIsbnAsync(
        string normalizedIsbn,
        int? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.Books
            .AsNoTracking()
            .Where(b => b.NormalizedIsbn == normalizedIsbn);

        if (excludeId.HasValue)
        {
            query = query.Where(b => b.Id != excludeId.Value);
        }

        return await query
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Book>> SearchAsync(
        int? categoryId,
        bool includeInactive,
        bool lowStockOnly,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.Books
            .AsNoTracking()
            .Include(b => b.Category)
            .AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(b => b.IsActive);
        }

        if (categoryId.HasValue)
        {
            query = query.Where(b => b.CategoryId == categoryId.Value);
        }

        if (lowStockOnly)
        {
            query = query.Where(b => b.StockQuantity <= b.LowStockThreshold);
        }

        return await query
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Book> AddAsync(
        Book book,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(book);

        await using var context = CreateContext();
        book.Category = null;
        context.Books.Add(book);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return book;
    }

    public async Task UpdateAsync(
        Book book,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(book);

        await using var context = CreateContext();
        book.Category = null;
        context.Entry(book).State = EntityState.Modified;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private BookstoreDbContext CreateContext() => new(_dbContextOptions);
}
