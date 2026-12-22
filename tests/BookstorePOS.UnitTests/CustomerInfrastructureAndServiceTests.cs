using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Customers;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.UnitTests;

public sealed class CustomerInfrastructureAndServiceTests
{
    private sealed class TempDbScope : IDisposable
    {
        public string DbPath { get; } = Path.Combine(
            Path.GetTempPath(),
            $"bookstorepos-unit-feat06-{Guid.NewGuid():N}.db");

        public string ConnectionString => $"Data Source={DbPath}";

        public void Dispose()
        {
            using (var conn = new SqliteConnection(ConnectionString))
            {
                SqliteConnection.ClearPool(conn);
            }

            TryDelete(DbPath);
            TryDelete(DbPath + "-wal");
            TryDelete(DbPath + "-shm");
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    [Fact]
    public async Task InitializeAsync_UpgradesLegacyFeat05Database_PreservingDataAndEnablingCustomersAndLoyalty()
    {
        using var db = new TempDbScope();

        // Simulate a legacy FEAT-05 database containing only the 7 earlier tables (no Customers / CustomerOrderRecords).
        await using (var conn = new SqliteConnection(db.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE "StaffAccounts" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_StaffAccounts" PRIMARY KEY AUTOINCREMENT,
                    "Username" TEXT NOT NULL,
                    "NormalizedUsername" TEXT NOT NULL,
                    "PasswordHash" TEXT NOT NULL,
                    "FullName" TEXT NOT NULL,
                    "Role" INTEGER NOT NULL,
                    "IsActive" INTEGER NOT NULL DEFAULT 1,
                    "CreatedAtUtc" TEXT NOT NULL
                );
                CREATE UNIQUE INDEX "IX_StaffAccounts_NormalizedUsername" ON "StaffAccounts" ("NormalizedUsername");

                CREATE TABLE "Categories" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Categories" PRIMARY KEY AUTOINCREMENT,
                    "Name" TEXT NOT NULL,
                    "NormalizedName" TEXT NOT NULL,
                    "Description" TEXT NULL,
                    "IsActive" INTEGER NOT NULL DEFAULT 1,
                    "CreatedAtUtc" TEXT NOT NULL
                );
                CREATE UNIQUE INDEX "IX_Categories_NormalizedName" ON "Categories" ("NormalizedName");

                CREATE TABLE "Books" (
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
                CREATE UNIQUE INDEX "IX_Books_NormalizedIsbn" ON "Books" ("NormalizedIsbn");
                CREATE INDEX "IX_Books_CategoryId" ON "Books" ("CategoryId");

                CREATE TABLE "SaleOrders" (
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
                CREATE UNIQUE INDEX "IX_SaleOrders_OrderCode" ON "SaleOrders" ("OrderCode");

                CREATE TABLE "SaleOrderItems" (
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

                CREATE TABLE "StockReceipts" (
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
                CREATE UNIQUE INDEX "IX_StockReceipts_ReceiptCode" ON "StockReceipts" ("ReceiptCode");

                CREATE TABLE "StockReceiptItems" (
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

                INSERT INTO "Categories" ("Name", "NormalizedName", "Description", "IsActive", "CreatedAtUtc")
                VALUES ('Lập trình', 'LẬP TRÌNH', 'Legacy FEAT-05 category', 1, '2026-12-01T00:00:00Z');
                INSERT INTO "Books" ("Isbn", "NormalizedIsbn", "Title", "Author", "Publisher", "CategoryId", "UnitPrice", "StockQuantity", "LowStockThreshold", "IsActive", "CreatedAtUtc", "UpdatedAtUtc")
                VALUES ('978-LEGACY-F06-01', '978-LEGACY-F06-01', 'CLR via C#', 'Jeffrey Richter', 'Microsoft Press', 1, '180000', 8, 2, 1, '2026-12-01T00:00:00Z', '2026-12-01T00:00:00Z');
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        await using var env = CustomerModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
        Assert.True(login.Succeeded, login.ErrorMessage);
        var admin = login.Session!;

        var existingBook = await env.BookService.GetBookByIsbnAsync(admin, "978-LEGACY-F06-01");
        Assert.True(existingBook.Succeeded, existingBook.ErrorMessage);
        Assert.Equal("CLR via C#", existingBook.Data!.Title);

        var customer = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Nguyễn Minh Khôi", "0901 888 999", "khoi@example.com"));
        Assert.True(customer.Succeeded, customer.ErrorMessage);

        var order = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Data!.Id,
                [new SaleOrderItemRequest(existingBook.Data.Id, 1)],
                PaymentMethod.Cash,
                200_000m));

        Assert.True(order.Succeeded, order.ErrorMessage);
        Assert.Equal(18, order.Data!.PointsEarned);
        Assert.Equal(18, order.Data.RemainingLoyaltyPoints);
        Assert.Equal(20_000m, order.Data.Order.ChangeAmount);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, existingBook.Data.Id);
        Assert.Equal(7, bookAfter.Data!.StockQuantity);
    }

    [Fact]
    public async Task DbContext_EnforcesCustomerUniquePhone_UniqueSaleOrderLink_AndRestrictForeignKeys()
    {
        using var db = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var admin = (await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var category = (await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("Schema F06"))).Data!;
        var book = (await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-CUST-FK-01", "FK Customer Book", "Author", category.Id, 100_000m, 10))).Data!;

        var c1 = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khách FK 1", "0901 234 567"))).Data!;
        var c2 = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khách FK 2", "0902 345 678"))).Data!;

        var memberOrder = (await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                c1.Id,
                [new SaleOrderItemRequest(book.Id, 1)],
                PaymentMethod.Cash,
                100_000m))).Data!;

        var options = new DbContextOptionsBuilder<BookstoreDbContext>()
            .UseSqlite(db.ConnectionString)
            .Options;

        // Unique index on NormalizedPhoneNumber must reject duplicates at DB level.
        await using (var dupPhoneCtx = new BookstoreDbContext(options))
        {
            dupPhoneCtx.Customers.Add(new Customer
            {
                FullName = "Duplicate Phone",
                PhoneNumber = "0901-234-567",
                NormalizedPhoneNumber = "0901234567",
                LoyaltyPoints = 0,
                TotalSpent = 0m,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                UpdatedAtUtc = DateTime.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => dupPhoneCtx.SaveChangesAsync());
        }

        // Unique index on CustomerOrderRecords.SaleOrderId must reject attaching a second customer to the same order.
        await using (var dupOrderLinkCtx = new BookstoreDbContext(options))
        {
            dupOrderLinkCtx.CustomerOrderRecords.Add(new CustomerOrderRecord
            {
                CustomerId = c2.Id,
                SaleOrderId = memberOrder.Order.Id,
                PointsRedeemed = 0,
                LoyaltyDiscountAmount = 0m,
                PointsEarned = 10,
                CreatedAtUtc = DateTime.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => dupOrderLinkCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Restrict must prevent deleting a Customer referenced by CustomerOrderRecords.
        await using (var delCustCtx = new BookstoreDbContext(options))
        {
            var tracked = await delCustCtx.Customers.FirstAsync(c => c.Id == c1.Id);
            delCustCtx.Customers.Remove(tracked);
            await Assert.ThrowsAsync<DbUpdateException>(() => delCustCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Restrict must prevent deleting a SaleOrder referenced by CustomerOrderRecords.
        await using (var delOrderCtx = new BookstoreDbContext(options))
        {
            var tracked = await delOrderCtx.SaleOrders.FirstAsync(o => o.Id == memberOrder.Order.Id);
            delOrderCtx.SaleOrders.Remove(tracked);
            await Assert.ThrowsAsync<DbUpdateException>(() => delOrderCtx.SaveChangesAsync());
        }
    }

    [Theory]
    [InlineData("0901 234 567", "0901 234 567", "0901234567")]
    [InlineData("  0901-234.567  ", "0901-234.567", "0901234567")]
    [InlineData("+84 912-345.678", "+84 912-345.678", "+84912345678")]
    [InlineData("012345678", "012345678", "012345678")]
    [InlineData("+123 456-789.012 345", "+123 456-789.012 345", "+123456789012345")]
    public void TryNormalizePhoneNumber_AcceptsValidFormatsAndNormalizes(
        string input,
        string expectedDisplay,
        string expectedNormalized)
    {
        var ok = CustomerService.TryNormalizePhoneNumber(input, out var display, out var normalized, out var error);

        Assert.True(ok, error);
        Assert.Equal(expectedDisplay, display);
        Assert.Equal(expectedNormalized, normalized);
        Assert.Equal(string.Empty, error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("01234567")]
    [InlineData("+12345678")]
    [InlineData("1234567890123456")]
    [InlineData("090+1234567")]
    [InlineData("++84901234567")]
    [InlineData("090abc1234")]
    [InlineData("0901_234_567")]
    public void TryNormalizePhoneNumber_RejectsInvalidFormats(string? input)
    {
        var ok = CustomerService.TryNormalizePhoneNumber(input, out _, out _, out var error);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData(255000, 0, 0, 300000, 0, 0, 255000, 45000, 25)]
    [InlineData(120000, 0, 20, 100000, 0, 20000, 100000, 0, 10)]
    [InlineData(200000, 10, 15, 170000, 20000, 15000, 165000, 5000, 16)]
    [InlineData(20000, 0, 20, 0, 0, 20000, 0, 0, 0)]
    public void PosPricingCalculator_CalculateMemberTotals_MatchesLoyaltyFormula(
        double subtotal,
        double discountPercent,
        int pointsToRedeem,
        double amountPaid,
        double expectedPercentDiscount,
        double expectedLoyaltyDiscount,
        double expectedTotal,
        double expectedChange,
        int expectedEarnedPoints)
    {
        var result = PosPricingCalculator.CalculateMemberTotals(
            (decimal)subtotal,
            (decimal)discountPercent,
            pointsToRedeem,
            (decimal)amountPaid);

        Assert.Equal((decimal)expectedPercentDiscount, result.PercentDiscountAmount);
        Assert.Equal((decimal)expectedLoyaltyDiscount, result.LoyaltyDiscountAmount);
        Assert.Equal((decimal)expectedPercentDiscount + (decimal)expectedLoyaltyDiscount, result.TotalDiscountAmount);
        Assert.Equal((decimal)expectedTotal, result.TotalAmount);
        Assert.Equal((decimal)expectedChange, result.ChangeAmount);
        Assert.Equal(expectedEarnedPoints, result.PointsEarned);
    }

    [Fact]
    public async Task CreateMemberOrderAsync_ConcurrentAcrossDistinctEnvironmentsOnSameDb_PreventsNegativePointsAndOversell()
    {
        using var db = new TempDbScope();
        await using var env1 = CustomerModuleFactory.CreateForSqlite(db.ConnectionString);
        await using var env2 = CustomerModuleFactory.CreateForSqlite(db.ConnectionString);

        await env1.InitializeAsync();
        await env2.InitializeAsync();

        var admin = (await env1.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var category = (await env1.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("CrossEnv F06"))).Data!;
        var seedBook = (await env1.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-F06-CROSS-01", "Seed 200k", "Author", category.Id, 200_000m, 10))).Data!;
        var targetBook = (await env1.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-F06-CROSS-02", "Target 20k", "Author", category.Id, 20_000m, 10))).Data!;

        var customer = (await env1.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khách Cross Env", "0908 777 666"))).Data!;

        var seedOrder = await env1.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(seedBook.Id, 1)],
                PaymentMethod.Cash,
                200_000m));
        Assert.True(seedOrder.Succeeded, seedOrder.ErrorMessage);
        Assert.Equal(20, seedOrder.Data!.RemainingLoyaltyPoints);

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var req = new CreateMemberSaleOrderRequest(
            customer.Id,
            [new SaleOrderItemRequest(targetBook.Id, 1)],
            PaymentMethod.Cash,
            AmountPaid: 0m,
            DiscountPercent: 0m,
            PointsToRedeem: 20);

        var t1 = Task.Run(async () =>
        {
            await gate.Task;
            return await env1.CustomerService.CreateMemberOrderAsync(admin, req);
        });
        var t2 = Task.Run(async () =>
        {
            await gate.Task;
            return await env2.CustomerService.CreateMemberOrderAsync(admin, req);
        });

        gate.SetResult();
        var results = await Task.WhenAll(t1, t2);

        Assert.Equal(1, results.Count(r => r.Succeeded));
        Assert.Equal(1, results.Count(r => !r.Succeeded));

        var customerAfter = (await env1.CustomerService.GetCustomerByIdAsync(admin, customer.Id)).Data!;
        Assert.Equal(0, customerAfter.LoyaltyPoints);

        var bookAfter = (await env1.BookService.GetBookByIdAsync(admin, targetBook.Id)).Data!;
        Assert.Equal(9, bookAfter.StockQuantity);
    }

    [Fact]
    public async Task CustomerEnvironment_InitializeAfterDispose_ThrowsObjectDisposedException()
    {
        using var db = new TempDbScope();
        var env = CustomerModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();
        await env.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => env.InitializeAsync());
    }
}
