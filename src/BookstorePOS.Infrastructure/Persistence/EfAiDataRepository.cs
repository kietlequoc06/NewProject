using BookstorePOS.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class EfAiDataRepository : IAiDataRepository
{
    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;

    public EfAiDataRepository(DbContextOptions<BookstoreDbContext> dbContextOptions)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
    }

    public async Task<IReadOnlyList<AiBookSnapshot>> GetAllBooksAsync(
        CancellationToken cancellationToken = default)
    {
        await using var context = new BookstoreDbContext(_dbContextOptions);
        return await context.Books
            .AsNoTracking()
            .Select(b => new AiBookSnapshot(
                b.Id,
                b.Isbn,
                b.Title,
                b.Author,
                b.CategoryId,
                b.Category != null ? b.Category.Name : string.Empty,
                b.UnitPrice,
                b.StockQuantity,
                b.IsActive))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AiSaleOrderSnapshot>> GetSaleOrdersAsync(
        CancellationToken cancellationToken = default)
    {
        await using var context = new BookstoreDbContext(_dbContextOptions);
        var orders = await context.SaleOrders
            .AsNoTracking()
            .Include(o => o.Items)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return orders
            .Select(o => new AiSaleOrderSnapshot(
                o.Id,
                o.TotalAmount,
                o.CreatedAtUtc,
                o.Items
                    .Select(i => new AiOrderItemSnapshot(
                        i.SaleOrderId,
                        i.BookId,
                        i.BookIsbnSnapshot,
                        i.BookTitleSnapshot,
                        i.Quantity,
                        i.LineTotal))
                    .ToList()))
            .ToList();
    }
}
