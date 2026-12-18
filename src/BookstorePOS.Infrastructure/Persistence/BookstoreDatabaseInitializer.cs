using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.Infrastructure.Persistence;

internal static class BookstoreDatabaseInitializer
{
    private const string DefaultAdminUsername = "admin";
    private const string DefaultAdminNormalizedUsername = "ADMIN";
    private const string DefaultAdminPassword = "Admin@123";
    private const string DefaultAdminFullName = "System Administrator";

    private static readonly string[] IdempotentSchemaStatements =
    [
        """
        CREATE TABLE IF NOT EXISTS "StaffAccounts" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_StaffAccounts" PRIMARY KEY AUTOINCREMENT,
            "Username" TEXT NOT NULL,
            "NormalizedUsername" TEXT NOT NULL,
            "PasswordHash" TEXT NOT NULL,
            "FullName" TEXT NOT NULL,
            "Role" INTEGER NOT NULL,
            "IsActive" INTEGER NOT NULL DEFAULT 1,
            "CreatedAtUtc" TEXT NOT NULL
        );
        """,
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_StaffAccounts_NormalizedUsername"
            ON "StaffAccounts" ("NormalizedUsername");
        """,
        """
        CREATE TABLE IF NOT EXISTS "Categories" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Categories" PRIMARY KEY AUTOINCREMENT,
            "Name" TEXT NOT NULL,
            "NormalizedName" TEXT NOT NULL,
            "Description" TEXT NULL,
            "IsActive" INTEGER NOT NULL DEFAULT 1,
            "CreatedAtUtc" TEXT NOT NULL
        );
        """,
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_Categories_NormalizedName"
            ON "Categories" ("NormalizedName");
        """,
        """
        CREATE TABLE IF NOT EXISTS "Books" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Books" PRIMARY KEY AUTOINCREMENT,
            "Isbn" TEXT NOT NULL,
            "NormalizedIsbn" TEXT NOT NULL,
            "Title" TEXT NOT NULL,
            "Author" TEXT NOT NULL,
            "Publisher" TEXT NULL,
            "CategoryId" INTEGER NOT NULL,
            "UnitPrice" TEXT NOT NULL,
            "StockQuantity" INTEGER NOT NULL,
            "LowStockThreshold" INTEGER NOT NULL DEFAULT 5,
            "IsActive" INTEGER NOT NULL DEFAULT 1,
            "CreatedAtUtc" TEXT NOT NULL,
            "UpdatedAtUtc" TEXT NOT NULL,
            CONSTRAINT "FK_Books_Categories_CategoryId"
                FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE RESTRICT
        );
        """,
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_Books_NormalizedIsbn"
            ON "Books" ("NormalizedIsbn");
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_Books_CategoryId"
            ON "Books" ("CategoryId");
        """
    ];

    public static async Task InitializeAsync(
        string connectionString,
        DbContextOptions<BookstoreDbContext> dbContextOptions,
        IPasswordHasher passwordHasher,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(dbContextOptions);
        ArgumentNullException.ThrowIfNull(passwordHasher);

        EnsureDatabaseDirectoryExists(connectionString);

        await using var context = new BookstoreDbContext(dbContextOptions);
        await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);

        // Ensure newly added tables/indexes exist even when opening a legacy FEAT-01 SQLite database
        // where EnsureCreatedAsync returns false because StaffAccounts already exists.
        foreach (var statement in IdempotentSchemaStatements)
        {
            await context.Database
                .ExecuteSqlRawAsync(statement, cancellationToken)
                .ConfigureAwait(false);
        }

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
                PasswordHash = passwordHasher.HashPassword(DefaultAdminPassword),
                FullName = DefaultAdminFullName,
                Role = UserRole.Admin,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };

            context.StaffAccounts.Add(defaultAdmin);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public static void EnsureDatabaseDirectoryExists(string connectionString)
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
