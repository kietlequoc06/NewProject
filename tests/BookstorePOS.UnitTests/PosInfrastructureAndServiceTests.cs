using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.UnitTests;

public sealed class PosInfrastructureAndServiceTests
{
    private sealed class TempDbScope : IDisposable
    {
        public string DbPath { get; } = Path.Combine(
            Path.GetTempPath(),
            $"bookstorepos-unit-feat03-{Guid.NewGuid():N}.db");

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
    public async Task InitializeAsync_UpgradesLegacyFeat02Database_PreservingCatalogAndEnablingPosOrders()
    {
        using var db = new TempDbScope();

        // Simulate a legacy FEAT-02 database containing StaffAccounts, Categories, and Books (no SaleOrders/SaleOrderItems).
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
                CREATE UNIQUE INDEX "IX_StaffAccounts_NormalizedUsername"
                    ON "StaffAccounts" ("NormalizedUsername");
                CREATE TABLE "Categories" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Categories" PRIMARY KEY AUTOINCREMENT,
                    "Name" TEXT NOT NULL,
                    "NormalizedName" TEXT NOT NULL,
                    "Description" TEXT NULL,
                    "IsActive" INTEGER NOT NULL DEFAULT 1,
                    "CreatedAtUtc" TEXT NOT NULL
                );
                CREATE UNIQUE INDEX "IX_Categories_NormalizedName"
                    ON "Categories" ("NormalizedName");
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
                CREATE UNIQUE INDEX "IX_Books_NormalizedIsbn"
                    ON "Books" ("NormalizedIsbn");
                CREATE INDEX "IX_Books_CategoryId"
                    ON "Books" ("CategoryId");

                INSERT INTO "Categories" ("Name", "NormalizedName", "Description", "IsActive", "CreatedAtUtc")
                VALUES ('Kỹ năng', 'KỸ NĂNG', 'Legacy category', 1, '2026-12-01T00:00:00Z');
                INSERT INTO "Books" ("Isbn", "NormalizedIsbn", "Title", "Author", "Publisher", "CategoryId", "UnitPrice", "StockQuantity", "LowStockThreshold", "IsActive", "CreatedAtUtc", "UpdatedAtUtc")
                VALUES ('978-LEGACY-POS-01', '978-LEGACY-POS-01', 'Đắc Nhân Tâm', 'Dale Carnegie', NULL, 1, '85000', 6, 3, 1, '2026-12-01T00:00:00Z', '2026-12-01T00:00:00Z');
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        await using var env = PosModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
        Assert.True(login.Succeeded, login.ErrorMessage);
        var admin = login.Session!;

        var existingBook = await env.BookService.GetBookByIsbnAsync(admin, "978-LEGACY-POS-01");
        Assert.True(existingBook.Succeeded, existingBook.ErrorMessage);
        Assert.Equal("Đắc Nhân Tâm", existingBook.Data!.Title);
        Assert.Equal(6, existingBook.Data.StockQuantity);

