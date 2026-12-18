using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;

namespace BookstorePOS.Application.Abstractions;

public sealed record CreateStockReceiptItemCommand(int BookId, int Quantity, decimal UnitCost);

public sealed record CreateStockReceiptTransactionCommand(
    int StaffId,
    string SupplierName,
    string? Notes,
    IReadOnlyList<CreateStockReceiptItemCommand> Items);

public interface IInventoryRepository
{
    Task<OperationResult<StockReceipt>> CreateStockReceiptAtomicAsync(
        CreateStockReceiptTransactionCommand command,
        CancellationToken cancellationToken = default);

    Task<StockReceipt?> FindByIdAsync(
        int receiptId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockReceipt>> GetStockReceiptsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Book>> GetLowStockBooksAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default);
}
