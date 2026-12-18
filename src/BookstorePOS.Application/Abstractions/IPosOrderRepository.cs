using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Abstractions;

public sealed record MergedOrderItem(int BookId, int Quantity);

public sealed record CreateOrderTransactionCommand(
    int StaffId,
    string? CustomerName,
    PaymentMethod PaymentMethod,
    decimal DiscountPercent,
    decimal AmountPaid,
    IReadOnlyList<MergedOrderItem> Items);

public interface IPosOrderRepository
{
    Task<OperationResult<SaleOrder>> CreateOrderAtomicAsync(
        CreateOrderTransactionCommand command,
        CancellationToken cancellationToken = default);

    Task<SaleOrder?> FindByIdAsync(
        int orderId,
        CancellationToken cancellationToken = default);

    Task<SaleOrder?> FindByOrderCodeAsync(
        string normalizedOrderCode,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SaleOrder>> GetOrdersAsync(
        int? staffId,
        CancellationToken cancellationToken = default);
}
