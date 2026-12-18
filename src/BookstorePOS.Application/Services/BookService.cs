using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class BookService : IBookService
{
    private const int MinIsbnLength = 3;
    private const int MaxIsbnLength = 32;
    private const int MinTitleLength = 1;
    private const int MaxTitleLength = 200;
    private const int MinAuthorLength = 1;
    private const int MaxAuthorLength = 150;

    private readonly IBookRepository _bookRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly IAuthService _authService;

    public BookService(
        IBookRepository bookRepository,
        ICategoryRepository categoryRepository,
        IAuthService authService)
    {
        _bookRepository = bookRepository ?? throw new ArgumentNullException(nameof(bookRepository));
        _categoryRepository = categoryRepository ?? throw new ArgumentNullException(nameof(categoryRepository));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
    }

    public async Task<OperationResult<BookDto>> CreateBookAsync(
        AuthSession? actor,
        CreateBookRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<BookDto>.Fail("Chỉ quản trị viên (Admin) mới có quyền thêm sách mới.");
        }

        if (request is null)
        {
            return OperationResult<BookDto>.Fail("Thông tin tạo sách không hợp lệ.");
        }

        if (!TryValidateCommonBookFields(
                request.Isbn,
                request.Title,
                request.Author,
                request.UnitPrice,
                request.LowStockThreshold,
                out var trimmedIsbn,
                out var trimmedTitle,
                out var trimmedAuthor,
                out var validationError))
        {
            return OperationResult<BookDto>.Fail(validationError);
        }

        if (request.InitialStock < 0)
        {
            return OperationResult<BookDto>.Fail("Số lượng tồn kho ban đầu không được âm.");
        }

        if (request.CategoryId <= 0)
        {
            return OperationResult<BookDto>.Fail("Vui lòng chọn thể loại sách hợp lệ.");
        }

        var category = await _categoryRepository
            .FindByIdAsync(request.CategoryId, cancellationToken)
            .ConfigureAwait(false);

        if (category is null)
        {
            return OperationResult<BookDto>.Fail("Không tìm thấy thể loại đã chọn.");
        }

        if (!category.IsActive)
        {
            return OperationResult<BookDto>.Fail("Không thể thêm sách vào thể loại đã bị vô hiệu hóa.");
        }

        var normalizedIsbn = trimmedIsbn.ToUpperInvariant();
        var duplicateExists = await _bookRepository
            .ExistsByNormalizedIsbnAsync(normalizedIsbn, excludeId: null, cancellationToken)
            .ConfigureAwait(false);

        if (duplicateExists)
        {
            return OperationResult<BookDto>.Fail($"Mã ISBN '{trimmedIsbn}' đã tồn tại.");
        }

        var nowUtc = DateTime.UtcNow;
        var book = new Book
        {
            Isbn = trimmedIsbn,
            NormalizedIsbn = normalizedIsbn,
            Title = trimmedTitle,
            Author = trimmedAuthor,
            Publisher = NormalizeOptionalText(request.Publisher),
            CategoryId = category.Id,
            UnitPrice = request.UnitPrice,
            StockQuantity = request.InitialStock,
            LowStockThreshold = request.LowStockThreshold,
            IsActive = true,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        var saved = await _bookRepository
            .AddAsync(book, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult<BookDto>.Ok(ToDto(saved, category.Name));
    }

    public async Task<OperationResult<BookDto>> UpdateBookAsync(
        AuthSession? actor,
        UpdateBookRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<BookDto>.Fail("Chỉ quản trị viên (Admin) mới có quyền cập nhật thông tin sách.");
        }

        if (request is null || request.Id <= 0)
        {
            return OperationResult<BookDto>.Fail("Thông tin cập nhật sách không hợp lệ.");
        }

        if (!TryValidateCommonBookFields(
                request.Isbn,
                request.Title,
                request.Author,
                request.UnitPrice,
                request.LowStockThreshold,
                out var trimmedIsbn,
                out var trimmedTitle,
                out var trimmedAuthor,
                out var validationError))
        {
            return OperationResult<BookDto>.Fail(validationError);
        }

        var existing = await _bookRepository
            .FindByIdAsync(request.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return OperationResult<BookDto>.Fail("Không tìm thấy sách cần cập nhật.");
        }

        if (request.CategoryId <= 0)
        {
            return OperationResult<BookDto>.Fail("Vui lòng chọn thể loại sách hợp lệ.");
        }

        var category = await _categoryRepository
            .FindByIdAsync(request.CategoryId, cancellationToken)
            .ConfigureAwait(false);

        if (category is null)
        {
            return OperationResult<BookDto>.Fail("Không tìm thấy thể loại đã chọn.");
        }

        if (request.CategoryId != existing.CategoryId && !category.IsActive)
        {
            return OperationResult<BookDto>.Fail("Không thể chuyển sách sang thể loại đã bị vô hiệu hóa.");
        }

        var normalizedIsbn = trimmedIsbn.ToUpperInvariant();
        var duplicateExists = await _bookRepository
            .ExistsByNormalizedIsbnAsync(normalizedIsbn, excludeId: existing.Id, cancellationToken)
            .ConfigureAwait(false);

        if (duplicateExists)
        {
            return OperationResult<BookDto>.Fail($"Mã ISBN '{trimmedIsbn}' đã tồn tại ở sách khác.");
        }

        // StockQuantity is intentionally preserved during UpdateBookAsync (managed only via InitialStock / POS / Stock-in).
        existing.Isbn = trimmedIsbn;
        existing.NormalizedIsbn = normalizedIsbn;
        existing.Title = trimmedTitle;
        existing.Author = trimmedAuthor;
        existing.Publisher = NormalizeOptionalText(request.Publisher);
        existing.CategoryId = category.Id;
        existing.Category = null;
        existing.UnitPrice = request.UnitPrice;
        existing.LowStockThreshold = request.LowStockThreshold;
        existing.IsActive = request.IsActive;
        existing.UpdatedAtUtc = DateTime.UtcNow;

        await _bookRepository
            .UpdateAsync(existing, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult<BookDto>.Ok(ToDto(existing, category.Name));
    }

    public async Task<OperationResult<BookDto>> GetBookByIdAsync(
        AuthSession? actor,
        int bookId,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<BookDto>.Fail("Vui lòng đăng nhập để tra cứu thông tin sách.");
        }

        if (bookId <= 0)
        {
            return OperationResult<BookDto>.Fail("Không tìm thấy sách.");
        }

        var book = await _bookRepository
            .FindByIdAsync(bookId, cancellationToken)
            .ConfigureAwait(false);

        if (book is null)
        {
            return OperationResult<BookDto>.Fail("Không tìm thấy sách.");
        }

        return OperationResult<BookDto>.Ok(ToDto(book));
    }

    public async Task<OperationResult<BookDto>> GetBookByIsbnAsync(
        AuthSession? actor,
        string isbn,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<BookDto>.Fail("Vui lòng đăng nhập để tra cứu sách theo ISBN.");
        }

        if (string.IsNullOrWhiteSpace(isbn))
        {
            return OperationResult<BookDto>.Fail("Mã ISBN không được để trống.");
        }

        var normalizedIsbn = isbn.Trim().ToUpperInvariant();
        var book = await _bookRepository
            .FindByNormalizedIsbnAsync(normalizedIsbn, cancellationToken)
            .ConfigureAwait(false);

        if (book is null)
        {
            return OperationResult<BookDto>.Fail($"Không tìm thấy sách với mã ISBN '{isbn.Trim()}'.");
        }

        return OperationResult<BookDto>.Ok(ToDto(book));
    }

    public async Task<OperationResult<IReadOnlyList<BookDto>>> SearchBooksAsync(
        AuthSession? actor,
        BookSearchFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<IReadOnlyList<BookDto>>.Fail("Vui lòng đăng nhập để tìm kiếm sách.");
        }

        var effectiveFilter = filter ?? new BookSearchFilter();

        var books = await _bookRepository
            .SearchAsync(
                effectiveFilter.CategoryId,
                effectiveFilter.IncludeInactive,
                effectiveFilter.LowStockOnly,
                cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<Book> filtered = books;

        if (!string.IsNullOrWhiteSpace(effectiveFilter.Keyword))
        {
            var keyword = effectiveFilter.Keyword.Trim();
            filtered = filtered.Where(b =>
                b.Isbn.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                b.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                b.Author.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        var sortedDtos = filtered
            .OrderBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Id)
            .Select(b => ToDto(b))
            .ToList();

        return OperationResult<IReadOnlyList<BookDto>>.Ok(sortedDtos);
    }

    public async Task<OperationResult> SetBookActiveAsync(
        AuthSession? actor,
        int bookId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult.Fail("Chỉ quản trị viên (Admin) mới có quyền thay đổi trạng thái kinh doanh sách.");
        }

        if (bookId <= 0)
        {
            return OperationResult.Fail("Không tìm thấy sách.");
        }

        var existing = await _bookRepository
            .FindByIdAsync(bookId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return OperationResult.Fail("Không tìm thấy sách.");
        }

        existing.IsActive = isActive;
        existing.UpdatedAtUtc = DateTime.UtcNow;
        existing.Category = null;

        await _bookRepository
            .UpdateAsync(existing, cancellationToken)
            .ConfigureAwait(false);

        return OperationResult.Ok();
    }

    private static bool TryValidateCommonBookFields(
        string? rawIsbn,
        string? rawTitle,
        string? rawAuthor,
        decimal unitPrice,
        int lowStockThreshold,
        out string trimmedIsbn,
        out string trimmedTitle,
        out string trimmedAuthor,
        out string errorMessage)
    {
        trimmedIsbn = string.Empty;
        trimmedTitle = string.Empty;
        trimmedAuthor = string.Empty;

        if (string.IsNullOrWhiteSpace(rawIsbn))
        {
            errorMessage = "Mã ISBN không được để trống.";
            return false;
        }

        trimmedIsbn = rawIsbn.Trim();
        if (trimmedIsbn.Length < MinIsbnLength || trimmedIsbn.Length > MaxIsbnLength)
        {
            errorMessage = $"Mã ISBN phải có độ dài từ {MinIsbnLength} đến {MaxIsbnLength} ký tự.";
            return false;
        }

        if (trimmedIsbn.Any(char.IsWhiteSpace))
        {
            errorMessage = "Mã ISBN không được chứa khoảng trắng ở giữa.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            errorMessage = "Tên sách không được để trống.";
            return false;
        }

        trimmedTitle = rawTitle.Trim();
        if (trimmedTitle.Length < MinTitleLength || trimmedTitle.Length > MaxTitleLength)
        {
            errorMessage = $"Tên sách phải có độ dài từ {MinTitleLength} đến {MaxTitleLength} ký tự.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(rawAuthor))
        {
            errorMessage = "Tên tác giả không được để trống.";
            return false;
        }

        trimmedAuthor = rawAuthor.Trim();
        if (trimmedAuthor.Length < MinAuthorLength || trimmedAuthor.Length > MaxAuthorLength)
        {
            errorMessage = $"Tên tác giả phải có độ dài từ {MinAuthorLength} đến {MaxAuthorLength} ký tự.";
            return false;
        }

        if (unitPrice <= 0m)
        {
            errorMessage = "Đơn giá sách phải lớn hơn 0.";
            return false;
        }

        if (lowStockThreshold < 0)
        {
            errorMessage = "Ngưỡng cảnh báo sắp hết hàng không được âm.";
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    private static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static BookDto ToDto(Book book, string? categoryNameOverride = null) =>
        new(
            book.Id,
            book.Isbn,
            book.Title,
            book.Author,
            book.Publisher,
            book.CategoryId,
            categoryNameOverride ?? book.Category?.Name ?? string.Empty,
            book.UnitPrice,
            book.StockQuantity,
            book.LowStockThreshold,
            book.StockQuantity <= book.LowStockThreshold,
            book.IsActive);
}
