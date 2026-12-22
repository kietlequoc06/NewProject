using System.Data;
using System.Security.Cryptography;
using BookstorePOS.Application.Abstractions;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

public sealed class EfCustomerRepository : ICustomerRepository
{
    private const int MaxOrderCodeAttempts = 8;

    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;
    private readonly SemaphoreSlim _writeLock;

    public EfCustomerRepository(
        DbContextOptions<BookstoreDbContext> dbContextOptions,
        string connectionString)
    {
        _dbContextOptions = dbContextOptions ?? throw new ArgumentNullException(nameof(dbContextOptions));
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        _writeLock = SqliteWriteLockRegistry.GetLock(connectionString);
    }

    public async Task<Customer?> FindByIdAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Customer?> FindByNormalizedPhoneAsync(
        string normalizedPhoneNumber,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.NormalizedPhoneNumber == normalizedPhoneNumber, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> ExistsByNormalizedPhoneAsync(
        string normalizedPhoneNumber,
        int? excludeCustomerId = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.Customers
            .AsNoTracking()
            .Where(c => c.NormalizedPhoneNumber == normalizedPhoneNumber);

        if (excludeCustomerId.HasValue)
        {
            query = query.Where(c => c.Id != excludeCustomerId.Value);
        }

        return await query
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Customer>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        var query = context.Customers
            .AsNoTracking()
            .AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        return await query
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Customer> AddAsync(
        Customer customer,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(customer);

        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var context = CreateContext();
            context.Customers.Add(customer);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return customer;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<Customer?> UpdateProfileAsync(
        int customerId,
        string fullName,
        string phoneNumber,
        string normalizedPhoneNumber,
        string? email,
        bool isActive,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var context = CreateContext();
            var affected = await context.Customers
                .Where(c => c.Id == customerId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(c => c.FullName, fullName)
                        .SetProperty(c => c.PhoneNumber, phoneNumber)
                        .SetProperty(c => c.NormalizedPhoneNumber, normalizedPhoneNumber)
                        .SetProperty(c => c.Email, email)
                        .SetProperty(c => c.IsActive, isActive)
                        .SetProperty(c => c.UpdatedAtUtc, updatedAtUtc),
                    cancellationToken)
                .ConfigureAwait(false);

            if (affected != 1)
            {
                return null;
            }

            return await context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == customerId, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<bool> SetActiveAsync(
        int customerId,
        bool isActive,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var context = CreateContext();
            var affected = await context.Customers
                .Where(c => c.Id == customerId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(c => c.IsActive, isActive)
                        .SetProperty(c => c.UpdatedAtUtc, updatedAtUtc),
                    cancellationToken)
                .ConfigureAwait(false);

            return affected == 1;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<OperationResult<MemberOrderTransactionResult>> CreateMemberOrderAtomicAsync(
        CreateMemberOrderTransactionCommand command,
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
                    return OperationResult<MemberOrderTransactionResult>.Fail(
                        "Tài khoản nhân viên không tồn tại hoặc đã bị khóa. Không thể lập hóa đơn.");
                }

                var customer = await context.Customers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == command.CustomerId, cancellationToken)
                    .ConfigureAwait(false);

                if (customer is null)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<MemberOrderTransactionResult>.Fail(
                        $"Không tìm thấy khách hàng thành viên có mã #{command.CustomerId}.");
                }

                if (!customer.IsActive)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<MemberOrderTransactionResult>.Fail(
                        $"Khách hàng thành viên '{customer.FullName}' đã bị vô hiệu hóa.");
                }

                if (command.PointsToRedeem > customer.LoyaltyPoints)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<MemberOrderTransactionResult>.Fail(
                        $"Khách hàng chỉ còn {customer.LoyaltyPoints} điểm, không đủ để đổi {command.PointsToRedeem} điểm.");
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
                        return OperationResult<MemberOrderTransactionResult>.Fail(
                            $"Không tìm thấy sách có mã #{requestedItem.BookId}.");
                    }

                    if (!book.IsActive)
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return OperationResult<MemberOrderTransactionResult>.Fail(
                            $"Sách '{book.Title}' (ISBN: {book.Isbn}) đã ngừng kinh doanh.");
                    }

