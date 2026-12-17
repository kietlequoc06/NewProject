using BookstorePOS.Application.Abstractions;
using BookstorePOS.Application.Security;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Auth;

internal sealed class BookstoreAuthEnvironment : IBookstoreAuthEnvironment
{
    private const string DefaultAdminUsername = "admin";
    private const string DefaultAdminNormalizedUsername = "ADMIN";
    private const string DefaultAdminPassword = "Admin@123";
    private const string DefaultAdminFullName = "System Administrator";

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

        EnsureDatabaseDirectoryExists(_connectionString);

        await _initLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var context = new BookstoreDbContext(_dbContextOptions);
            await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

            var adminExists = await context.StaffAccounts
                .AsNoTracking()
                .AnyAsync(s => s.NormalizedUsername == DefaultAdminNormalizedUsername, cancellationToken)
                .ConfigureAwait(false);

            if (!adminExists)
            {
                var defaultAdmin = new StaffAccount
                {
                    Username = DefaultAdminUsername,
                    NormalizedUsername = DefaultAdminNormalizedUsername,
                    PasswordHash = _passwordHasher.HashPassword(DefaultAdminPassword),
                    FullName = DefaultAdminFullName,
                    Role = UserRole.Admin,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                };

                context.StaffAccounts.Add(defaultAdmin);
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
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

    private static void EnsureDatabaseDirectoryExists(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource;

        if (string.IsNullOrWhiteSpace(dataSource) ||
            string.Equals(dataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
