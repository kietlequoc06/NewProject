using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class EfStaffRepository : IStaffRepository
{
    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;

    public EfStaffRepository(DbContextOptions<BookstoreDbContext> dbContextOptions)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
    }

    public async Task<StaffAccount?> FindByNormalizedUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.StaffAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.NormalizedUsername == normalizedUsername, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<StaffAccount?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.StaffAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<StaffAccount>> GetAllOrderedByIdAsync(
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.StaffAccounts
            .AsNoTracking()
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> ExistsByNormalizedUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.StaffAccounts
            .AsNoTracking()
            .AnyAsync(s => s.NormalizedUsername == normalizedUsername, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<StaffAccount> AddAsync(
        StaffAccount staffAccount,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(staffAccount);

        await using var context = CreateContext();
        context.StaffAccounts.Add(staffAccount);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return staffAccount;
    }

    public async Task UpdateAsync(
        StaffAccount staffAccount,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(staffAccount);

        await using var context = CreateContext();
        context.StaffAccounts.Update(staffAccount);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private BookstoreDbContext CreateContext() => new(_dbContextOptions);
}
