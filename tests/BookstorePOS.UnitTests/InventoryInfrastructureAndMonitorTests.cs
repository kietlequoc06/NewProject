using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.UnitTests;

public sealed class InventoryInfrastructureAndMonitorTests
{
    private sealed class TempDbScope : IDisposable
    {
        public string DbPath { get; } = Path.Combine(
            Path.GetTempPath(),
            $"bookstorepos-unit-feat04-{Guid.NewGuid():N}.db");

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
    public async Task InitializeAsync_UpgradesLegacyFeat03Database_PreservingOrdersAndEnablingStockReceipts()
    {
        using var db = new TempDbScope();

        // Simulate a legacy FEAT-03 database with 5 tables (no StockReceipts / StockReceiptItems).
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

                INSERT INTO "Categories" ("Name", "NormalizedName", "Description", "IsActive", "CreatedAtUtc")
                VALUES ('Lập trình', 'LẬP TRÌNH', 'Legacy FEAT-03 category', 1, '2026-12-01T00:00:00Z');
                INSERT INTO "Books" ("Isbn", "NormalizedIsbn", "Title", "Author", "Publisher", "CategoryId", "UnitPrice", "StockQuantity", "LowStockThreshold", "IsActive", "CreatedAtUtc", "UpdatedAtUtc")
                VALUES ('978-LEGACY-INV-01', '978-LEGACY-INV-01', 'Clean Architecture', 'Robert C. Martin', NULL, 1, '180000', 2, 5, 1, '2026-12-01T00:00:00Z', '2026-12-01T00:00:00Z');
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        await using var env = InventoryModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
        Assert.True(login.Succeeded, login.ErrorMessage);
        var admin = login.Session!;

        var existingBook = await env.BookService.GetBookByIsbnAsync(admin, "978-LEGACY-INV-01");
        Assert.True(existingBook.Succeeded, existingBook.ErrorMessage);
        Assert.Equal(2, existingBook.Data!.StockQuantity);

        var initialAlerts = await env.LowStockMonitor.RefreshNowAsync();
        Assert.Single(initialAlerts, a => a.BookId == existingBook.Data.Id && a.Deficit == 3);

        var receiptResult = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest(
                "NXB Khoa Học Kỹ Thuật",
                new[] { new StockReceiptItemRequest(existingBook.Data.Id, 10, 110_000m) },
                "Nâng cấp từ FEAT-03"));
        Assert.True(receiptResult.Succeeded, receiptResult.ErrorMessage);
        Assert.Equal(1_100_000m, receiptResult.Data!.TotalCost);

