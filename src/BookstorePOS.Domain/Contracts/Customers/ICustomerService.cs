using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Contracts.Pos;

namespace BookstorePOS.Domain.Contracts.Customers;

public interface ICustomerService
{
    Task<OperationResult<CustomerDto>> CreateCustomerAsync(
        AuthSession? actor,
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<CustomerDto>> UpdateCustomerAsync(
        AuthSession? actor,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<CustomerDto>> GetCustomerByIdAsync(
        AuthSession? actor,
        int customerId,
        CancellationToken cancellationToken = default);

    Task<OperationResult<CustomerDto>> GetCustomerByPhoneAsync(
        AuthSession? actor,
        string phoneNumber,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<CustomerDto>>> SearchCustomersAsync(
        AuthSession? actor,
        CustomerSearchFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SetCustomerActiveAsync(
        AuthSession? actor,
        int customerId,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<OperationResult<MemberSaleOrderDto>> CreateMemberOrderAsync(
        AuthSession? actor,
        CreateMemberSaleOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<SaleOrderDto>>> GetCustomerPurchaseHistoryAsync(
        AuthSession? actor,
        int customerId,
        CancellationToken cancellationToken = default);
}
