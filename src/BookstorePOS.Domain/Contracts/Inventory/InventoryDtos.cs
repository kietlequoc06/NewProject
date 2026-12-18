namespace BookstorePOS.Domain.Contracts.Inventory;

public sealed record StockReceiptItemRequest(int BookId, int Quantity, decimal UnitCost);

public sealed record CreateStockReceiptRequest(
    string SupplierName,
    IReadOnlyList<StockReceiptItemRequest> Items,
    string? Notes = null);

public sealed record StockReceiptItemDto(
    int BookId,
    string Isbn,
    string Title,
    int Quantity,
    decimal UnitCost,
    decimal LineTotal);

public sealed record StockReceiptDto(
    int Id,
    string ReceiptCode,
    int StaffId,
    string StaffName,
    string SupplierName,
    string? Notes,
    decimal TotalCost,
    DateTime CreatedAtUtc,
    IReadOnlyList<StockReceiptItemDto> Items);

public sealed record StockReceiptQueryFilter(
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    string? SupplierKeyword = null,
    string? ReceiptCodeKeyword = null);

public sealed record LowStockAlertDto(
    int BookId,
    string Isbn,
    string Title,
    string CategoryName,
    int StockQuantity,
    int LowStockThreshold,
    int Deficit,
    bool IsActive);
