using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;

namespace BookstorePOS.Domain.Contracts.Inventory;

public interface IInventoryService
{
    Task<OperationResult<StockReceiptDto>> CreateStockReceiptAsync(
        AuthSession? actor,
        CreateStockReceiptRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<StockReceiptDto>> GetStockReceiptByIdAsync(
        AuthSession? actor,
        int receiptId,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<StockReceiptDto>>> GetStockReceiptsAsync(
        AuthSession? actor,
        StockReceiptQueryFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<LowStockAlertDto>>> GetLowStockBooksAsync(
        AuthSession? actor,
        bool includeInactive = false,
        CancellationToken cancellationToken = default);
}
