using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;

namespace BookstorePOS.Domain.Contracts.Pos;

public interface IPosOrderService
{
    Task<OperationResult<SaleOrderDto>> CreateOrderAsync(
        AuthSession? actor,
        CreateSaleOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<SaleOrderDto>> GetOrderByIdAsync(
        AuthSession? actor,
        int orderId,
        CancellationToken cancellationToken = default);

    Task<OperationResult<SaleOrderDto>> GetOrderByCodeAsync(
        AuthSession? actor,
        string orderCode,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<SaleOrderDto>>> GetOrdersAsync(
        AuthSession? actor,
        OrderQueryFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task<OperationResult<string>> FormatReceiptTextAsync(
        AuthSession? actor,
        int orderId,
        CancellationToken cancellationToken = default);
}
