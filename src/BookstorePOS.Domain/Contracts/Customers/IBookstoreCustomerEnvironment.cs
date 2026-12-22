using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Contracts.Pos;

namespace BookstorePOS.Domain.Contracts.Customers;

public interface IBookstoreCustomerEnvironment : IAsyncDisposable
{
    IAuthService AuthService { get; }
    IStaffService StaffService { get; }
    ICategoryService CategoryService { get; }
    IBookService BookService { get; }
    IPosOrderService PosOrderService { get; }
    IInventoryService InventoryService { get; }
    ILowStockMonitor LowStockMonitor { get; }
    IAiAssistantService AiAssistantService { get; }
    ICustomerService CustomerService { get; }
    Task InitializeAsync(CancellationToken cancellationToken = default);
}
