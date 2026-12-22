using System.Text;
using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Contracts.Customers;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class CustomerService : ICustomerService
{
    private const int MinFullNameLength = 2;
    private const int MaxFullNameLength = 150;
    private const int MaxEmailLength = 150;
    private const int MinPhoneDigits = 9;
    private const int MaxPhoneDigits = 15;

    private readonly ICustomerRepository _customerRepository;
    private readonly IAuthService _authService;

    public CustomerService(
        ICustomerRepository customerRepository,
        IAuthService authService)
    {
        _customerRepository = customerRepository ?? throw new ArgumentNullException(nameof(customerRepository));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
    }

    public async Task<OperationResult<CustomerDto>> CreateCustomerAsync(
        AuthSession? actor,
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<CustomerDto>.Fail("Vui lòng đăng nhập để đăng ký khách hàng thành viên.");
        }

        if (request is null)
        {
            return OperationResult<CustomerDto>.Fail("Thông tin khách hàng không hợp lệ.");
        }

        if (!TryValidateFullName(request.FullName, out var trimmedName, out var nameError))
        {
            return OperationResult<CustomerDto>.Fail(nameError);
        }

        if (!TryNormalizePhoneNumber(request.PhoneNumber, out var displayPhone, out var normalizedPhone, out var phoneError))
        {
            return OperationResult<CustomerDto>.Fail(phoneError);
        }

        if (!TryNormalizeEmail(request.Email, out var normalizedEmail, out var emailError))
        {
            return OperationResult<CustomerDto>.Fail(emailError);
        }

        var exists = await _customerRepository
            .ExistsByNormalizedPhoneAsync(normalizedPhone, excludeCustomerId: null, cancellationToken)
            .ConfigureAwait(false);

        if (exists)
        {
            return OperationResult<CustomerDto>.Fail(
                $"Số điện thoại '{displayPhone}' đã được đăng ký cho khách hàng thành viên khác.");
        }

        var nowUtc = DateTime.UtcNow;
        var customer = new Customer
        {
            FullName = trimmedName,
            PhoneNumber = displayPhone,
            NormalizedPhoneNumber = normalizedPhone,
            Email = normalizedEmail,
            LoyaltyPoints = 0,
            TotalSpent = 0m,
            IsActive = true,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        var created = await _customerRepository
            .AddAsync(customer, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult<CustomerDto>.Ok(ToDto(created));
    }

    public async Task<OperationResult<CustomerDto>> UpdateCustomerAsync(
        AuthSession? actor,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<CustomerDto>.Fail("Chỉ quản trị viên mới có quyền chỉnh sửa hồ sơ khách hàng.");
        }

        if (request is null)
        {
            return OperationResult<CustomerDto>.Fail("Thông tin cập nhật khách hàng không hợp lệ.");
        }

        if (request.Id <= 0)
        {
            return OperationResult<CustomerDto>.Fail("Mã định danh khách hàng không hợp lệ.");
        }

        if (!TryValidateFullName(request.FullName, out var trimmedName, out var nameError))
        {
            return OperationResult<CustomerDto>.Fail(nameError);
        }

        if (!TryNormalizePhoneNumber(request.PhoneNumber, out var displayPhone, out var normalizedPhone, out var phoneError))
        {
            return OperationResult<CustomerDto>.Fail(phoneError);
        }

        if (!TryNormalizeEmail(request.Email, out var normalizedEmail, out var emailError))
        {
            return OperationResult<CustomerDto>.Fail(emailError);
        }

        var existing = await _customerRepository
            .FindByIdAsync(request.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return OperationResult<CustomerDto>.Fail($"Không tìm thấy khách hàng có mã #{request.Id}.");
        }

        var duplicatePhone = await _customerRepository
            .ExistsByNormalizedPhoneAsync(normalizedPhone, excludeCustomerId: existing.Id, cancellationToken)
            .ConfigureAwait(false);

        if (duplicatePhone)
        {
            return OperationResult<CustomerDto>.Fail(
                $"Số điện thoại '{displayPhone}' đã được sử dụng bởi khách hàng thành viên khác.");
        }

        var updated = await _customerRepository
            .UpdateProfileAsync(
                existing.Id,
                trimmedName,
                displayPhone,
                normalizedPhone,
                normalizedEmail,
                request.IsActive,
                DateTime.UtcNow,
                cancellationToken)
            .ConfigureAwait(false);

        if (updated is null)
        {
            return OperationResult<CustomerDto>.Fail($"Không thể cập nhật khách hàng có mã #{request.Id}.");
        }

        return OperationResult<CustomerDto>.Ok(ToDto(updated));
    }

    public async Task<OperationResult<CustomerDto>> GetCustomerByIdAsync(
        AuthSession? actor,
        int customerId,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<CustomerDto>.Fail("Vui lòng đăng nhập để tra cứu khách hàng.");
        }

        if (customerId <= 0)
        {
            return OperationResult<CustomerDto>.Fail("Mã định danh khách hàng không hợp lệ.");
        }

        var customer = await _customerRepository
            .FindByIdAsync(customerId, cancellationToken)
            .ConfigureAwait(false);

        if (customer is null)
        {
            return OperationResult<CustomerDto>.Fail($"Không tìm thấy khách hàng có mã #{customerId}.");
        }

        return OperationResult<CustomerDto>.Ok(ToDto(customer));
    }

    public async Task<OperationResult<CustomerDto>> GetCustomerByPhoneAsync(
        AuthSession? actor,
        string phoneNumber,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<CustomerDto>.Fail("Vui lòng đăng nhập để tra cứu khách hàng.");
        }

        if (!TryNormalizePhoneNumber(phoneNumber, out var displayPhone, out var normalizedPhone, out var phoneError))
        {
            return OperationResult<CustomerDto>.Fail(phoneError);
        }

        var customer = await _customerRepository
            .FindByNormalizedPhoneAsync(normalizedPhone, cancellationToken)
            .ConfigureAwait(false);

        if (customer is null)
        {
            return OperationResult<CustomerDto>.Fail($"Không tìm thấy khách hàng thành viên với số điện thoại '{displayPhone}'.");
        }

        return OperationResult<CustomerDto>.Ok(ToDto(customer));
    }

    public async Task<OperationResult<IReadOnlyList<CustomerDto>>> SearchCustomersAsync(
        AuthSession? actor,
        CustomerSearchFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<IReadOnlyList<CustomerDto>>.Fail("Vui lòng đăng nhập để tìm kiếm khách hàng.");
        }

        var includeInactive = filter?.IncludeInactive ?? false;
        var customers = await _customerRepository
            .GetAllAsync(includeInactive, cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<Customer> query = customers;

        if (!string.IsNullOrWhiteSpace(filter?.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            query = query.Where(c =>
                c.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                c.PhoneNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                c.NormalizedPhoneNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(c.Email) &&
                 c.Email.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        var sortedDtos = query
            .OrderBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Id)
            .Select(ToDto)
            .ToList();

        return OperationResult<IReadOnlyList<CustomerDto>>.Ok(sortedDtos);
    }

    public async Task<OperationResult> SetCustomerActiveAsync(
        AuthSession? actor,
        int customerId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult.Fail("Chỉ quản trị viên mới có quyền khóa hoặc mở khóa khách hàng.");
        }

        if (customerId <= 0)
        {
            return OperationResult.Fail("Mã định danh khách hàng không hợp lệ.");
        }

        var updated = await _customerRepository
            .SetActiveAsync(customerId, isActive, DateTime.UtcNow, cancellationToken)
            .ConfigureAwait(false);

        if (!updated)
        {
            return OperationResult.Fail($"Không tìm thấy khách hàng có mã #{customerId}.");
        }

        return OperationResult.Ok();
    }

    public async Task<OperationResult<MemberSaleOrderDto>> CreateMemberOrderAsync(
        AuthSession? actor,
        CreateMemberSaleOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Vui lòng đăng nhập bằng tài khoản hợp lệ để lập hóa đơn thành viên.");
        }

        if (request is null)
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Thông tin lập hóa đơn thành viên không hợp lệ.");
        }

        if (request.CustomerId <= 0)
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Mã khách hàng thành viên phải lớn hơn 0.");
        }

        if (request.Items is null || request.Items.Count == 0)
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Giỏ hàng phải có ít nhất một sản phẩm.");
        }

        if (!Enum.IsDefined(request.PaymentMethod))
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Phương thức thanh toán không hợp lệ.");
        }

        if (request.DiscountPercent < 0m || request.DiscountPercent > 100m)
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Phần trăm chiết khấu phải nằm trong khoảng từ 0 đến 100.");
        }

        if (request.AmountPaid < 0m)
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Số tiền khách đưa không được âm.");
        }

        if (request.PointsToRedeem < 0)
        {
            return OperationResult<MemberSaleOrderDto>.Fail("Số điểm muốn đổi không được âm.");
        }

        if (!PosOrderService.TryMergeItems(request.Items, out var mergedItems, out var mergeError))
        {
            return OperationResult<MemberSaleOrderDto>.Fail(mergeError);
        }

        var command = new CreateMemberOrderTransactionCommand(
            StaffId: actor!.StaffId,
            CustomerId: request.CustomerId,
            PaymentMethod: request.PaymentMethod,
            DiscountPercent: request.DiscountPercent,
            PointsToRedeem: request.PointsToRedeem,
            AmountPaid: request.AmountPaid,
            Items: mergedItems);

        var result = await _customerRepository
            .CreateMemberOrderAtomicAsync(command, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded || result.Data is null)
        {
            return OperationResult<MemberSaleOrderDto>.Fail(
                result.ErrorMessage ?? "Không thể lập hóa đơn thành viên.");
        }

        var tx = result.Data;
        var dto = new MemberSaleOrderDto(
            Order: PosOrderService.ToDto(tx.Order),
            CustomerId: tx.CustomerId,
            CustomerPhone: tx.CustomerPhone,
            PointsRedeemed: tx.PointsRedeemed,
            LoyaltyDiscountAmount: tx.LoyaltyDiscountAmount,
            PointsEarned: tx.PointsEarned,
            RemainingLoyaltyPoints: tx.RemainingLoyaltyPoints);

        return OperationResult<MemberSaleOrderDto>.Ok(dto);
    }

    public async Task<OperationResult<IReadOnlyList<SaleOrderDto>>> GetCustomerPurchaseHistoryAsync(
        AuthSession? actor,
        int customerId,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<IReadOnlyList<SaleOrderDto>>.Fail("Vui lòng đăng nhập để xem lịch sử mua hàng.");
        }

        if (customerId <= 0)
        {
            return OperationResult<IReadOnlyList<SaleOrderDto>>.Fail("Mã định danh khách hàng không hợp lệ.");
        }

        var customer = await _customerRepository
            .FindByIdAsync(customerId, cancellationToken)
            .ConfigureAwait(false);

        if (customer is null)
        {
            return OperationResult<IReadOnlyList<SaleOrderDto>>.Fail($"Không tìm thấy khách hàng có mã #{customerId}.");
        }

        var orders = await _customerRepository
            .GetPurchaseHistoryAsync(customerId, cancellationToken)
            .ConfigureAwait(false);

        var dtos = orders
            .OrderByDescending(o => o.CreatedAtUtc)
            .ThenByDescending(o => o.Id)
            .Select(PosOrderService.ToDto)
            .ToList();

        return OperationResult<IReadOnlyList<SaleOrderDto>>.Ok(dtos);
    }

    public static bool TryNormalizePhoneNumber(
        string? rawPhone,
        out string displayPhone,
        out string normalizedPhone,
        out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(rawPhone))
        {
            displayPhone = string.Empty;
            normalizedPhone = string.Empty;
            errorMessage = "Số điện thoại không được để trống.";
            return false;
        }

        var trimmed = rawPhone.Trim();
        var sb = new StringBuilder(trimmed.Length);

        foreach (var ch in trimmed)
        {
            if (char.IsWhiteSpace(ch) || ch == '-' || ch == '.')
            {
                continue;
            }

            sb.Append(ch);
        }

        var compact = sb.ToString();
        if (compact.Length == 0)
        {
            displayPhone = string.Empty;
            normalizedPhone = string.Empty;
            errorMessage = "Số điện thoại không hợp lệ.";
            return false;
        }

        var startIndex = compact[0] == '+' ? 1 : 0;
        var digitCount = compact.Length - startIndex;

        if (digitCount < MinPhoneDigits || digitCount > MaxPhoneDigits)
        {
            displayPhone = string.Empty;
            normalizedPhone = string.Empty;
            errorMessage = $"Số điện thoại phải chứa từ {MinPhoneDigits} đến {MaxPhoneDigits} chữ số.";
            return false;
        }

        for (var i = startIndex; i < compact.Length; i++)
        {
            if (compact[i] is < '0' or > '9')
            {
                displayPhone = string.Empty;
                normalizedPhone = string.Empty;
                errorMessage = "Số điện thoại chỉ được chứa chữ số (tùy chọn dấu '+' ở đầu) và dấu phân cách khoảng trắng, '-', '.'.";
                return false;
            }
        }

        displayPhone = trimmed;
        normalizedPhone = compact;
        errorMessage = string.Empty;
        return true;
    }

    private static bool TryValidateFullName(string? rawName, out string trimmedName, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            trimmedName = string.Empty;
            errorMessage = "Họ tên khách hàng không được để trống.";
            return false;
        }

        trimmedName = rawName.Trim();
        if (trimmedName.Length < MinFullNameLength || trimmedName.Length > MaxFullNameLength)
        {
            errorMessage = $"Họ tên khách hàng phải có độ dài từ {MinFullNameLength} đến {MaxFullNameLength} ký tự.";
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    private static bool TryNormalizeEmail(string? rawEmail, out string? normalizedEmail, out string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(rawEmail))
        {
            normalizedEmail = null;
            errorMessage = string.Empty;
            return true;
        }

        var trimmed = rawEmail.Trim();
        if (trimmed.Length > MaxEmailLength)
        {
            normalizedEmail = null;
            errorMessage = $"Email không được vượt quá {MaxEmailLength} ký tự.";
            return false;
        }

        foreach (var ch in trimmed)
        {
            if (char.IsWhiteSpace(ch))
            {
                normalizedEmail = null;
                errorMessage = "Email không được chứa khoảng trắng.";
                return false;
            }
        }

        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 ||
            atIndex >= trimmed.Length - 1 ||
            trimmed.IndexOf('@', atIndex + 1) >= 0)
        {
            normalizedEmail = null;
            errorMessage = "Định dạng email không hợp lệ.";
            return false;
        }

        var domain = trimmed[(atIndex + 1)..];
        if (domain.StartsWith('.') || domain.EndsWith('.'))
        {
            normalizedEmail = null;
            errorMessage = "Định dạng email không hợp lệ.";
            return false;
        }

        normalizedEmail = trimmed;
        errorMessage = string.Empty;
        return true;
    }

    private static CustomerDto ToDto(Customer customer) =>
        new(
            customer.Id,
            customer.FullName,
            customer.PhoneNumber,
            customer.Email,
            customer.LoyaltyPoints,
            customer.TotalSpent,
            customer.IsActive,
            customer.CreatedAtUtc);
}
