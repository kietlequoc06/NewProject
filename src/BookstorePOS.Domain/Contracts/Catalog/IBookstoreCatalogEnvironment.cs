using BookstorePOS.Domain.Contracts.Auth;

namespace BookstorePOS.Domain.Contracts.Catalog;

public interface IBookstoreCatalogEnvironment : IAsyncDisposable
{
    IAuthService AuthService { get; }
    IStaffService StaffService { get; }
    ICategoryService CategoryService { get; }
    IBookService BookService { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
