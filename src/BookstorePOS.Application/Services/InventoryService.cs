using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class InventoryService : IInventoryService
{
    private const int MinSupplierNameLength = 2;
    private const int MaxSupplierNameLength = 150;

    private readonly IInventoryRepository _inventoryRepository;
    private readonly IAuthService _authService;

    public InventoryService(
        IInventoryRepository inventoryRepository,
        IAuthService authService)
    {
        _inventoryRepository = inventoryRepository ?? throw new ArgumentNullException(nameof(inventoryRepository));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
    }

    public async Task<OperationResult<StockReceiptDto>> CreateStockReceiptAsync(
        AuthSession? actor,
        CreateStockReceiptRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<StockReceiptDto>.Fail(
                "Chỉ Quản trị viên (Admin) mới có quyền lập phiếu nhập kho.");
        }

        if (request is null)
        {
            return OperationResult<StockReceiptDto>.Fail("Thông tin phiếu nhập kho không hợp lệ.");
        }

        var normalizedSupplierName = request.SupplierName?.Trim() ?? string.Empty;
        if (normalizedSupplierName.Length < MinSupplierNameLength ||
            normalizedSupplierName.Length > MaxSupplierNameLength)
        {
            return OperationResult<StockReceiptDto>.Fail(
                $"Tên nhà cung cấp phải có độ dài từ {MinSupplierNameLength} đến {MaxSupplierNameLength} ký tự.");
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(request.Notes)
            ? null
            : request.Notes.Trim();

        if (request.Items is null || request.Items.Count == 0)
        {
            return OperationResult<StockReceiptDto>.Fail(
                "Phiếu nhập kho phải có ít nhất một dòng sản phẩm.");
        }

        var seenBookIds = new HashSet<int>();
        var validatedItems = new List<CreateStockReceiptItemCommand>(request.Items.Count);

        foreach (var item in request.Items)
        {
            if (item is null)
            {
                return OperationResult<StockReceiptDto>.Fail(
                    "Phiếu nhập kho chứa dòng sản phẩm không hợp lệ.");
            }

            if (item.BookId <= 0)
            {
                return OperationResult<StockReceiptDto>.Fail(
                    "Mã sách trong phiếu nhập kho phải lớn hơn 0.");
            }

            if (item.Quantity <= 0)
            {
                return OperationResult<StockReceiptDto>.Fail(
                    "Số lượng nhập của mỗi sách phải lớn hơn 0.");
            }

            if (item.UnitCost <= 0m)
            {
                return OperationResult<StockReceiptDto>.Fail(
                    "Giá vốn nhập của mỗi sách phải lớn hơn 0.");
            }

            if (!seenBookIds.Add(item.BookId))
            {
                return OperationResult<StockReceiptDto>.Fail(
                    $"Sách #{item.BookId} bị lặp nhiều dòng trong cùng một phiếu nhập kho.");
            }

            validatedItems.Add(new CreateStockReceiptItemCommand(
                item.BookId,
                item.Quantity,
                item.UnitCost));
        }

        var command = new CreateStockReceiptTransactionCommand(
            StaffId: actor!.StaffId,
            SupplierName: normalizedSupplierName,
            Notes: normalizedNotes,
            Items: validatedItems);

        var createResult = await _inventoryRepository
            .CreateStockReceiptAtomicAsync(command, cancellationToken)
            .ConfigureAwait(false);

        if (!createResult.Succeeded || createResult.Data is null)
        {
            return OperationResult<StockReceiptDto>.Fail(
                createResult.ErrorMessage ?? "Không thể lập phiếu nhập kho.");
        }

        return OperationResult<StockReceiptDto>.Ok(ToReceiptDto(createResult.Data));
    }

    public async Task<OperationResult<StockReceiptDto>> GetStockReceiptByIdAsync(
        AuthSession? actor,
        int receiptId,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<StockReceiptDto>.Fail(
                "Chỉ Quản trị viên (Admin) mới có quyền xem chi tiết phiếu nhập kho.");
        }

        if (receiptId <= 0)
        {
            return OperationResult<StockReceiptDto>.Fail("Mã định danh phiếu nhập không hợp lệ.");
        }

        var receipt = await _inventoryRepository
            .FindByIdAsync(receiptId, cancellationToken)
            .ConfigureAwait(false);

        if (receipt is null)
        {
            return OperationResult<StockReceiptDto>.Fail("Không tìm thấy phiếu nhập kho.");
        }

        return OperationResult<StockReceiptDto>.Ok(ToReceiptDto(receipt));
    }

    public async Task<OperationResult<IReadOnlyList<StockReceiptDto>>> GetStockReceiptsAsync(
        AuthSession? actor,
        StockReceiptQueryFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<IReadOnlyList<StockReceiptDto>>.Fail(
                "Chỉ Quản trị viên (Admin) mới có quyền xem lịch sử phiếu nhập kho.");
        }

        var receipts = await _inventoryRepository
            .GetStockReceiptsAsync(cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<StockReceipt> query = receipts;

        if (filter?.FromUtc is not null)
        {
            var fromUtc = NormalizeUtc(filter.FromUtc.Value);
            query = query.Where(r => NormalizeUtc(r.CreatedAtUtc) >= fromUtc);
        }

        if (filter?.ToUtc is not null)
        {
            var toUtc = NormalizeUtc(filter.ToUtc.Value);
            query = query.Where(r => NormalizeUtc(r.CreatedAtUtc) <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(filter?.SupplierKeyword))
        {
            var supplierKeyword = filter.SupplierKeyword.Trim();
            query = query.Where(r => r.SupplierName.Contains(supplierKeyword, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter?.ReceiptCodeKeyword))
        {
            var receiptCodeKeyword = filter.ReceiptCodeKeyword.Trim();
            query = query.Where(r => r.ReceiptCode.Contains(receiptCodeKeyword, StringComparison.OrdinalIgnoreCase));
        }

        var result = query
            .OrderByDescending(r => r.CreatedAtUtc)
            .ThenByDescending(r => r.Id)
            .Select(ToReceiptDto)
            .ToList();

        return OperationResult<IReadOnlyList<StockReceiptDto>>.Ok(result);
    }

    public async Task<OperationResult<IReadOnlyList<LowStockAlertDto>>> GetLowStockBooksAsync(
        AuthSession? actor,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<IReadOnlyList<LowStockAlertDto>>.Fail(
                "Vui lòng đăng nhập để xem danh sách sách sắp hết hàng.");
        }

        var books = await _inventoryRepository
            .GetLowStockBooksAsync(includeInactive, cancellationToken)
            .ConfigureAwait(false);

        var alerts = BuildSortedLowStockAlerts(books);
        return OperationResult<IReadOnlyList<LowStockAlertDto>>.Ok(alerts);
    }

    internal static IReadOnlyList<LowStockAlertDto> BuildSortedLowStockAlerts(IEnumerable<Book> books)
    {
        return books
            .Where(b => b.StockQuantity <= b.LowStockThreshold)
            .OrderBy(b => b.StockQuantity)
            .ThenBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Id)
            .Select(b => new LowStockAlertDto(
                BookId: b.Id,
                Isbn: b.Isbn,
                Title: b.Title,
                CategoryName: b.Category?.Name ?? string.Empty,
                StockQuantity: b.StockQuantity,
                LowStockThreshold: b.LowStockThreshold,
                Deficit: Math.Max(0, b.LowStockThreshold - b.StockQuantity),
                IsActive: b.IsActive))
            .ToArray();
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;

    private static StockReceiptDto ToReceiptDto(StockReceipt receipt)
    {
        var items = receipt.Items
            .OrderBy(i => i.Id)
            .Select(i => new StockReceiptItemDto(
                BookId: i.BookId,
                Isbn: i.BookIsbnSnapshot,
                Title: i.BookTitleSnapshot,
                Quantity: i.Quantity,
                UnitCost: i.UnitCost,
                LineTotal: i.LineTotal))
            .ToList();

        return new StockReceiptDto(
            Id: receipt.Id,
            ReceiptCode: receipt.ReceiptCode,
            StaffId: receipt.StaffId,
            StaffName: receipt.Staff?.FullName ?? string.Empty,
            SupplierName: receipt.SupplierName,
            Notes: receipt.Notes,
            TotalCost: receipt.TotalCost,
            CreatedAtUtc: receipt.CreatedAtUtc,
            Items: items);
    }
}
