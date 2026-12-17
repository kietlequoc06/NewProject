using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class AuthService : IAuthService
{
    private readonly IStaffRepository _staffRepository;
    private readonly IPasswordHasher _passwordHasher;

    public AuthService(IStaffRepository staffRepository, IPasswordHasher passwordHasher)
    {
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _passwordHasher = passwordHasher ?? throw new ArgumentNullException(nameof(passwordHasher));
    }

    public async Task<AuthResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return AuthResult.Fail("Tên đăng nhập và mật khẩu không được để trống.");
        }

        var normalizedUsername = request.Username.Trim().ToUpperInvariant();
        var account = await _staffRepository
            .FindByNormalizedUsernameAsync(normalizedUsername, cancellationToken)
            .ConfigureAwait(false);

        if (account is null || !_passwordHasher.VerifyPassword(request.Password, account.PasswordHash))
        {
            return AuthResult.Fail("Tên đăng nhập hoặc mật khẩu không đúng.");
        }

        if (!account.IsActive)
        {
            return AuthResult.Fail("Tài khoản đã bị khóa hoặc vô hiệu hóa. Vui lòng liên hệ quản trị viên.");
        }

        var session = new AuthSession(
            account.Id,
            account.Username,
            account.FullName,
            account.Role);

        return AuthResult.Ok(session);
    }

    public bool HasPermission(AuthSession? session, UserRole requiredRole)
    {
        if (session is null || !Enum.IsDefined(requiredRole))
        {
            return false;
        }

        return session.Role switch
        {
            UserRole.Admin => true,
            UserRole.Cashier => requiredRole == UserRole.Cashier,
            _ => false
        };
    }
}
