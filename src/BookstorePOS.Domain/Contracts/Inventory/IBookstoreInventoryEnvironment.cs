using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Pos;

namespace BookstorePOS.Domain.Contracts.Inventory;

public interface IBookstoreInventoryEnvironment : IAsyncDisposable
{
    IAuthService AuthService { get; }
    IStaffService StaffService { get; }
    ICategoryService CategoryService { get; }
    IBookService BookService { get; }
    IPosOrderService PosOrderService { get; }
    IInventoryService InventoryService { get; }
    ILowStockMonitor LowStockMonitor { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