                    if (book.StockQuantity < requestedItem.Quantity)
                    {
                        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                        return OperationResult<MemberOrderTransactionResult>.Fail(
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

                var totals = PosPricingCalculator.CalculateMemberTotals(
                    subtotal,
                    command.DiscountPercent,
                    command.PointsToRedeem,
                    command.AmountPaid);

                if (totals.LoyaltyDiscountAmount > totals.AfterPercentDiscount)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<MemberOrderTransactionResult>.Fail(
                        $"Giá trị điểm quy đổi ({totals.LoyaltyDiscountAmount:N0}) vượt quá số tiền cần thanh toán ({totals.AfterPercentDiscount:N0}).");
                }

                if (command.AmountPaid < totals.TotalAmount)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<MemberOrderTransactionResult>.Fail(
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
                        return OperationResult<MemberOrderTransactionResult>.Fail(
                            $"Không thể trừ tồn kho cho sách '{bookTitle}' do không đủ hàng hoặc đã ngừng kinh doanh.");
                    }
                }

                var pointsDelta = totals.PointsEarned - command.PointsToRedeem;
                var updatedTotalSpent = customer.TotalSpent + totals.TotalAmount;
                var remainingLoyaltyPoints = customer.LoyaltyPoints + pointsDelta;

                // Update customer loyalty points & total spent atomically, preventing negative points.
                var updatedCustomerRows = await context.Customers
                    .Where(c => c.Id == customer.Id && c.IsActive && c.LoyaltyPoints >= command.PointsToRedeem)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(c => c.LoyaltyPoints, c => c.LoyaltyPoints + pointsDelta)
                            .SetProperty(c => c.TotalSpent, updatedTotalSpent)
                            .SetProperty(c => c.UpdatedAtUtc, nowUtc),
                        cancellationToken)
                    .ConfigureAwait(false);

                if (updatedCustomerRows != 1)
                {
                    await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                    return OperationResult<MemberOrderTransactionResult>.Fail(
                        "Không thể cập nhật điểm tích lũy khách hàng do không đủ điểm hoặc tài khoản đã bị vô hiệu hóa.");
                }

                var orderCode = await GenerateUniqueOrderCodeAsync(context, nowUtc, cancellationToken)
                    .ConfigureAwait(false);

                var order = new SaleOrder
                {
                    OrderCode = orderCode,
                    StaffId = staff.Id,
                    CustomerName = customer.FullName,
                    Subtotal = totals.Subtotal,
                    DiscountPercent = command.DiscountPercent,
                    DiscountAmount = totals.TotalDiscountAmount,
                    TotalAmount = totals.TotalAmount,
                    PaymentMethod = command.PaymentMethod,
                    AmountPaid = command.AmountPaid,
                    ChangeAmount = totals.ChangeAmount,
                    CreatedAtUtc = nowUtc,
                    Items = orderItems
                };

                var customerOrderRecord = new CustomerOrderRecord
                {
                    CustomerId = customer.Id,
                    SaleOrder = order,
                    PointsRedeemed = command.PointsToRedeem,
                    LoyaltyDiscountAmount = totals.LoyaltyDiscountAmount,
                    PointsEarned = totals.PointsEarned,
                    CreatedAtUtc = nowUtc
                };

                context.SaleOrders.Add(order);
                context.CustomerOrderRecords.Add(customerOrderRecord);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                order.Staff = staff;

                return OperationResult<MemberOrderTransactionResult>.Ok(
                    new MemberOrderTransactionResult(
                        Order: order,
                        CustomerId: customer.Id,
                        CustomerPhone: customer.PhoneNumber,
                        PointsRedeemed: command.PointsToRedeem,
                        LoyaltyDiscountAmount: totals.LoyaltyDiscountAmount,
                        PointsEarned: totals.PointsEarned,
                        RemainingLoyaltyPoints: remainingLoyaltyPoints));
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

    public async Task<IReadOnlyList<SaleOrder>> GetPurchaseHistoryAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        await using var context = CreateContext();
        return await context.SaleOrders
            .AsNoTracking()
            .Include(o => o.Staff)
            .Include(o => o.Items)
            .Where(o => context.CustomerOrderRecords.Any(r => r.CustomerId == customerId && r.SaleOrderId == o.Id))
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
}
