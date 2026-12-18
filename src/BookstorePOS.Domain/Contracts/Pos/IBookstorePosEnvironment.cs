using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;

namespace BookstorePOS.Domain.Contracts.Pos;

public interface IBookstorePosEnvironment : IAsyncDisposable
{
    IAuthService AuthService { get; }
    IStaffService StaffService { get; }
    ICategoryService CategoryService { get; }
    IBookService BookService { get; }
    IPosOrderService PosOrderService { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
