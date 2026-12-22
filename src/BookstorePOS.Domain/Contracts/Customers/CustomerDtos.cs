using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Domain.Contracts.Customers;

public sealed record CreateCustomerRequest(
    string FullName,
    string PhoneNumber,
    string? Email = null);

public sealed record UpdateCustomerRequest(
    int Id,
    string FullName,
    string PhoneNumber,
    string? Email = null,
    bool IsActive = true);

public sealed record CustomerSearchFilter(
    string? Keyword = null,
    bool IncludeInactive = false);

public sealed record CustomerDto(
    int Id,
    string FullName,
    string PhoneNumber,
    string? Email,
    int LoyaltyPoints,
    decimal TotalSpent,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreateMemberSaleOrderRequest(
    int CustomerId,
    IReadOnlyList<SaleOrderItemRequest> Items,
    PaymentMethod PaymentMethod,
    decimal AmountPaid,
    decimal DiscountPercent = 0m,
    int PointsToRedeem = 0);

public sealed record MemberSaleOrderDto(
    SaleOrderDto Order,
    int CustomerId,
    string CustomerPhone,
    int PointsRedeemed,
    decimal LoyaltyDiscountAmount,
    int PointsEarned,
    int RemainingLoyaltyPoints);
