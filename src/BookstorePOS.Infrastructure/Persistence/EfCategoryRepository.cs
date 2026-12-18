using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class EfCategoryRepository : ICategoryRepository
{
    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;

    public EfCategoryRepository(DbContextOptions<BookstoreDbContext> dbContextOptions)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
    }

    public async Task<Category?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Category>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.Categories.AsNoTracking();

        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        return await query
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> ExistsByNormalizedNameAsync(
        string normalizedName,
        int? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.Categories
            .AsNoTracking()
            .Where(c => c.NormalizedName == normalizedName);

        if (excludeId.HasValue)
        {
            query = query.Where(c => c.Id != excludeId.Value);
        }

        return await query
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Category> AddAsync(
        Category category,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(category);

        await using var context = CreateContext();
        context.Categories.Add(category);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return category;
    }

    public async Task UpdateAsync(
        Category category,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(category);

        await using var context = CreateContext();
        context.Entry(category).State = EntityState.Modified;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private BookstoreDbContext CreateContext() => new(_dbContextOptions);
}
