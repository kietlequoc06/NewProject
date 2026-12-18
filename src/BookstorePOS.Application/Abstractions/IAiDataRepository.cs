namespace BookstorePOS.Application.Abstractions;

public sealed record AiBookSnapshot(
    int Id,
    string Isbn,
    string Title,
    string Author,
    int CategoryId,
    string CategoryName,
    decimal UnitPrice,
    int StockQuantity,
    bool IsActive);

public sealed record AiOrderItemSnapshot(
    int SaleOrderId,
    int BookId,
    string BookIsbnSnapshot,
    string BookTitleSnapshot,
    int Quantity,
    decimal LineTotal);

public sealed record AiSaleOrderSnapshot(
    int OrderId,
    decimal TotalAmount,
    DateTime CreatedAtUtc,
    IReadOnlyList<AiOrderItemSnapshot> Items);

public interface IAiDataRepository
{
    Task<IReadOnlyList<AiBookSnapshot>> GetAllBooksAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AiSaleOrderSnapshot>> GetSaleOrdersAsync(CancellationToken cancellationToken = default);
}
