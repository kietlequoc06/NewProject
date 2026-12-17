using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Domain.Contracts.Auth;

public sealed record LoginRequest(string Username, string Password);

public sealed record AuthSession(int StaffId, string Username, string FullName, UserRole Role);

public sealed record AuthResult(bool Succeeded, AuthSession? Session = null, string? ErrorMessage = null)
{
    public static AuthResult Ok(AuthSession session) => new(true, session, null);
    public static AuthResult Fail(string errorMessage) => new(false, null, errorMessage);
}

public sealed record CreateStaffRequest(string Username, string Password, string FullName, UserRole Role);

public sealed record StaffDto(int Id, string Username, string FullName, UserRole Role, bool IsActive);
