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
        """,
        """
        CREATE TABLE IF NOT EXISTS "SaleOrders" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_SaleOrders" PRIMARY KEY AUTOINCREMENT,
            "OrderCode" TEXT NOT NULL,
            "StaffId" INTEGER NOT NULL,
            "CustomerName" TEXT NULL,
            "Subtotal" TEXT NOT NULL,
            "DiscountPercent" TEXT NOT NULL,
            "DiscountAmount" TEXT NOT NULL,
            "TotalAmount" TEXT NOT NULL,
            "PaymentMethod" INTEGER NOT NULL,
            "AmountPaid" TEXT NOT NULL,
            "ChangeAmount" TEXT NOT NULL,
            "CreatedAtUtc" TEXT NOT NULL,
            CONSTRAINT "FK_SaleOrders_StaffAccounts_StaffId"
                FOREIGN KEY ("StaffId") REFERENCES "StaffAccounts" ("Id") ON DELETE RESTRICT
        );
        """,
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_SaleOrders_OrderCode"
            ON "SaleOrders" ("OrderCode");
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_SaleOrders_StaffId"
            ON "SaleOrders" ("StaffId");
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_SaleOrders_CreatedAtUtc"
            ON "SaleOrders" ("CreatedAtUtc");
        """,
        """
        CREATE TABLE IF NOT EXISTS "SaleOrderItems" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_SaleOrderItems" PRIMARY KEY AUTOINCREMENT,
            "SaleOrderId" INTEGER NOT NULL,
            "BookId" INTEGER NOT NULL,
            "BookIsbnSnapshot" TEXT NOT NULL,
            "BookTitleSnapshot" TEXT NOT NULL,
            "UnitPriceSnapshot" TEXT NOT NULL,
            "Quantity" INTEGER NOT NULL,
            "LineTotal" TEXT NOT NULL,
            CONSTRAINT "FK_SaleOrderItems_SaleOrders_SaleOrderId"
                FOREIGN KEY ("SaleOrderId") REFERENCES "SaleOrders" ("Id") ON DELETE CASCADE,
            CONSTRAINT "FK_SaleOrderItems_Books_BookId"
                FOREIGN KEY ("BookId") REFERENCES "Books" ("Id") ON DELETE RESTRICT
        );
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_SaleOrderItems_SaleOrderId"
            ON "SaleOrderItems" ("SaleOrderId");
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_SaleOrderItems_BookId"
            ON "SaleOrderItems" ("BookId");
        """,
        """
        CREATE TABLE IF NOT EXISTS "StockReceipts" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_StockReceipts" PRIMARY KEY AUTOINCREMENT,
            "ReceiptCode" TEXT NOT NULL,
            "StaffId" INTEGER NOT NULL,
            "SupplierName" TEXT NOT NULL,
            "Notes" TEXT NULL,
            "TotalCost" TEXT NOT NULL,
            "CreatedAtUtc" TEXT NOT NULL,
            CONSTRAINT "FK_StockReceipts_StaffAccounts_StaffId"
                FOREIGN KEY ("StaffId") REFERENCES "StaffAccounts" ("Id") ON DELETE RESTRICT
        );
        """,
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_StockReceipts_ReceiptCode"
            ON "StockReceipts" ("ReceiptCode");
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_StockReceipts_StaffId"
            ON "StockReceipts" ("StaffId");
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_StockReceipts_CreatedAtUtc"
            ON "StockReceipts" ("CreatedAtUtc");
        """,
        """
        CREATE TABLE IF NOT EXISTS "StockReceiptItems" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_StockReceiptItems" PRIMARY KEY AUTOINCREMENT,
            "StockReceiptId" INTEGER NOT NULL,
            "BookId" INTEGER NOT NULL,
            "BookIsbnSnapshot" TEXT NOT NULL,
            "BookTitleSnapshot" TEXT NOT NULL,
            "Quantity" INTEGER NOT NULL,
            "UnitCost" TEXT NOT NULL,
            "LineTotal" TEXT NOT NULL,
            CONSTRAINT "FK_StockReceiptItems_StockReceipts_StockReceiptId"
                FOREIGN KEY ("StockReceiptId") REFERENCES "StockReceipts" ("Id") ON DELETE CASCADE,
            CONSTRAINT "FK_StockReceiptItems_Books_BookId"
                FOREIGN KEY ("BookId") REFERENCES "Books" ("Id") ON DELETE RESTRICT
        );
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_StockReceiptItems_StockReceiptId"
            ON "StockReceiptItems" ("StockReceiptId");
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_StockReceiptItems_BookId"
            ON "StockReceiptItems" ("BookId");
        """,
        """
        CREATE TABLE IF NOT EXISTS "Customers" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Customers" PRIMARY KEY AUTOINCREMENT,
            "FullName" TEXT NOT NULL,
            "PhoneNumber" TEXT NOT NULL,
            "NormalizedPhoneNumber" TEXT NOT NULL,
            "Email" TEXT NULL,
            "LoyaltyPoints" INTEGER NOT NULL DEFAULT 0,
            "TotalSpent" TEXT NOT NULL,
            "IsActive" INTEGER NOT NULL DEFAULT 1,
            "CreatedAtUtc" TEXT NOT NULL,
            "UpdatedAtUtc" TEXT NOT NULL
        );
        """,
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_Customers_NormalizedPhoneNumber"
            ON "Customers" ("NormalizedPhoneNumber");
        """,
        """
        CREATE TABLE IF NOT EXISTS "CustomerOrderRecords" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_CustomerOrderRecords" PRIMARY KEY AUTOINCREMENT,
            "CustomerId" INTEGER NOT NULL,
            "SaleOrderId" INTEGER NOT NULL,
            "PointsRedeemed" INTEGER NOT NULL,
            "LoyaltyDiscountAmount" TEXT NOT NULL,
            "PointsEarned" INTEGER NOT NULL,
            "CreatedAtUtc" TEXT NOT NULL,
            CONSTRAINT "FK_CustomerOrderRecords_Customers_CustomerId"
                FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE RESTRICT,
            CONSTRAINT "FK_CustomerOrderRecords_SaleOrders_SaleOrderId"
                FOREIGN KEY ("SaleOrderId") REFERENCES "SaleOrders" ("Id") ON DELETE RESTRICT
        );
        """,
        """
        CREATE INDEX IF NOT EXISTS "IX_CustomerOrderRecords_CustomerId"
            ON "CustomerOrderRecords" ("CustomerId");
        """,
        """
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_CustomerOrderRecords_SaleOrderId"
            ON "CustomerOrderRecords" ("SaleOrderId");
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

        // Ensure newly added tables/indexes exist even when opening a legacy FEAT-01..05 SQLite database
        // where EnsureCreatedAsync returns false because earlier tables already exist.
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
