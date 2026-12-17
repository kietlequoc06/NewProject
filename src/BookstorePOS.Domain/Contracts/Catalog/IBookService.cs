using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;

namespace BookstorePOS.Domain.Contracts.Catalog;

public interface IBookService
{
    Task<OperationResult<BookDto>> CreateBookAsync(
        AuthSession? actor,
        CreateBookRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<BookDto>> UpdateBookAsync(
        AuthSession? actor,
        UpdateBookRequest request,
        CancellationToken cancellationToken = default);

    Task<OperationResult<BookDto>> GetBookByIdAsync(
        AuthSession? actor,
        int bookId,
        CancellationToken cancellationToken = default);

    Task<OperationResult<BookDto>> GetBookByIsbnAsync(
        AuthSession? actor,
        string isbn,
        CancellationToken cancellationToken = default);

    Task<OperationResult<IReadOnlyList<BookDto>>> SearchBooksAsync(
        AuthSession? actor,
        BookSearchFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SetBookActiveAsync(
        AuthSession? actor,
        int bookId,
        bool isActive,
        CancellationToken cancellationToken = default);
}
