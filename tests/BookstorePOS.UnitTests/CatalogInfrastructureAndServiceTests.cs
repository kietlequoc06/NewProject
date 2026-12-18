using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Entities;
using BookstorePOS.Infrastructure;
using BookstorePOS.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookstorePOS.UnitTests;

public sealed class CatalogInfrastructureAndServiceTests
{
    private sealed class TempDbScope : IDisposable
    {
        public string DbPath { get; } = Path.Combine(
            Path.GetTempPath(),
            $"bookstorepos-unit-feat02-{Guid.NewGuid():N}.db");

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
    public async Task InitializeAsync_UpgradesLegacyFeat01Database_PreservingStaffAndAddingCatalogTables()
    {
        using var db = new TempDbScope();

        // Simulate a legacy FEAT-01 database containing ONLY StaffAccounts (no Categories or Books tables).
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
                INSERT INTO "StaffAccounts" ("Username", "NormalizedUsername", "PasswordHash", "FullName", "Role", "IsActive", "CreatedAtUtc")
                VALUES ('legacycashier', 'LEGACYCASHIER', 'PBKDF2$SHA256$100000$AAAA$BBBB', 'Legacy Cashier', 2, 1, '2026-12-01T00:00:00Z');
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        await using var env = CatalogModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
        Assert.True(login.Succeeded, login.ErrorMessage);
        var admin = login.Session!;

        // Existing FEAT-01 staff account must be preserved alongside seeded admin.
        var staffList = await env.StaffService.GetAllStaffAsync(admin);
        Assert.True(staffList.Succeeded, staffList.ErrorMessage);
        Assert.Contains(staffList.Data!, s => s.Username == "legacycashier");
        Assert.Contains(staffList.Data!, s => s.Username == "admin");

        // Newly added Categories & Books tables must work seamlessly on the upgraded DB.
        var category = await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("Văn học"));
        Assert.True(category.Succeeded, category.ErrorMessage);

        var book = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-LEGACY-01", "Đất Rừng Phương Nam", "Đoàn Giỏi", category.Data!.Id, 95000m, 8));
        Assert.True(book.Succeeded, book.ErrorMessage);
        Assert.Equal("Văn học", book.Data!.CategoryName);
    }

    [Fact]
    public async Task DbContext_EnforcesUniqueIndexes_AndRestrictsDeletingCategoryWithBooks()
    {
        using var db = new TempDbScope();
        await using var env = CatalogModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var options = new DbContextOptionsBuilder<BookstoreDbContext>()
            .UseSqlite(db.ConnectionString)
            .Options;

        await using var context = new BookstoreDbContext(options);
        var now = DateTime.UtcNow;

        var category = new Category
        {
            Name = "Khoa học",
            NormalizedName = "KHOA HỌC",
            IsActive = true,
            CreatedAtUtc = now
        };
        context.Categories.Add(category);
        await context.SaveChangesAsync();

        var book = new Book
        {
            Isbn = "ISBN-FK-01",
            NormalizedIsbn = "ISBN-FK-01",
            Title = "Vũ Trụ",
            Author = "Carl Sagan",
            CategoryId = category.Id,
            UnitPrice = 150000m,
            StockQuantity = 5,
            LowStockThreshold = 3,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        context.Books.Add(book);
        await context.SaveChangesAsync();

        // Unique index on NormalizedName must reject duplicate at DB level.
        await using (var dupCatCtx = new BookstoreDbContext(options))
        {
            dupCatCtx.Categories.Add(new Category
            {
                Name = "khoa học",
                NormalizedName = "KHOA HỌC",
                IsActive = true,
                CreatedAtUtc = now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => dupCatCtx.SaveChangesAsync());
        }

        // Unique index on NormalizedIsbn must reject duplicate at DB level.
        await using (var dupBookCtx = new BookstoreDbContext(options))
        {
            dupBookCtx.Books.Add(new Book
            {
                Isbn = "isbn-fk-01",
                NormalizedIsbn = "ISBN-FK-01",
                Title = "Duplicate",
                Author = "Author",
                CategoryId = category.Id,
                UnitPrice = 10000m,
                StockQuantity = 1,
                LowStockThreshold = 1,
                IsActive = true,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => dupBookCtx.SaveChangesAsync());
        }

        // DeleteBehavior.Restrict must prevent deleting a Category referenced by Books.
        await using (var delCatCtx = new BookstoreDbContext(options))
        {
            var trackedCat = await delCatCtx.Categories.FirstAsync(c => c.Id == category.Id);
            delCatCtx.Categories.Remove(trackedCat);
            await Assert.ThrowsAsync<DbUpdateException>(() => delCatCtx.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task SearchBooksAsync_MatchesVietnameseDiacriticsCaseInsensitively()
    {
        using var db = new TempDbScope();
        await using var env = CatalogModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();

        var admin = (await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"))).Session!;
        var cat = (await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest("Văn học Việt Nam"))).Data!;
        var created = (await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-VN-001", "Mắt Biếc", "Nguyễn Nhật Ánh", cat.Id, 110000m, 10))).Data!;

        var byLowerTitle = await env.BookService.SearchBooksAsync(admin, new BookSearchFilter(Keyword: "mắt biếc"));
        Assert.True(byLowerTitle.Succeeded, byLowerTitle.ErrorMessage);
        Assert.Equal(created.Id, Assert.Single(byLowerTitle.Data!).Id);

        var byUpperAuthor = await env.BookService.SearchBooksAsync(admin, new BookSearchFilter(Keyword: "NGUYỄN NHẬT ÁNH"));
        Assert.True(byUpperAuthor.Succeeded, byUpperAuthor.ErrorMessage);
        Assert.Equal(created.Id, Assert.Single(byUpperAuthor.Data!).Id);
    }

    [Fact]
    public async Task CatalogEnvironment_InitializeAfterDispose_ThrowsObjectDisposedException()
    {
        using var db = new TempDbScope();
        var env = CatalogModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();
        await env.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => env.InitializeAsync());
    }
}
