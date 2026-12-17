using BookstorePOS.Domain.Contracts.Common;

namespace BookstorePOS.Domain.Contracts.Auth;

public interface IStaffService
{
    Task<OperationResult<StaffDto>> CreateStaffAsync(
        AuthSession? actor,
        CreateStaffRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<StaffDto>>> GetAllStaffAsync(
        AuthSession? actor,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SetStaffActiveAsync(
        AuthSession? actor,
        int staffId,
        bool isActive,
        CancellationToken cancellationToken = default);
}
