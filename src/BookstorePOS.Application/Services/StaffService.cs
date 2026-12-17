using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class StaffService : IStaffService
{
    private const int MinUsernameLength = 3;
    private const int MaxUsernameLength = 50;
    private const int MinPasswordLength = 6;

    private readonly IStaffRepository _staffRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthService _authService;

    public StaffService(
        IStaffRepository staffRepository,
        IPasswordHasher passwordHasher,
        IAuthService authService)
    {
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _passwordHasher = passwordHasher ?? throw new ArgumentNullException(nameof(passwordHasher));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
    }

    public async Task<OperationResult<StaffDto>> CreateStaffAsync(
        AuthSession? actor,
        CreateStaffRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<StaffDto>.Fail("Chỉ quản trị viên (Admin) mới có quyền tạo tài khoản nhân viên.");
        }

        if (request is null)
        {
            return OperationResult<StaffDto>.Fail("Thông tin tạo nhân viên không hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return OperationResult<StaffDto>.Fail("Tên đăng nhập không được để trống.");
        }

        var trimmedUsername = request.Username.Trim();
        if (trimmedUsername.Length < MinUsernameLength || trimmedUsername.Length > MaxUsernameLength)
        {
            return OperationResult<StaffDto>.Fail(
                $"Tên đăng nhập phải có độ dài từ {MinUsernameLength} đến {MaxUsernameLength} ký tự.");
        }

        if (trimmedUsername.Any(char.IsWhiteSpace))
        {
            return OperationResult<StaffDto>.Fail("Tên đăng nhập không được chứa khoảng trắng.");
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < MinPasswordLength)
        {
            return OperationResult<StaffDto>.Fail(
                $"Mật khẩu phải có độ dài tối thiểu {MinPasswordLength} ký tự.");
        }

        if (string.IsNullOrWhiteSpace(request.FullName))
        {
            return OperationResult<StaffDto>.Fail("Họ tên nhân viên không được để trống.");
        }

        if (!Enum.IsDefined(request.Role))
        {
            return OperationResult<StaffDto>.Fail("Vai trò nhân viên không hợp lệ.");
        }

        var normalizedUsername = trimmedUsername.ToUpperInvariant();
        var exists = await _staffRepository
            .ExistsByNormalizedUsernameAsync(normalizedUsername, cancellationToken)
            .ConfigureAwait(false);

        if (exists)
        {
            return OperationResult<StaffDto>.Fail($"Tên đăng nhập '{trimmedUsername}' đã tồn tại.");
        }

        var newAccount = new StaffAccount
        {
            Username = trimmedUsername,
            NormalizedUsername = normalizedUsername,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            FullName = request.FullName.Trim(),
            Role = request.Role,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        var savedAccount = await _staffRepository
            .AddAsync(newAccount, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult<StaffDto>.Ok(ToDto(savedAccount));
    }

    public async Task<OperationResult<IReadOnlyList<StaffDto>>> GetAllStaffAsync(
        AuthSession? actor,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<IReadOnlyList<StaffDto>>.Fail(
                "Chỉ quản trị viên (Admin) mới có quyền xem danh sách nhân viên.");
        }

        var accounts = await _staffRepository
            .GetAllOrderedByIdAsync(cancellationToken)
            .ConfigureAwait(false);

        var staffDtos = accounts.Select(ToDto).ToList();
        return OperationResult<IReadOnlyList<StaffDto>>.Ok(staffDtos);
    }

    public async Task<OperationResult> SetStaffActiveAsync(
        AuthSession? actor,
        int staffId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult.Fail("Chỉ quản trị viên (Admin) mới có quyền thay đổi trạng thái nhân viên.");
        }

        if (!isActive && actor!.StaffId == staffId)
        {
            return OperationResult.Fail("Quản trị viên không thể tự vô hiệu hóa tài khoản của chính mình.");
        }

        if (staffId <= 0)
        {
            return OperationResult.Fail("Không tìm thấy tài khoản nhân viên.");
        }

        var account = await _staffRepository
            .FindByIdAsync(staffId, cancellationToken)
            .ConfigureAwait(false);

        if (account is null)
        {
            return OperationResult.Fail("Không tìm thấy tài khoản nhân viên.");
        }

        account.IsActive = isActive;
        await _staffRepository.UpdateAsync(account, cancellationToken).ConfigureAwait(false);
        return OperationResult.Ok();
    }

    private static StaffDto ToDto(StaffAccount account) =>
        new(account.Id, account.Username, account.FullName, account.Role, account.IsActive);
}
