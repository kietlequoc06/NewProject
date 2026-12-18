using System.Data;
using System.Security.Cryptography;
using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class EfInventoryRepository : IInventoryRepository
{
    private const int MaxReceiptCodeAttempts = 8;

    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;
    private readonly SemaphoreSlim _writeLock;

    public EfInventoryRepository(
        DbContextOptions<BookstoreDbContext> dbContextOptions,
        string connectionString)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        _writeLock = SqliteWriteLockRegistry.GetLock(connectionString);
    }

    public async Task<OperationResult<StockReceipt>> CreateStockReceiptAtomicAsync(
        CreateStockReceiptTransactionCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var context = CreateContext();
            await using var transaction = await context.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                .ConfigureAwait(false);

            try
            {
                var staff = await context.StaffAccounts
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == command.StaffId, cancellationToken)
                    .ConfigureAwait(false);

                if (staff is null || !staff.IsActive || staff.Role != UserRole.Admin)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<StockReceipt>.Fail(
                        "Tài khoản Quản trị viên không tồn tại, không đủ quyền hoặc đã bị khóa. Không thể lập phiếu nhập kho.");
                }

                var bookIds = command.Items.Select(i => i.BookId).Distinct().ToList();
                var books = await context.Books
                    .AsNoTracking()
                    .Where(b => bookIds.Contains(b.Id))
                    .ToDictionaryAsync(b => b.Id, cancellationToken)
                    .ConfigureAwait(false);

                var receiptItems = new List<StockReceiptItem>(command.Items.Count);
                decimal totalCost = 0m;

                foreach (var requestedItem in command.Items)
                {
                    if (!books.TryGetValue(requestedItem.BookId, out var book))
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return OperationResult<StockReceipt>.Fail(
                            $"Không tìm thấy sách có mã #{requestedItem.BookId}.");
                    }

                    if (!book.IsActive)
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return OperationResult<StockReceipt>.Fail(
                            $"Sách '{book.Title}' (ISBN: {book.Isbn}) đã ngừng kinh doanh, không thể nhập kho.");
                    }

                    var lineTotal = requestedItem.Quantity * requestedItem.UnitCost;
                    totalCost += lineTotal;

                    receiptItems.Add(new StockReceiptItem
                    {
                        BookId = book.Id,
                        BookIsbnSnapshot = book.Isbn,
                        BookTitleSnapshot = book.Title,
                        Quantity = requestedItem.Quantity,
                        UnitCost = requestedItem.UnitCost,
                        LineTotal = lineTotal
                    });
                }

                var nowUtc = DateTime.UtcNow;

                // Increment stock atomically inside the transaction in deterministic BookId order.
                foreach (var requestedItem in command.Items.OrderBy(i => i.BookId))
                {
                    var affectedRows = await context.Books
                        .Where(b => b.Id == requestedItem.BookId && b.IsActive)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(b => b.StockQuantity, b => b.StockQuantity + requestedItem.Quantity)
                                .SetProperty(b => b.UpdatedAtUtc, nowUtc),
                            cancellationToken)
                        .ConfigureAwait(false);

                    if (affectedRows != 1)
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        var bookTitle = books.TryGetValue(requestedItem.BookId, out var failedBook)
                            ? failedBook.Title
                            : $"#{requestedItem.BookId}";
                        return OperationResult<StockReceipt>.Fail(
                            $"Không thể cộng tồn kho cho sách '{bookTitle}' do sách không tồn tại hoặc đã ngừng kinh doanh.");
                    }
                }

                var receiptCode = await GenerateUniqueReceiptCodeAsync(context, nowUtc, cancellationToken)
                    .ConfigureAwait(false);

                var receipt = new StockReceipt
                {
                    ReceiptCode = receiptCode,
                    StaffId = staff.Id,
                    SupplierName = command.SupplierName,
                    Notes = command.Notes,
                    TotalCost = totalCost,
                    CreatedAtUtc = nowUtc,
                    Items = receiptItems
                };

                context.StockReceipts.Add(receipt);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                receipt.Staff = staff;
                return OperationResult<StockReceipt>.Ok(receipt);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<StockReceipt?> FindByIdAsync(
        int receiptId,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.StockReceipts
            .AsNoTracking()
            .Include(r => r.Staff)
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.Id == receiptId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<StockReceipt>> GetStockReceiptsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.StockReceipts
            .AsNoTracking()
            .Include(r => r.Staff)
            .Include(r => r.Items)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Book>> GetLowStockBooksAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.Books
            .AsNoTracking()
            .Include(b => b.Category)
            .Where(b => b.StockQuantity <= b.LowStockThreshold);

        if (!includeInactive)
        {
            query = query.Where(b => b.IsActive);
        }

        return await query
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private BookstoreDbContext CreateContext() => new(_dbContextOptions);

    private static async Task<string> GenerateUniqueReceiptCodeAsync(
        BookstoreDbContext context,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var dateSegment = nowUtc.ToString("yyyyMMdd");

        for (var attempt = 0; attempt < MaxReceiptCodeAttempts; attempt++)
        {
            var suffix = RandomNumberGenerator.GetHexString(6, lowercase: false);
            var candidate = $"IMP-{dateSegment}-{suffix}";

            var exists = await context.StockReceipts
                .AsNoTracking()
                .AnyAsync(r => r.ReceiptCode == candidate, cancellationToken)
                .ConfigureAwait(false);

            if (!exists)
            {
                return candidate;
            }
        }

        return $"IMP-{dateSegment}-{Guid.NewGuid():N}"[..23].ToUpperInvariant();
    }
}
