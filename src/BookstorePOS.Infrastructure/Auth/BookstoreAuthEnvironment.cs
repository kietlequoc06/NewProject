using BookstorePOS.Application.Abstractions;
using BookstorePOS.Application.Security;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Auth;

internal sealed class BookstoreAuthEnvironment : IBookstoreAuthEnvironment
{
    private readonly string _connectionString;
    private readonly DbContextOptions<BookstoreDbContext> _dbContextOptions;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private int _disposed;

    public BookstoreAuthEnvironment(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        _connectionString = connectionString;
        _dbContextOptions = new DbContextOptionsBuilder<BookstoreDbContext>()
            .UseSqlite(connectionString)
            .Options;

        var repository = new EfStaffRepository(_dbContextOptions);
        _passwordHasher = new Pbkdf2PasswordHasher();

        AuthService = new AuthService(repository, _passwordHasher);
        StaffService = new StaffService(repository, _passwordHasher, AuthService);
    }

    public IAuthService AuthService { get; }
    public IStaffService StaffService { get; }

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
