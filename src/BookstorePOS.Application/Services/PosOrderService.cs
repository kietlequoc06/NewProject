using System.Globalization;
using System.Text;
using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class PosOrderService : IPosOrderService
{
    private readonly IPosOrderRepository _posOrderRepository;
    private readonly IAuthService _authService;

    public PosOrderService(
        IPosOrderRepository posOrderRepository,
        IAuthService authService)
    {
        _posOrderRepository = posOrderRepository ?? throw new ArgumentNullException(nameof(posOrderRepository));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
    }

    public async Task<OperationResult<SaleOrderDto>> CreateOrderAsync(
        AuthSession? actor,
        CreateSaleOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<SaleOrderDto>.Fail("Vui lòng đăng nhập bằng tài khoản hợp lệ để lập hóa đơn.");
        }

        if (request is null)
        {
            return OperationResult<SaleOrderDto>.Fail("Thông tin lập hóa đơn không hợp lệ.");
        }

        if (request.Items is null || request.Items.Count == 0)
        {
            return OperationResult<SaleOrderDto>.Fail("Giỏ hàng phải có ít nhất một sản phẩm.");
        }

        if (!Enum.IsDefined(request.PaymentMethod))
        {
            return OperationResult<SaleOrderDto>.Fail("Phương thức thanh toán không hợp lệ.");
        }

        if (request.DiscountPercent < 0m || request.DiscountPercent > 100m)
        {
            return OperationResult<SaleOrderDto>.Fail("Phần trăm chiết khấu phải nằm trong khoảng từ 0 đến 100.");
        }

        if (request.AmountPaid < 0m)
        {
            return OperationResult<SaleOrderDto>.Fail("Số tiền khách đưa không được âm.");
        }

        if (!TryMergeItems(request.Items, out var mergedItems, out var mergeError))
        {
            return OperationResult<SaleOrderDto>.Fail(mergeError);
        }

        var normalizedCustomerName = string.IsNullOrWhiteSpace(request.CustomerName)
            ? null
            : request.CustomerName.Trim();

        var command = new CreateOrderTransactionCommand(
            StaffId: actor!.StaffId,
            CustomerName: normalizedCustomerName,
            PaymentMethod: request.PaymentMethod,
            DiscountPercent: request.DiscountPercent,
            AmountPaid: request.AmountPaid,
            Items: mergedItems);

        var createResult = await _posOrderRepository
            .CreateOrderAtomicAsync(command, cancellationToken)
            .ConfigureAwait(false);

        if (!createResult.Succeeded || createResult.Data is null)
        {
            return OperationResult<SaleOrderDto>.Fail(
                createResult.ErrorMessage ?? "Không thể lập hóa đơn bán hàng.");
        }

        return OperationResult<SaleOrderDto>.Ok(ToDto(createResult.Data));
    }

    public async Task<OperationResult<SaleOrderDto>> GetOrderByIdAsync(
        AuthSession? actor,
        int orderId,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<SaleOrderDto>.Fail("Vui lòng đăng nhập để tra cứu hóa đơn.");
        }

        if (orderId <= 0)
        {
            return OperationResult<SaleOrderDto>.Fail("Mã định danh hóa đơn không hợp lệ.");
        }

        var order = await _posOrderRepository
            .FindByIdAsync(orderId, cancellationToken)
            .ConfigureAwait(false);

        if (order is null)
        {
            return OperationResult<SaleOrderDto>.Fail("Không tìm thấy hóa đơn.");
        }

        if (!CanAccessOrder(actor!, order))
        {
            return OperationResult<SaleOrderDto>.Fail("Bạn chỉ có quyền xem hóa đơn do chính mình lập.");
        }

        return OperationResult<SaleOrderDto>.Ok(ToDto(order));
    }

    public async Task<OperationResult<SaleOrderDto>> GetOrderByCodeAsync(
        AuthSession? actor,
        string orderCode,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<SaleOrderDto>.Fail("Vui lòng đăng nhập để tra cứu hóa đơn.");
        }

        if (string.IsNullOrWhiteSpace(orderCode))
        {
            return OperationResult<SaleOrderDto>.Fail("Mã hóa đơn không được để trống.");
        }

        var normalizedCode = orderCode.Trim().ToUpperInvariant();
        var order = await _posOrderRepository
            .FindByOrderCodeAsync(normalizedCode, cancellationToken)
            .ConfigureAwait(false);

        if (order is null)
        {
            return OperationResult<SaleOrderDto>.Fail($"Không tìm thấy hóa đơn với mã '{orderCode.Trim()}'.");
        }

        if (!CanAccessOrder(actor!, order))
        {
            return OperationResult<SaleOrderDto>.Fail("Bạn chỉ có quyền xem hóa đơn do chính mình lập.");
        }

        return OperationResult<SaleOrderDto>.Ok(ToDto(order));
    }

    public async Task<OperationResult<IReadOnlyList<SaleOrderDto>>> GetOrdersAsync(
        AuthSession? actor,
        OrderQueryFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<IReadOnlyList<SaleOrderDto>>.Fail("Vui lòng đăng nhập để xem lịch sử hóa đơn.");
        }

        var isAdmin = _authService.HasPermission(actor, UserRole.Admin);
        int? effectiveStaffId;

        if (isAdmin)
        {
            effectiveStaffId = filter?.StaffId;
        }
        else
        {
            if (filter?.StaffId is not null && filter.StaffId.Value != actor!.StaffId)
            {
                return OperationResult<IReadOnlyList<SaleOrderDto>>.Fail(
                    "Thu ngân không có quyền xem hóa đơn của nhân viên khác.");
            }

            effectiveStaffId = actor!.StaffId;
        }

        var orders = await _posOrderRepository
            .GetOrdersAsync(effectiveStaffId, cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<SaleOrder> query = orders;

        if (filter?.FromUtc is not null)
        {
            var fromUtc = NormalizeUtc(filter.FromUtc.Value);
            query = query.Where(o => NormalizeUtc(o.CreatedAtUtc) >= fromUtc);
        }

        if (filter?.ToUtc is not null)
        {
            var toUtc = NormalizeUtc(filter.ToUtc.Value);
            query = query.Where(o => NormalizeUtc(o.CreatedAtUtc) <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(filter?.OrderCodeKeyword))
        {
            var keyword = filter.OrderCodeKeyword.Trim();
            query = query.Where(o => o.OrderCode.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        var sortedDtos = query
            .OrderByDescending(o => o.CreatedAtUtc)
            .ThenByDescending(o => o.Id)
            .Select(ToDto)
            .ToList();

        return OperationResult<IReadOnlyList<SaleOrderDto>>.Ok(sortedDtos);
    }

    public async Task<OperationResult<string>> FormatReceiptTextAsync(
        AuthSession? actor,
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var orderResult = await GetOrderByIdAsync(actor, orderId, cancellationToken).ConfigureAwait(false);
        if (!orderResult.Succeeded || orderResult.Data is null)
        {
            return OperationResult<string>.Fail(orderResult.ErrorMessage ?? "Không thể xuất biên lai hóa đơn.");
        }

        var receipt = BuildReceiptText(orderResult.Data);
        return OperationResult<string>.Ok(receipt);
    }

    private bool CanAccessOrder(AuthSession actor, SaleOrder order) =>
        _authService.HasPermission(actor, UserRole.Admin) || order.StaffId == actor.StaffId;

    internal static bool TryMergeItems(
        IReadOnlyList<SaleOrderItemRequest> rawItems,
        out IReadOnlyList<MergedOrderItem> mergedItems,
        out string errorMessage)
    {
        var quantitiesByBookId = new Dictionary<int, int>();
        var insertionOrder = new List<int>();

        foreach (var item in rawItems)
        {
            if (item is null)
            {
                mergedItems = Array.Empty<MergedOrderItem>();
                errorMessage = "Giỏ hàng chứa dòng sản phẩm không hợp lệ.";
                return false;
            }

            if (item.BookId <= 0)
            {
                mergedItems = Array.Empty<MergedOrderItem>();
                errorMessage = "Mã sách trong giỏ hàng phải lớn hơn 0.";
                return false;
            }

            if (item.Quantity <= 0)
            {
                mergedItems = Array.Empty<MergedOrderItem>();
                errorMessage = "Số lượng mua của mỗi sách phải lớn hơn 0.";
                return false;
            }

            if (quantitiesByBookId.TryGetValue(item.BookId, out var existingQty))
            {
                try
                {
                    quantitiesByBookId[item.BookId] = checked(existingQty + item.Quantity);
                }
                catch (OverflowException)
                {
                    mergedItems = Array.Empty<MergedOrderItem>();
                    errorMessage = "Tổng số lượng mua vượt quá giới hạn cho phép.";
                    return false;
                }
            }
            else
            {
                quantitiesByBookId[item.BookId] = item.Quantity;
                insertionOrder.Add(item.BookId);
            }
        }

        mergedItems = insertionOrder
            .Select(bookId => new MergedOrderItem(bookId, quantitiesByBookId[bookId]))
            .ToList();
        errorMessage = string.Empty;
        return true;
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;

    internal static SaleOrderDto ToDto(SaleOrder order)
    {
        var items = order.Items
            .OrderBy(i => i.Id)
            .Select(i => new SaleOrderItemDto(
                i.BookId,
                i.BookIsbnSnapshot,
                i.BookTitleSnapshot,
                i.UnitPriceSnapshot,
                i.Quantity,
                i.LineTotal))
            .ToList();

        return new SaleOrderDto(
            order.Id,
            order.OrderCode,
            order.StaffId,
            order.Staff?.FullName ?? string.Empty,
            order.CustomerName,
            order.Subtotal,
            order.DiscountPercent,
            order.DiscountAmount,
            order.TotalAmount,
            order.PaymentMethod,
            order.AmountPaid,
            order.ChangeAmount,
            order.CreatedAtUtc,
            items);
    }

    internal static string BuildReceiptText(SaleOrderDto order)
    {
        const string divider = "================================================";
        const string thinDivider = "------------------------------------------------";

        var sb = new StringBuilder();
        sb.AppendLine(divider);
        sb.AppendLine("         BOOKSTORE POS - HOA DON BAN HANG       ");
        sb.AppendLine(divider);
        sb.AppendLine($"Ma hoa don   : {order.OrderCode}");
        sb.AppendLine($"Thoi gian UTC: {order.CreatedAtUtc:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"Thu ngan     : {order.StaffName}");

        if (!string.IsNullOrWhiteSpace(order.CustomerName))
        {
            sb.AppendLine($"Khach hang   : {order.CustomerName}");
        }

        sb.AppendLine(thinDivider);
        sb.AppendLine("DANH SACH SAN PHAM:");

        var index = 1;
        foreach (var item in order.Items)
        {
            sb.AppendLine($"{index}. {item.Title} (ISBN: {item.Isbn})");
            sb.AppendLine($"   SL: {item.Quantity} x {FormatAmount(item.UnitPrice)} = {FormatAmount(item.LineTotal)}");
            index++;
        }

        sb.AppendLine(thinDivider);
        sb.AppendLine($"Tam tinh        : {FormatAmount(order.Subtotal)}");
        sb.AppendLine($"Chiet khau ({order.DiscountPercent:0.##}%): -{FormatAmount(order.DiscountAmount)}");
        sb.AppendLine($"Tong thanh toan : {FormatAmount(order.TotalAmount)}");
        sb.AppendLine($"Thanh toan      : {FormatPaymentMethod(order.PaymentMethod)}");
        sb.AppendLine($"Tien khach dua  : {FormatAmount(order.AmountPaid)}");
        sb.AppendLine($"Tien thoi lai   : {FormatAmount(order.ChangeAmount)}");
        sb.AppendLine(divider);
        sb.AppendLine("     Cam on quy khach! Hen gap lai!             ");
        sb.AppendLine(divider);

        return sb.ToString();
    }

    private static string FormatAmount(decimal amount) =>
        amount == Math.Truncate(amount)
            ? amount.ToString("N0", CultureInfo.InvariantCulture)
            : amount.ToString("N2", CultureInfo.InvariantCulture);

    private static string FormatPaymentMethod(PaymentMethod paymentMethod) => paymentMethod switch
    {
        PaymentMethod.Cash => "Tien mat (Cash)",
        PaymentMethod.BankTransfer => "Chuyen khoan (BankTransfer)",
        PaymentMethod.Card => "The (Card)",
        _ => paymentMethod.ToString()
    };
}