        var afterAlerts = await env.LowStockMonitor.RefreshNowAsync();
        Assert.Empty(afterAlerts);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, existingBook.Data.Id);
        Assert.Equal(12, bookAfter.Data!.StockQuantity);
    }

    [Fact]
    public async Task ConcurrentStockReceiptsAndPosSales_ShareSqliteWriteLock_WithoutLostUpdates()
    {
        using var db = new TempDbScope();
        await using var env = InventoryModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var admin = (await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var category = (await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("Concurrency"))).Data!;
        var book = (await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-CONC-MIX-01", "Mixed Concurrency Book", "Author", category.Id, 50_000m, 10))).Data!;

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var importTasks = Enumerable.Range(1, 4).Select(i => Task.Run(async () =>
        {
            await gate.Task;
            return await env.InventoryService.CreateStockReceiptAsync(
                admin,
                new CreateStockReceiptRequest(
                    $"NCC Mix {i}",
                    new[] { new StockReceiptItemRequest(book.Id, 5, 30_000m) }));
        })).ToArray();

        var saleTasks = Enumerable.Range(1, 4).Select(_ => Task.Run(async () =>
        {
            await gate.Task;
            return await env.PosOrderService.CreateOrderAsync(
                admin,
                new CreateSaleOrderRequest(
                    new[] { new SaleOrderItemRequest(book.Id, 2) },
                    PaymentMethod.Cash,
                    100_000m));
        })).ToArray();

        gate.SetResult();

        var importResults = await Task.WhenAll(importTasks);
        var saleResults = await Task.WhenAll(saleTasks);

        Assert.All(importResults, r => Assert.True(r.Succeeded, r.ErrorMessage));
        Assert.All(saleResults, r => Assert.True(r.Succeeded, r.ErrorMessage));

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        // 10 + (4 * 5) - (4 * 2) = 22
        Assert.Equal(22, bookAfter.Data!.StockQuantity);
    }

    [Fact]
    public async Task ConcurrentStockReceipts_AcrossDistinctEnvironmentsOnSameDb_PreserveAllStockIncrements()
    {
        using var db = new TempDbScope();
        await using var env1 = InventoryModuleFactory.CreateForSqlite(db.ConnectionString);
        await using var env2 = InventoryModuleFactory.CreateForSqlite(db.ConnectionString);

        await env1.InitializeAsync();
        await env2.InitializeAsync();

        var admin = (await env1.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var category = (await env1.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("CrossEnvInv"))).Data!;
        var book = (await env1.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-CROSS-INV-01", "Cross Env Import Book", "Author", category.Id, 75_000m, 4))).Data!;

        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var t1 = Task.Run(async () =>
        {
            await gate.Task;
            return await env1.InventoryService.CreateStockReceiptAsync(
                admin,
                new CreateStockReceiptRequest("NCC 1", new[] { new StockReceiptItemRequest(book.Id, 6, 40_000m) }));
        });

        var t2 = Task.Run(async () =>
        {
            await gate.Task;
            return await env2.InventoryService.CreateStockReceiptAsync(
                admin,
                new CreateStockReceiptRequest("NCC 2", new[] { new StockReceiptItemRequest(book.Id, 7, 41_000m) }));
        });

        gate.SetResult();
        var results = await Task.WhenAll(t1, t2);

        Assert.All(results, r => Assert.True(r.Succeeded, r.ErrorMessage));

        var bookAfter = await env1.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.Equal(17, bookAfter.Data!.StockQuantity); // 4 + 6 + 7
    }

    [Fact]
    public async Task DbContext_EnforcesReceiptCodeUniqueness_RestrictForeignKeys_AndCascadeItems()
    {
        using var db = new TempDbScope();
        await using var env = InventoryModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var admin = (await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var category = (await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("SchemaInv"))).Data!;
        var book = (await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-INV-FK-01", "FK Receipt Book", "Author", category.Id, 60_000m, 3))).Data!;

        var created = (await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NCC Schema", new[] { new StockReceiptItemRequest(book.Id, 2, 35_000m) }))).Data!;

        var options = new DbContextOptionsBuilder<BookstoreDbContext>()
            .UseSqlite(db.ConnectionString)
            .Options;

        // Unique index IX_StockReceipts_ReceiptCode must reject duplicates at DB level.
        await using (var dupCtx = new BookstoreDbContext(options))
        {
            dupCtx.StockReceipts.Add(new StockReceipt
            {
                ReceiptCode = created.ReceiptCode,
                StaffId = admin.StaffId,
                SupplierName = "Duplicate",
                TotalCost = 70_000m,
                CreatedAtUtc = DateTime.UtcNow
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => dupCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Restrict must prevent deleting a Book referenced by StockReceiptItems.
        await using (var delBookCtx = new BookstoreDbContext(options))
        {
            var trackedBook = await delBookCtx.Books.FirstAsync(b => b.Id == book.Id);
            delBookCtx.Books.Remove(trackedBook);
            await Assert.ThrowsAsync<DbUpdateException>(() => delBookCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Restrict must prevent deleting a StaffAccount referenced by StockReceipts.
        await using (var delStaffCtx = new BookstoreDbContext(options))
        {
            var trackedStaff = await delStaffCtx.StaffAccounts.FirstAsync(s => s.Id == admin.StaffId);
            delStaffCtx.StaffAccounts.Remove(trackedStaff);
            await Assert.ThrowsAsync<DbUpdateException>(() => delStaffCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Cascade must delete StockReceiptItems when parent StockReceipt is deleted.
        await using (var delReceiptCtx = new BookstoreDbContext(options))
        {
            var trackedReceipt = await delReceiptCtx.StockReceipts.FirstAsync(r => r.Id == created.Id);
            delReceiptCtx.StockReceipts.Remove(trackedReceipt);
            await delReceiptCtx.SaveChangesAsync();

            var remainingItems = await delReceiptCtx.StockReceiptItems.CountAsync(i => i.StockReceiptId == created.Id);
            Assert.Equal(0, remainingItems);
        }
    }

    [Fact]
    public async Task InventoryEnvironmentAndMonitor_AfterDispose_ThrowObjectDisposedExceptionOnReuse()
    {
        using var db = new TempDbScope();
        var env = InventoryModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();
        await env.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => env.InitializeAsync());
        Assert.Throws<ObjectDisposedException>(() => env.LowStockMonitor.Start(TimeSpan.FromMilliseconds(100)));
    }
}
