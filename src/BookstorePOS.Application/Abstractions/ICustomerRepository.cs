using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Abstractions;

public sealed record CreateMemberOrderTransactionCommand(
    int StaffId,
    int CustomerId,
    PaymentMethod PaymentMethod,
    decimal DiscountPercent,
    int PointsToRedeem,
    decimal AmountPaid,
    IReadOnlyList<MergedOrderItem> Items);

public sealed record MemberOrderTransactionResult(
    SaleOrder Order,
    int CustomerId,
    string CustomerPhone,
    int PointsRedeemed,
    decimal LoyaltyDiscountAmount,
    int PointsEarned,
    int RemainingLoyaltyPoints);

public interface ICustomerRepository
{
    Task<Customer?> FindByIdAsync(
        int customerId,
        CancellationToken cancellationToken = default);

    Task<Customer?> FindByNormalizedPhoneAsync(
        string normalizedPhoneNumber,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByNormalizedPhoneAsync(
        string normalizedPhoneNumber,
        int? excludeCustomerId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Customer>> GetAllAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<Customer> AddAsync(
        Customer customer,
        CancellationToken cancellationToken = default);

    Task<Customer?> UpdateProfileAsync(
        int customerId,
        string fullName,
        string phoneNumber,
        string normalizedPhoneNumber,
        string? email,
        bool isActive,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> SetActiveAsync(
        int customerId,
        bool isActive,
        DateTime updatedAtUtc,
        CancellationToken cancellationToken = default);

    Task<OperationResult<MemberOrderTransactionResult>> CreateMemberOrderAtomicAsync(
        CreateMemberOrderTransactionCommand command,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SaleOrder>> GetPurchaseHistoryAsync(
        int customerId,
        CancellationToken cancellationToken = default);
}
