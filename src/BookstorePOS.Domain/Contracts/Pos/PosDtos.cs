using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Domain.Contracts.Pos;

public sealed record SaleOrderItemRequest(int BookId, int Quantity);

public sealed record CreateSaleOrderRequest(
    IReadOnlyList<SaleOrderItemRequest> Items,
    PaymentMethod PaymentMethod,
    decimal AmountPaid,
    decimal DiscountPercent = 0m,
    string? CustomerName = null);

public sealed record SaleOrderItemDto(
    int BookId,
    string Isbn,
    string Title,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal);

public sealed record SaleOrderDto(
    int Id,
    string OrderCode,
    int StaffId,
    string StaffName,
    string? CustomerName,
    decimal Subtotal,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal TotalAmount,
    PaymentMethod PaymentMethod,
    decimal AmountPaid,
    decimal ChangeAmount,
    DateTime CreatedAtUtc,
    IReadOnlyList<SaleOrderItemDto> Items);

public sealed record OrderQueryFilter(
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    int? StaffId = null,
    string? OrderCodeKeyword = null);
