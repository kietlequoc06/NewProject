using BookstorePOS.Application.Abstractions;
using BookstorePOS.Application.Security;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Customers;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Customers;

internal sealed class BookstoreCustomerEnvironment : IBookstoreCustomerEnvironment
{
    private readonly string _connectionString;
    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IDisposable? _ownedAiClient;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private int _disposed;

    public BookstoreCustomerEnvironment(
        string connectionString,
        IAiTextGenerationClient? aiClient,
        TimeSpan aiTimeout,
        bool ownsAiClient)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Chuỗi kết nối cơ sở dữ liệu không được để trống.", nameof(connectionString));
        }

        if (aiTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(aiTimeout),
                "Thời gian chờ AI (aiTimeout) phải lớn hơn 0.");
        }

        _connectionString = connectionString;
        _ownedAiClient = ownsAiClient ? aiClient as IDisposable : null;
        _dbContextOptions = new DbContextOptionsBuilder<BookstoreDbContext>()
            .UseSqlite(connectionString)
            .Options;

        var staffRepository = new EfStaffRepository(_dbContextOptions);
        var categoryRepository = new EfCategoryRepository(_dbContextOptions);
        var bookRepository = new EfBookRepository(_dbContextOptions);
        var posOrderRepository = new EfPosOrderRepository(_dbContextOptions, connectionString);
        var inventoryRepository = new EfInventoryRepository(_dbContextOptions, connectionString);
        var aiDataRepository = new EfAiDataRepository(_dbContextOptions);
        var customerRepository = new EfCustomerRepository(_dbContextOptions, connectionString);
        _passwordHasher = new Pbkdf2PasswordHasher();

        AuthService = new AuthService(staffRepository, _passwordHasher);
        StaffService = new StaffService(staffRepository, _passwordHasher, AuthService);
        CategoryService = new CategoryService(categoryRepository, AuthService);
        BookService = new BookService(bookRepository, categoryRepository, AuthService);
        PosOrderService = new PosOrderService(posOrderRepository, AuthService);
        InventoryService = new InventoryService(inventoryRepository, AuthService);
        LowStockMonitor = new LowStockMonitor(inventoryRepository);
        AiAssistantService = new AiAssistantService(aiDataRepository, AuthService, aiClient, aiTimeout);
        CustomerService = new CustomerService(customerRepository, AuthService);
    }

    public IAuthService AuthService { get; }
    public IStaffService StaffService { get; }
    public ICategoryService CategoryService { get; }
    public IBookService BookService { get; }
    public IPosOrderService PosOrderService { get; }
    public IInventoryService InventoryService { get; }
    public ILowStockMonitor LowStockMonitor { get; }
    public IAiAssistantService AiAssistantService { get; }
    public ICustomerService CustomerService { get; }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        await _initLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await BookstoreDatabaseInitializer
                .InitializeAsync(_connectionString, _dbContextOptions, _passwordHasher, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await LowStockMonitor.DisposeAsync().ConfigureAwait(false);
        _ownedAiClient?.Dispose();

        using (var connection = new SqliteConnection(_connectionString))
        {
            SqliteConnection.ClearPool(connection);
        }

        _initLock.Dispose();
    }
}
