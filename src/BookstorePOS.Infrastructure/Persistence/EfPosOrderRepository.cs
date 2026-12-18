using System.Collections.Concurrent;
using System.Data;
using System.Security.Cryptography;
using BookstorePOS.Application.Abstractions;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class EfPosOrderRepository : IPosOrderRepository
{
    private const int MaxOrderCodeAttempts = 8;

    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DatabaseWriteLocks = new(StringComparer.OrdinalIgnoreCase);

    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;
    private readonly SemaphoreSlim _writeLock;

    public EfPosOrderRepository(
        DbContextOptions<BookstoreDbContext> dbContextOptions,
        string connectionString)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var lockKey = ResolveLockKey(connectionString);
        _writeLock = DatabaseWriteLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
    }

    public async Task<OperationResult<SaleOrder>> CreateOrderAtomicAsync(
        CreateOrderTransactionCommand command,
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

                if (staff is null || !staff.IsActive)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<SaleOrder>.Fail(
                        "Tài khoản nhân viên không tồn tại hoặc đã bị khóa. Không thể lập hóa đơn.");
                }

                var bookIds = command.Items.Select(i => i.BookId).Distinct().ToList();
                var books = await context.Books
                    .AsNoTracking()
                    .Where(b => bookIds.Contains(b.Id))
                    .ToDictionaryAsync(b => b.Id, cancellationToken)
                    .ConfigureAwait(false);

                var orderItems = new List<SaleOrderItem>(command.Items.Count);
                decimal subtotal = 0m;

                foreach (var requestedItem in command.Items)
                {
                    if (!books.TryGetValue(requestedItem.BookId, out var book))
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return OperationResult<SaleOrder>.Fail(
                            $"Không tìm thấy sách có mã #{requestedItem.BookId}.");
                    }

                    if (!book.IsActive)
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return OperationResult<SaleOrder>.Fail(
                            $"Sách '{book.Title}' (ISBN: {book.Isbn}) đã ngừng kinh doanh.");
                    }

                    if (book.StockQuantity < requestedItem.Quantity)
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return OperationResult<SaleOrder>.Fail(
                            $"Sách '{book.Title}' không đủ tồn kho (hiện còn {book.StockQuantity}, yêu cầu {requestedItem.Quantity}).");
                    }

                    var lineTotal = PosPricingCalculator.CalculateLineTotal(book.UnitPrice, requestedItem.Quantity);
                    subtotal += lineTotal;

                    orderItems.Add(new SaleOrderItem
                    {
                        BookId = book.Id,
                        BookIsbnSnapshot = book.Isbn,
                        BookTitleSnapshot = book.Title,
                        UnitPriceSnapshot = book.UnitPrice,
                        Quantity = requestedItem.Quantity,
                        LineTotal = lineTotal
                    });
                }

                var totals = PosPricingCalculator.CalculateTotals(
                    subtotal,
                    command.DiscountPercent,
                    command.AmountPaid);

                if (command.AmountPaid < totals.TotalAmount)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<SaleOrder>.Fail(
                        $"Số tiền khách đưa ({command.AmountPaid:N0}) nhỏ hơn tổng thanh toán ({totals.TotalAmount:N0}).");
                }

                var nowUtc = DateTime.UtcNow;

                // Deduct stock atomically inside the transaction in deterministic BookId order.
                foreach (var requestedItem in command.Items.OrderBy(i => i.BookId))
                {
                    var affectedRows = await context.Books
                        .Where(b => b.Id == requestedItem.BookId && b.IsActive && b.StockQuantity >= requestedItem.Quantity)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(b => b.StockQuantity, b => b.StockQuantity - requestedItem.Quantity)
                                .SetProperty(b => b.UpdatedAtUtc, nowUtc),
                            cancellationToken)
                        .ConfigureAwait(false);

                    if (affectedRows != 1)
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        var bookTitle = books.TryGetValue(requestedItem.BookId, out var failedBook)
                            ? failedBook.Title
                            : $"#{requestedItem.BookId}";
                        return OperationResult<SaleOrder>.Fail(
                            $"Không thể trừ tồn kho cho sách '{bookTitle}' do không đủ hàng hoặc đã ngừng kinh doanh.");
                    }
                }

                var orderCode = await GenerateUniqueOrderCodeAsync(context, nowUtc, cancellationToken)
                    .ConfigureAwait(false);

                var order = new SaleOrder
                {
                    OrderCode = orderCode,
                    StaffId = staff.Id,
                    CustomerName = command.CustomerName,
                    Subtotal = totals.Subtotal,
                    DiscountPercent = command.DiscountPercent,
                    DiscountAmount = totals.DiscountAmount,
                    TotalAmount = totals.TotalAmount,
                    PaymentMethod = command.PaymentMethod,
                    AmountPaid = command.AmountPaid,
                    ChangeAmount = totals.ChangeAmount,
                    CreatedAtUtc = nowUtc,
                    Items = orderItems
                };

                context.SaleOrders.Add(order);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                order.Staff = staff;
                return OperationResult<SaleOrder>.Ok(order);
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

    public async Task<SaleOrder?> FindByIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.SaleOrders
            .AsNoTracking()
            .Include(o => o.Staff)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<SaleOrder?> FindByOrderCodeAsync(
        string normalizedOrderCode,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.SaleOrders
            .AsNoTracking()
            .Include(o => o.Staff)
            .Include(o => o.Items)
            .FirstOrDefaultAsync(
                o => o.OrderCode == normalizedOrderCode || o.OrderCode.ToUpper() == normalizedOrderCode,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SaleOrder>> GetOrdersAsync(
        int? staffId,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.SaleOrders
            .AsNoTracking()
            .Include(o => o.Staff)
            .Include(o => o.Items)
            .AsQueryable();

        if (staffId.HasValue)
        {
            query = query.Where(o => o.StaffId == staffId.Value);
        }

        return await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ThenByDescending(o => o.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private BookstoreDbContext CreateContext() => new(_dbContextOptions);

    private static async Task<string> GenerateUniqueOrderCodeAsync(
        BookstoreDbContext context,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var dateSegment = nowUtc.ToString("yyyyMMdd");

        for (var attempt = 0; attempt < MaxOrderCodeAttempts; attempt++)
        {
            var suffix = RandomNumberGenerator.GetHexString(6, lowercase: false);
            var candidate = $"INV-{dateSegment}-{suffix}";

            var exists = await context.SaleOrders
                .AsNoTracking()
                .AnyAsync(o => o.OrderCode == candidate, cancellationToken)
                .ConfigureAwait(false);

            if (!exists)
            {
                return candidate;
            }
        }

        return $"INV-{dateSegment}-{Guid.NewGuid():N}"[..23].ToUpperInvariant();
    }

    private static string ResolveLockKey(string connectionString)
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder(connectionString);
            if (!string.IsNullOrWhiteSpace(builder.DataSource) &&
                !string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetFullPath(builder.DataSource);
            }
        }
        catch (ArgumentException)
        {
            // Fallback to raw connection string when parsing fails.
        }

        return connectionString.Trim();
    }
}
