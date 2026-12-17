using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Domain.Contracts.Auth;

public interface IAuthService
{
    Task<AuthResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    bool HasPermission(AuthSession? session, UserRole requiredRole);
}