        var orderResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(existingBook.Data.Id, 2) },
                PaymentMethod.Cash,
                200_000m,
                CustomerName: "Khách cũ nâng cấp"));

        Assert.True(orderResult.Succeeded, orderResult.ErrorMessage);
        Assert.Equal(170_000m, orderResult.Data!.TotalAmount);
        Assert.Equal(30_000m, orderResult.Data.ChangeAmount);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, existingBook.Data.Id);
        Assert.Equal(4, bookAfter.Data!.StockQuantity);
    }

    [Fact]
    public async Task DbContext_EnforcesOrderCodeUniqueness_RestrictForeignKeys_AndCascadeItems()
    {
        using var db = new TempDbScope();
        await using var env = PosModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var admin = (await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var category = (await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("Schema"))).Data!;
        var book = (await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-POS-FK-01", "FK Book", "Author", category.Id, 50_000m, 10))).Data!;

        var created = (await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 50_000m))).Data!;

        var options = new DbContextOptionsBuilder<BookstoreDbContext>()
            .UseSqlite(db.ConnectionString)
            .Options;

        // Unique index on OrderCode must reject duplicates at DB level.
        await using (var dupCtx = new BookstoreDbContext(options))
        {
            dupCtx.SaleOrders.Add(new SaleOrder
            {
                OrderCode = created.OrderCode,
                StaffId = admin.StaffId,
                Subtotal = 50_000m,
                DiscountPercent = 0m,
                DiscountAmount = 0m,
                TotalAmount = 50_000m,
                PaymentMethod = PaymentMethod.Cash,
                AmountPaid = 50_000m,
                ChangeAmount = 0m,
                CreatedAtUtc = DateTime.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => dupCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Restrict must prevent deleting a Book referenced by SaleOrderItems.
        await using (var delBookCtx = new BookstoreDbContext(options))
        {
            var trackedBook = await delBookCtx.Books.FirstAsync(b => b.Id == book.Id);
            delBookCtx.Books.Remove(trackedBook);
            await Assert.ThrowsAsync<DbUpdateException>(() => delBookCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Restrict must prevent deleting a StaffAccount referenced by SaleOrders.
        await using (var delStaffCtx = new BookstoreDbContext(options))
        {
            var trackedStaff = await delStaffCtx.StaffAccounts.FirstAsync(s => s.Id == admin.StaffId);
            delStaffCtx.StaffAccounts.Remove(trackedStaff);
            await Assert.ThrowsAsync<DbUpdateException>(() => delStaffCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Cascade must delete SaleOrderItems when parent SaleOrder is deleted.
        await using (var delOrderCtx = new BookstoreDbContext(options))
        {
            var trackedOrder = await delOrderCtx.SaleOrders.FirstAsync(o => o.Id == created.Id);
            delOrderCtx.SaleOrders.Remove(trackedOrder);
            await delOrderCtx.SaveChangesAsync();

            var remainingItems = await delOrderCtx.SaleOrderItems.CountAsync(i => i.SaleOrderId == created.Id);
            Assert.Equal(0, remainingItems);
        }
    }

    [Fact]
    public async Task CreateOrderAsync_ConcurrentAcrossDistinctEnvironmentsOnSameDb_NeverOversells()
    {
        using var db = new TempDbScope();
        await using var env1 = PosModuleFactory.CreateForSqlite(db.ConnectionString);
        await using var env2 = PosModuleFactory.CreateForSqlite(db.ConnectionString);

        await env1.InitializeAsync();
        await env2.InitializeAsync();

        var admin = (await env1.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var category = (await env1.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("CrossEnv"))).Data!;
        var book = (await env1.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-CROSS-01", "Last Copy Cross Env", "Author", category.Id, 60_000m, 1))).Data!;

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var t1 = Task.Run(async () =>
        {
            await gate.Task;
            return await env1.PosOrderService.CreateOrderAsync(
                admin,
                new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 60_000m));
        });

        var t2 = Task.Run(async () =>
        {
            await gate.Task;
            return await env2.PosOrderService.CreateOrderAsync(
                admin,
                new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Card, 60_000m));
        });

        gate.SetResult();
        var results = await Task.WhenAll(t1, t2);

        Assert.Equal(1, results.Count(r => r.Succeeded));
        Assert.Equal(1, results.Count(r => !r.Succeeded));

        var bookAfter = await env1.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.Equal(0, bookAfter.Data!.StockQuantity);
    }

    [Theory]
    [InlineData(10.05, 50, 10.00, 5.03, 5.02, 4.98)]
    [InlineData(200000, 10, 200000, 20000, 180000, 20000)]
    [InlineData(150000, 100, 0, 150000, 0, 0)]
    [InlineData(75000, 0, 100000, 0, 75000, 25000)]
    public void PosPricingCalculator_CalculatesDiscountAndChangeAccurately(
        double subtotal,
        double discountPercent,
        double amountPaid,
        double expectedDiscount,
        double expectedTotal,
        double expectedChange)
    {
        var result = PosPricingCalculator.CalculateTotals(
            (decimal)subtotal,
            (decimal)discountPercent,
            (decimal)amountPaid);

        Assert.Equal((decimal)subtotal, result.Subtotal);
        Assert.Equal((decimal)expectedDiscount, result.DiscountAmount);
        Assert.Equal((decimal)expectedTotal, result.TotalAmount);
        Assert.Equal((decimal)expectedChange, result.ChangeAmount);
    }

    [Fact]
    public async Task PosEnvironment_InitializeAfterDispose_ThrowsObjectDisposedException()
    {
        using var db = new TempDbScope();
        var env = PosModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();
        await env.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => env.InitializeAsync());
    }
}
