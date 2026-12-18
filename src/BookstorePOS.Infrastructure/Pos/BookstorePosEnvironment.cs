using BookstorePOS.Application.Abstractions;
using BookstorePOS.Application.Security;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Pos;

internal sealed class BookstorePosEnvironment : IBookstorePosEnvironment
{
    private readonly string _connectionString;
    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private int _disposed;

    public BookstorePosEnvironment(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        _connectionString = connectionString;
        _dbContextOptions = new DbContextOptionsBuilder<BookstoreDbContext>()
            .UseSqlite(connectionString)
            .Options;

        var staffRepository = new EfStaffRepository(_dbContextOptions);
        var categoryRepository = new EfCategoryRepository(_dbContextOptions);
        var bookRepository = new EfBookRepository(_dbContextOptions);
        var posOrderRepository = new EfPosOrderRepository(_dbContextOptions, connectionString);
        _passwordHasher = new Pbkdf2PasswordHasher();

        AuthService = new AuthService(staffRepository, _passwordHasher);
        StaffService = new StaffService(staffRepository, _passwordHasher, AuthService);
        CategoryService = new CategoryService(categoryRepository, AuthService);
        BookService = new BookService(bookRepository, categoryRepository, AuthService);
        PosOrderService = new PosOrderService(posOrderRepository, AuthService);
    }

    public IAuthService AuthService { get; }
    public IStaffService StaffService { get; }
    public ICategoryService CategoryService { get; }
    public IBookService BookService { get; }
    public IPosOrderService PosOrderService { get; }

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

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return ValueTask.CompletedTask;
        }

        using (var connection = new SqliteConnection(_connectionString))
        {
            SqliteConnection.ClearPool(connection);
        }

        _initLock.Dispose();
        return ValueTask.CompletedTask;
    }
}
