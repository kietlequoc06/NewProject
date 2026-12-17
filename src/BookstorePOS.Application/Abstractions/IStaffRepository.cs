using BookstorePOS.Domain.Entities;

namespace BookstorePOS.Application.Abstractions;

public interface IStaffRepository
{
    Task<StaffAccount?> FindByNormalizedUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken = default);

    Task<StaffAccount?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffAccount>> GetAllOrderedByIdAsync(
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByNormalizedUsernameAsync(
        string normalizedUsername,
        CancellationToken cancellationToken = default);

    Task<StaffAccount> AddAsync(
        StaffAccount staffAccount,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(
        StaffAccount staffAccount,
        CancellationToken cancellationToken = default);
}
