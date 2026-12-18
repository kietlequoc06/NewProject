using System.Text.RegularExpressions;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;

namespace BookstorePOS.AcceptanceTests;

public sealed class InventoryAndLowStockAcceptanceTests
{
    private static readonly Regex ReceiptCodePattern = new(@"^IMP-\d{8}-[A-Za-z0-9]{6,}$", RegexOptions.Compiled);

    #region Factory & AC-01: Initialization

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateForSqlite_WithNullEmptyOrWhitespace_ThrowsArgumentException(string? connectionString)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() => InventoryModuleFactory.CreateForSqlite(connectionString!));
        Assert.Equal("connectionString", ex.ParamName);
    }

    [Fact]
    public async Task InitializeAsync_CreatesSchema_SeedsAdmin_StartsWithZeroReceipts_AndIsIdempotent()
    {
        using var db = new TempSqliteDatabase();

        await using (var env = InventoryModuleFactory.CreateForSqlite(db.ConnectionString))
        {
            await env.InitializeAsync();
            await env.InitializeAsync(); // Idempotent

            var adminLogin = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
            Assert.True(adminLogin.Succeeded);
            Assert.NotNull(adminLogin.Session);
            Assert.Equal(UserRole.Admin, adminLogin.Session!.Role);

            var receiptsResult = await env.InventoryService.GetStockReceiptsAsync(adminLogin.Session);
            Assert.True(receiptsResult.Succeeded);
            Assert.NotNull(receiptsResult.Data);
            Assert.Empty(receiptsResult.Data!);

            var lowStockResult = await env.InventoryService.GetLowStockBooksAsync(adminLogin.Session);
            Assert.True(lowStockResult.Succeeded);
            Assert.NotNull(lowStockResult.Data);
            Assert.Empty(lowStockResult.Data!);

            var ordersResult = await env.PosOrderService.GetOrdersAsync(adminLogin.Session);
            Assert.True(ordersResult.Succeeded);
            Assert.NotNull(ordersResult.Data);
            Assert.Empty(ordersResult.Data!);
        }

        // Re-open on same SQLite file to ensure idempotency across environment instances
        await using (var reopened = InventoryModuleFactory.CreateForSqlite(db.ConnectionString))
        {
            await reopened.InitializeAsync();
            var adminLogin = await reopened.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
            Assert.True(adminLogin.Succeeded);
            Assert.NotNull(adminLogin.Session);

            var receiptsResult = await reopened.InventoryService.GetStockReceiptsAsync(adminLogin.Session);
            Assert.True(receiptsResult.Succeeded);
            Assert.Empty(receiptsResult.Data!);
        }
    }

    #endregion

    #region AC-02: CreateStockReceiptAsync — Authorization & Active Staff

    [Fact]
    public async Task CreateStockReceiptAsync_WithoutActor_OrByCashier_Fails()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var cashier = await CreateAndLoginStaffAsync(env, admin, "cashier01", "Cashier@123", "Thu Ngan 01", UserRole.Cashier);
        var category = await CreateCategoryAsync(env, admin, "Van hoc");
        var book = await CreateBookAsync(env, admin, "9786041000011", "De Men Phieu Luu Ky", category.Id, 50_000m, initialStock: 4);

        var request = new CreateStockReceiptRequest(
            "NXB Kim Dong",
            new[] { new StockReceiptItemRequest(book.Id, 5, 30_000m) });

        var nullActorResult = await env.InventoryService.CreateStockReceiptAsync(null, request);
        Assert.False(nullActorResult.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(nullActorResult.ErrorMessage));

        var cashierResult = await env.InventoryService.CreateStockReceiptAsync(cashier, request);
        Assert.False(cashierResult.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(cashierResult.ErrorMessage));

        var reloadedBook = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(reloadedBook.Succeeded);
        Assert.Equal(4, reloadedBook.Data!.StockQuantity);

        var receipts = await env.InventoryService.GetStockReceiptsAsync(admin);
        Assert.True(receipts.Succeeded);
        Assert.Empty(receipts.Data!);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_ByDeactivatedAdmin_Fails_AndLeavesStockUnchanged()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var rootAdmin = await LoginAdminAsync(env);
        var secondAdmin = await CreateAndLoginStaffAsync(env, rootAdmin, "admin02", "Admin2@123", "Quan Tri 02", UserRole.Admin);
        var category = await CreateCategoryAsync(env, rootAdmin, "Khoa hoc");
        var book = await CreateBookAsync(env, rootAdmin, "9786041000028", "Vu Tru Trong Vo Hat De", category.Id, 120_000m, initialStock: 3);

        var deactivateResult = await env.StaffService.SetStaffActiveAsync(rootAdmin, secondAdmin.StaffId, false);
        Assert.True(deactivateResult.Succeeded);

        var request = new CreateStockReceiptRequest(
            "NXB Tre",
            new[] { new StockReceiptItemRequest(book.Id, 10, 70_000m) });

        var result = await env.InventoryService.CreateStockReceiptAsync(secondAdmin, request);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var reloadedBook = await env.BookService.GetBookByIdAsync(rootAdmin, book.Id);
        Assert.True(reloadedBook.Succeeded);
        Assert.Equal(3, reloadedBook.Data!.StockQuantity);

        var receipts = await env.InventoryService.GetStockReceiptsAsync(rootAdmin);
        Assert.True(receipts.Succeeded);
        Assert.Empty(receipts.Data!);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_ByNonExistentAdminSession_Fails()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Kinh te");
        var book = await CreateBookAsync(env, admin, "9786041000035", "Nha Dau Tu Thong Minh", category.Id, 150_000m, initialStock: 5);

        var ghostAdmin = new AuthSession(999_999, "ghost_admin", "Ghost Admin", UserRole.Admin);
        var request = new CreateStockReceiptRequest(
            "NXB Tong Hop",
            new[] { new StockReceiptItemRequest(book.Id, 2, 90_000m) });

        var result = await env.InventoryService.CreateStockReceiptAsync(ghostAdmin, request);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    #endregion

    #region AC-02: CreateStockReceiptAsync — Input Validation

    [Fact]
    public async Task CreateStockReceiptAsync_WithNullRequest_Fails()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);

        var result = await env.InventoryService.CreateStockReceiptAsync(admin, null!);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("  A  ")]
    [InlineData("151_CHARS")]
    public async Task CreateStockReceiptAsync_WithInvalidSupplierName_Fails(string? supplierCase)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Cong nghe");
        var book = await CreateBookAsync(env, admin, "9786041000042", "Clean Code", category.Id, 200_000m, initialStock: 5);

        var supplierName = supplierCase == "151_CHARS" ? new string('S', 151) : supplierCase!;
        var request = new CreateStockReceiptRequest(
            supplierName,
            new[] { new StockReceiptItemRequest(book.Id, 2, 120_000m) });

        var result = await env.InventoryService.CreateStockReceiptAsync(admin, request);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task CreateStockReceiptAsync_WithBoundarySupplierNameAndNotesNormalization_Succeeds()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Ky nang");
        var book = await CreateBookAsync(env, admin, "9786041000059", "Dac Nhan Tam", category.Id, 80_000m, initialStock: 1);

        // Min length 2 after Trim, whitespace-only Notes -> normalized to null
        var minSupplierResult = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest(
                "  AB  ",
                new[] { new StockReceiptItemRequest(book.Id, 2, 40_000m) },
                "   "));

        Assert.True(minSupplierResult.Succeeded);
        Assert.NotNull(minSupplierResult.Data);
        Assert.Equal("AB", minSupplierResult.Data!.SupplierName);
        Assert.Null(minSupplierResult.Data.Notes);

        // Max length 150 after Trim, padded Notes -> trimmed
        var maxSupplier = new string('N', 150);
        var maxSupplierResult = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest(
                $"  {maxSupplier}  ",
                new[] { new StockReceiptItemRequest(book.Id, 3, 41_000m) },
                "  Nhap bo sung dot 2  "));

        Assert.True(maxSupplierResult.Succeeded);
        Assert.NotNull(maxSupplierResult.Data);
        Assert.Equal(maxSupplier, maxSupplierResult.Data!.SupplierName);
        Assert.Equal("Nhap bo sung dot 2", maxSupplierResult.Data.Notes);

        var reloaded = await env.InventoryService.GetStockReceiptByIdAsync(admin, maxSupplierResult.Data.Id);
        Assert.True(reloaded.Succeeded);
        Assert.Equal(maxSupplier, reloaded.Data!.SupplierName);
        Assert.Equal("Nhap bo sung dot 2", reloaded.Data.Notes);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_WithNullEmptyOrNullElementItems_Fails()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);

        var nullItems = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB Tre", null!));
        Assert.False(nullItems.Succeeded);

        var emptyItems = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB Tre", Array.Empty<StockReceiptItemRequest>()));
        Assert.False(emptyItems.Succeeded);

        var nullElementItems = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB Tre", new StockReceiptItemRequest[] { null! }));
        Assert.False(nullElementItems.Succeeded);
    }

    [Theory]
    [InlineData(false, 0, 5, 40000)]
    [InlineData(false, -1, 5, 40000)]
    [InlineData(true, 0, 0, 40000)]
    [InlineData(true, 0, -3, 40000)]
    [InlineData(true, 0, 5, 0)]
    [InlineData(true, 0, 5, -1000)]
    public async Task CreateStockReceiptAsync_WithInvalidItemValues_Fails(
        bool useValidBookId,
        int overrideBookId,
        int quantity,
        decimal unitCost)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Lich su");
        var book = await CreateBookAsync(env, admin, "9786041000066", "Dai Viet Su Ky", category.Id, 110_000m, initialStock: 4);

        var targetBookId = useValidBookId ? book.Id : overrideBookId;
        var request = new CreateStockReceiptRequest(
            "NXB Chinh Tri",
            new[] { new StockReceiptItemRequest(targetBookId, quantity, unitCost) });

        var result = await env.InventoryService.CreateStockReceiptAsync(admin, request);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var reloadedBook = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.Equal(4, reloadedBook.Data!.StockQuantity);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_WithDuplicateBookIdInSameReceipt_Fails_AndLeavesStockUnchanged()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Thieu nhi");
        var bookA = await CreateBookAsync(env, admin, "9786041000073", "Doraemon Tap 1", category.Id, 25_000m, initialStock: 6);

        var request = new CreateStockReceiptRequest(
            "NXB Kim Dong",
            new[]
            {
                new StockReceiptItemRequest(bookA.Id, 5, 40_000m),
                new StockReceiptItemRequest(bookA.Id, 3, 42_000m)
            });

        var result = await env.InventoryService.CreateStockReceiptAsync(admin, request);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var reloadedBook = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        Assert.True(reloadedBook.Succeeded);
        Assert.Equal(6, reloadedBook.Data!.StockQuantity);

        var receipts = await env.InventoryService.GetStockReceiptsAsync(admin);
        Assert.True(receipts.Succeeded);
        Assert.Empty(receipts.Data!);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_WithNonExistentOrInactiveBook_Fails()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Ngoai ngu");
        var inactiveBook = await CreateBookAsync(env, admin, "9786041000080", "English Grammar", category.Id, 95_000m, initialStock: 3);

        var deactivate = await env.BookService.SetBookActiveAsync(admin, inactiveBook.Id, false);
        Assert.True(deactivate.Succeeded);

        var missingBookResult = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB Giao Duc", new[] { new StockReceiptItemRequest(999_999, 5, 50_000m) }));
        Assert.False(missingBookResult.Succeeded);

        var inactiveBookResult = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB Giao Duc", new[] { new StockReceiptItemRequest(inactiveBook.Id, 5, 50_000m) }));
        Assert.False(inactiveBookResult.Succeeded);

        var reloadedBook = await env.BookService.GetBookByIdAsync(admin, inactiveBook.Id);
        Assert.Equal(3, reloadedBook.Data!.StockQuantity);
    }

    #endregion

    #region AC-02: Atomic Transaction, Rollback, Snapshot Immutability & Concurrency

    [Fact]
    public async Task CreateStockReceiptAsync_ValidMultiItemReceipt_UpdatesStockCalculatesTotalsGeneratesUniqueCodesAndPersists()
    {
        using var db = new TempSqliteDatabase();
        int receipt1Id;
        string receipt1Code;
        int bookAId;
        int bookBId;

        await using (var env = await CreateInitializedEnvironmentAsync(db))
        {
            var admin = await LoginAdminAsync(env);
            var category = await CreateCategoryAsync(env, admin, "Lap trinh");
            var bookA = await CreateBookAsync(env, admin, "9786041000097", "C# in Depth", category.Id, 90_000m, initialStock: 2);
            var bookB = await CreateBookAsync(env, admin, "9786041000103", "CLR via C#", category.Id, 130_000m, initialStock: 7);
            bookAId = bookA.Id;
            bookBId = bookB.Id;

            var receipt1Result = await env.InventoryService.CreateStockReceiptAsync(
                admin,
                new CreateStockReceiptRequest(
                    "NXB Tre",
                    new[]
                    {
                        new StockReceiptItemRequest(bookA.Id, 10, 45_000m),
                        new StockReceiptItemRequest(bookB.Id, 4, 80_000m)
                    },
                    "Nhap lo dau quy"));

            Assert.True(receipt1Result.Succeeded);
            Assert.NotNull(receipt1Result.Data);
            var r1 = receipt1Result.Data!;
            Assert.True(r1.Id > 0);
            Assert.Matches(ReceiptCodePattern, r1.ReceiptCode);
            Assert.Equal(admin.StaffId, r1.StaffId);
            Assert.Equal(admin.FullName, r1.StaffName);
            Assert.Equal("NXB Tre", r1.SupplierName);
            Assert.Equal("Nhap lo dau quy", r1.Notes);
            Assert.Equal(770_000m, r1.TotalCost); // 10*45,000 + 4*80,000
            Assert.Equal(2, r1.Items.Count);

            var itemA = Assert.Single(r1.Items, i => i.BookId == bookA.Id);
            Assert.Equal("9786041000097", itemA.Isbn);
            Assert.Equal("C# in Depth", itemA.Title);
            Assert.Equal(10, itemA.Quantity);
            Assert.Equal(45_000m, itemA.UnitCost);
            Assert.Equal(450_000m, itemA.LineTotal);

            var itemB = Assert.Single(r1.Items, i => i.BookId == bookB.Id);
            Assert.Equal("9786041000103", itemB.Isbn);
            Assert.Equal("CLR via C#", itemB.Title);
            Assert.Equal(4, itemB.Quantity);
            Assert.Equal(80_000m, itemB.UnitCost);
            Assert.Equal(320_000m, itemB.LineTotal);

            receipt1Id = r1.Id;
            receipt1Code = r1.ReceiptCode;

            // Create a second receipt to verify ReceiptCode uniqueness
            var receipt2Result = await env.InventoryService.CreateStockReceiptAsync(
                admin,
                new CreateStockReceiptRequest("NXB Tre", new[] { new StockReceiptItemRequest(bookA.Id, 1, 46_000m) }));

            Assert.True(receipt2Result.Succeeded);
            Assert.Matches(ReceiptCodePattern, receipt2Result.Data!.ReceiptCode);
            Assert.NotEqual(receipt1Code, receipt2Result.Data.ReceiptCode);
        }

        // Re-open SQLite DB to verify durability
        await using (var reopened = await CreateInitializedEnvironmentAsync(db))
        {
            var admin = await LoginAdminAsync(reopened);

            var bookA = await reopened.BookService.GetBookByIdAsync(admin, bookAId);
            var bookB = await reopened.BookService.GetBookByIdAsync(admin, bookBId);
            Assert.Equal(13, bookA.Data!.StockQuantity); // 2 + 10 + 1
            Assert.Equal(11, bookB.Data!.StockQuantity); // 7 + 4

            var receipt = await reopened.InventoryService.GetStockReceiptByIdAsync(admin, receipt1Id);
            Assert.True(receipt.Succeeded);
            Assert.Equal(receipt1Code, receipt.Data!.ReceiptCode);
            Assert.Equal(770_000m, receipt.Data.TotalCost);
            Assert.Equal(2, receipt.Data.Items.Count);
        }
    }

    [Fact]
    public async Task CreateStockReceiptAsync_WhenSecondItemIsInactive_RollsBackAllStockAndCreatesZeroReceipts()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Giao duc");
        var bookA = await CreateBookAsync(env, admin, "9786041000110", "Sach A Hop Le", category.Id, 60_000m, initialStock: 2);
        var bookB = await CreateBookAsync(env, admin, "9786041000127", "Sach B Ngung Kinh Doanh", category.Id, 70_000m, initialStock: 4);

        var deactivate = await env.BookService.SetBookActiveAsync(admin, bookB.Id, false);
        Assert.True(deactivate.Succeeded);

        var request = new CreateStockReceiptRequest(
            "NXB Tre",
            new[]
            {
                new StockReceiptItemRequest(bookA.Id, 5, 35_000m),
                new StockReceiptItemRequest(bookB.Id, 3, 40_000m)
            });

        var result = await env.InventoryService.CreateStockReceiptAsync(admin, request);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var reloadedA = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        var reloadedB = await env.BookService.GetBookByIdAsync(admin, bookB.Id);
        Assert.Equal(2, reloadedA.Data!.StockQuantity);
        Assert.Equal(4, reloadedB.Data!.StockQuantity);

        var receipts = await env.InventoryService.GetStockReceiptsAsync(admin);
        Assert.True(receipts.Succeeded);
        Assert.Empty(receipts.Data!);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_WhenSecondItemDoesNotExist_RollsBackAllStockAndCreatesZeroReceipts()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Giao duc");
        var bookA = await CreateBookAsync(env, admin, "9786041000134", "Sach A Hop Le", category.Id, 60_000m, initialStock: 2);

        var request = new CreateStockReceiptRequest(
            "NXB Tre",
            new[]
            {
                new StockReceiptItemRequest(bookA.Id, 5, 35_000m),
                new StockReceiptItemRequest(888_888, 3, 40_000m)
            });

        var result = await env.InventoryService.CreateStockReceiptAsync(admin, request);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var reloadedA = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        Assert.Equal(2, reloadedA.Data!.StockQuantity);

        var receipts = await env.InventoryService.GetStockReceiptsAsync(admin);
        Assert.True(receipts.Succeeded);
        Assert.Empty(receipts.Data!);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_PreservesImmutableBookSnapshot_AfterBookIsEdited()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Van hoc");
        var book = await CreateBookAsync(env, admin, "9786041000141", "Ten Sach Ban Dau", category.Id, 85_000m, initialStock: 2);

        var receiptResult = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest(
                "NXB Nha Nam",
                new[] { new StockReceiptItemRequest(book.Id, 5, 45_000m) }));
        Assert.True(receiptResult.Succeeded);
        var receiptId = receiptResult.Data!.Id;

        var updateResult = await env.BookService.UpdateBookAsync(
            admin,
            new UpdateBookRequest(
                book.Id,
                "9786041999999",
                "Ten Sach Da Doi Moi",
                "Tac Gia Moi",
                category.Id,
                150_000m,
                LowStockThreshold: 5,
                IsActive: true));
        Assert.True(updateResult.Succeeded);

        var byIdResult = await env.InventoryService.GetStockReceiptByIdAsync(admin, receiptId);
        Assert.True(byIdResult.Succeeded);
        var savedReceipt = byIdResult.Data!;
        Assert.Equal(225_000m, savedReceipt.TotalCost);

        var savedItem = Assert.Single(savedReceipt.Items);
        Assert.Equal("9786041000141", savedItem.Isbn);
        Assert.Equal("Ten Sach Ban Dau", savedItem.Title);
        Assert.Equal(5, savedItem.Quantity);
        Assert.Equal(45_000m, savedItem.UnitCost);
        Assert.Equal(225_000m, savedItem.LineTotal);

        var listResult = await env.InventoryService.GetStockReceiptsAsync(admin);
        Assert.True(listResult.Succeeded);
        var listItem = Assert.Single(Assert.Single(listResult.Data!).Items);
        Assert.Equal("9786041000141", listItem.Isbn);
        Assert.Equal("Ten Sach Ban Dau", listItem.Title);
    }

    [Fact]
    public async Task CreateStockReceiptAsync_ConcurrentReceiptsForSameBook_PreservesAllUpdatesWithoutLostUpdates()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Kinh dien");
        var book = await CreateBookAsync(env, admin, "9786041000158", "Nha Gia Kim", category.Id, 79_000m, initialStock: 5);

        var tasks = Enumerable.Range(1, 4)
            .Select(i => env.InventoryService.CreateStockReceiptAsync(
                admin,
                new CreateStockReceiptRequest(
                    $"NCC Dong Thoi {i}",
                    new[] { new StockReceiptItemRequest(book.Id, 3, 40_000m) })))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.All(results, r =>
        {
            Assert.True(r.Succeeded, r.ErrorMessage);
            Assert.NotNull(r.Data);
            Assert.Equal(120_000m, r.Data!.TotalCost);
        });

        Assert.Equal(4, results.Select(r => r.Data!.Id).Distinct().Count());
        Assert.Equal(4, results.Select(r => r.Data!.ReceiptCode).Distinct().Count());

        var reloadedBook = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(reloadedBook.Succeeded);
        Assert.Equal(17, reloadedBook.Data!.StockQuantity); // 5 + 4 * 3

        var allReceipts = await env.InventoryService.GetStockReceiptsAsync(admin);
        Assert.True(allReceipts.Succeeded);
        Assert.Equal(4, allReceipts.Data!.Count);
    }

    #endregion

    #region AC-03: Stock Receipt History Authorization & Querying

    [Fact]
    public async Task GetStockReceiptByIdAsync_And_GetStockReceiptsAsync_RequireAdminRole()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var cashier = await CreateAndLoginStaffAsync(env, admin, "cashier02", "Cashier@123", "Thu Ngan 02", UserRole.Cashier);
        var category = await CreateCategoryAsync(env, admin, "Tam ly");
        var book = await CreateBookAsync(env, admin, "9786041000165", "Tu Duy Nhanh Va Cham", category.Id, 160_000m, initialStock: 5);

        var created = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB The Gioi", new[] { new StockReceiptItemRequest(book.Id, 2, 95_000m) }));
        Assert.True(created.Succeeded);
        var receiptId = created.Data!.Id;

        Assert.False((await env.InventoryService.GetStockReceiptByIdAsync(null, receiptId)).Succeeded);
        Assert.False((await env.InventoryService.GetStockReceiptByIdAsync(cashier, receiptId)).Succeeded);
        Assert.False((await env.InventoryService.GetStockReceiptsAsync(null)).Succeeded);
        Assert.False((await env.InventoryService.GetStockReceiptsAsync(cashier)).Succeeded);

        var adminById = await env.InventoryService.GetStockReceiptByIdAsync(admin, receiptId);
        Assert.True(adminById.Succeeded);
        Assert.Equal(receiptId, adminById.Data!.Id);
        Assert.Equal(admin.FullName, adminById.Data.StaffName);
        Assert.Single(adminById.Data.Items);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(999_999)]
    public async Task GetStockReceiptByIdAsync_WithInvalidOrUnknownId_Fails(int receiptId)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);

        var result = await env.InventoryService.GetStockReceiptByIdAsync(admin, receiptId);
        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetStockReceiptsAsync_OrdersNewestFirst_AndFiltersByDateSupplierAndReceiptCodeCaseInsensitively()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Thieu nhi");
        var book = await CreateBookAsync(env, admin, "9786041000172", "Kinh Van Hoa", category.Id, 65_000m, initialStock: 2);

        var r1Res = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB Kim Dong", new[] { new StockReceiptItemRequest(book.Id, 2, 35_000m) }));
        Assert.True(r1Res.Succeeded, r1Res.ErrorMessage);
        var r1 = r1Res.Data!;
        await Task.Delay(30);

        var r2Res = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("Alpha Books Distribution", new[] { new StockReceiptItemRequest(book.Id, 3, 36_000m) }));
        Assert.True(r2Res.Succeeded, r2Res.ErrorMessage);
        var r2 = r2Res.Data!;
        await Task.Delay(30);

        var r3Res = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest("NXB Tre Ho Chi Minh", new[] { new StockReceiptItemRequest(book.Id, 4, 37_000m) }));
        Assert.True(r3Res.Succeeded, r3Res.ErrorMessage);
        var r3 = r3Res.Data!;

        // Default ordering: newest first (CreatedAtUtc DESC, then Id DESC)
        var allResult = await env.InventoryService.GetStockReceiptsAsync(admin);
        Assert.True(allResult.Succeeded);
        Assert.Equal(new[] { r3.Id, r2.Id, r1.Id }, allResult.Data!.Select(x => x.Id).ToArray());

        // FromUtc & ToUtc inclusive boundaries
        var fromR2 = await env.InventoryService.GetStockReceiptsAsync(admin, new StockReceiptQueryFilter(FromUtc: r2.CreatedAtUtc));
        Assert.True(fromR2.Succeeded);
        Assert.Equal(new[] { r3.Id, r2.Id }, fromR2.Data!.Select(x => x.Id).ToArray());

        var toR2 = await env.InventoryService.GetStockReceiptsAsync(admin, new StockReceiptQueryFilter(ToUtc: r2.CreatedAtUtc));
        Assert.True(toR2.Succeeded);
        Assert.Equal(new[] { r2.Id, r1.Id }, toR2.Data!.Select(x => x.Id).ToArray());

        var windowR2 = await env.InventoryService.GetStockReceiptsAsync(
            admin,
            new StockReceiptQueryFilter(FromUtc: r2.CreatedAtUtc, ToUtc: r2.CreatedAtUtc));
        Assert.True(windowR2.Succeeded);
        Assert.Equal(r2.Id, Assert.Single(windowR2.Data!).Id);

        // SupplierKeyword case-insensitive substring
        var supplierFilter = await env.InventoryService.GetStockReceiptsAsync(
            admin,
            new StockReceiptQueryFilter(SupplierKeyword: "alpha books"));
        Assert.True(supplierFilter.Succeeded);
        Assert.Equal(r2.Id, Assert.Single(supplierFilter.Data!).Id);

        // ReceiptCodeKeyword case-insensitive substring
        var codeSuffixLower = r3.ReceiptCode[^6..].ToLowerInvariant();
        var codeFilter = await env.InventoryService.GetStockReceiptsAsync(
            admin,
            new StockReceiptQueryFilter(ReceiptCodeKeyword: codeSuffixLower));
        Assert.True(codeFilter.Succeeded);
        Assert.Equal(r3.Id, Assert.Single(codeFilter.Data!).Id);

        // Non-matching filter returns empty list with Succeeded = true
        var noMatch = await env.InventoryService.GetStockReceiptsAsync(
            admin,
            new StockReceiptQueryFilter(SupplierKeyword: "KhongTonTaiXYZ"));
        Assert.True(noMatch.Succeeded);
        Assert.Empty(noMatch.Data!);
    }

    #endregion

    #region AC-04.1: GetLowStockBooksAsync

    [Fact]
    public async Task GetLowStockBooksAsync_WithoutActor_Fails_AndAllowsBothAdminAndCashier()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var cashier = await CreateAndLoginStaffAsync(env, admin, "cashier03", "Cashier@123", "Thu Ngan 03", UserRole.Cashier);
        var category = await CreateCategoryAsync(env, admin, "Khoa hoc");
        var lowBook = await CreateBookAsync(env, admin, "9786041000189", "Sapiens", category.Id, 180_000m, initialStock: 2, lowStockThreshold: 5);

        var nullResult = await env.InventoryService.GetLowStockBooksAsync(null);
        Assert.False(nullResult.Succeeded);

        var adminResult = await env.InventoryService.GetLowStockBooksAsync(admin);
        Assert.True(adminResult.Succeeded);
        Assert.Equal(lowBook.Id, Assert.Single(adminResult.Data!).BookId);

        var cashierResult = await env.InventoryService.GetLowStockBooksAsync(cashier);
        Assert.True(cashierResult.Succeeded);
        Assert.Equal(lowBook.Id, Assert.Single(cashierResult.Data!).BookId);
    }

    [Fact]
    public async Task GetLowStockBooksAsync_FiltersThresholdCalculatesDeficitRespectsIncludeInactiveAndSortsCorrectly()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Tong hop");

        // Spec example + tie-breaking books:
        // Stock = 0 (Deficit = 5)
        var bookX = await CreateBookAsync(env, admin, "9786041000196", "Book X", category.Id, 50_000m, initialStock: 0, lowStockThreshold: 5);
        // Stock = 2, tie on StockQuantity -> Title ASC (case-insensitive) -> BookId ASC
        var bookBeta = await CreateBookAsync(env, admin, "9786041000202", "beta book", category.Id, 50_000m, initialStock: 2, lowStockThreshold: 5);
        var bookAlpha1 = await CreateBookAsync(env, admin, "9786041000219", "Alpha Book", category.Id, 50_000m, initialStock: 2, lowStockThreshold: 5);
        var bookAlpha2 = await CreateBookAsync(env, admin, "9786041000226", "alpha book", category.Id, 50_000m, initialStock: 2, lowStockThreshold: 5);
        // Stock = 5 == Threshold (Deficit = 0) -> included
        var bookZ = await CreateBookAsync(env, admin, "9786041000233", "Book Z", category.Id, 50_000m, initialStock: 5, lowStockThreshold: 5);
        // Stock = 6 > Threshold -> excluded
        var bookW = await CreateBookAsync(env, admin, "9786041000240", "Book W", category.Id, 50_000m, initialStock: 6, lowStockThreshold: 5);
        // Inactive book with Stock = 1 <= Threshold -> excluded by default, included when includeInactive = true
        var inactiveLow = await CreateBookAsync(env, admin, "9786041000257", "Inactive Low", category.Id, 50_000m, initialStock: 1, lowStockThreshold: 5);
        Assert.True((await env.BookService.SetBookActiveAsync(admin, inactiveLow.Id, false)).Succeeded);

        // Default: includeInactive = false
        var activeOnlyResult = await env.InventoryService.GetLowStockBooksAsync(admin);
        Assert.True(activeOnlyResult.Succeeded);
        var activeAlerts = activeOnlyResult.Data!;

        Assert.DoesNotContain(activeAlerts, a => a.BookId == bookW.Id);
        Assert.DoesNotContain(activeAlerts, a => a.BookId == inactiveLow.Id);
        Assert.Equal(
            new[] { bookX.Id, bookAlpha1.Id, bookAlpha2.Id, bookBeta.Id, bookZ.Id },
            activeAlerts.Select(a => a.BookId).ToArray());

        Assert.Equal(5, activeAlerts[0].Deficit); // X: 5 - 0
        Assert.Equal(3, activeAlerts[1].Deficit); // Alpha1: 5 - 2
        Assert.Equal(3, activeAlerts[2].Deficit); // Alpha2: 5 - 2
        Assert.Equal(3, activeAlerts[3].Deficit); // Beta: 5 - 2
        Assert.Equal(0, activeAlerts[4].Deficit); // Z: 5 - 5
        Assert.All(activeAlerts, a =>
        {
            Assert.True(a.IsActive);
            Assert.Equal("Tong hop", a.CategoryName);
        });

        // includeInactive = true
        var withInactiveResult = await env.InventoryService.GetLowStockBooksAsync(admin, includeInactive: true);
        Assert.True(withInactiveResult.Succeeded);
        var allAlerts = withInactiveResult.Data!;

        Assert.DoesNotContain(allAlerts, a => a.BookId == bookW.Id);
        Assert.Equal(
            new[] { bookX.Id, inactiveLow.Id, bookAlpha1.Id, bookAlpha2.Id, bookBeta.Id, bookZ.Id },
            allAlerts.Select(a => a.BookId).ToArray());

        var inactiveAlert = allAlerts[1];
        Assert.Equal(inactiveLow.Id, inactiveAlert.BookId);
        Assert.Equal(4, inactiveAlert.Deficit);
        Assert.False(inactiveAlert.IsActive);
    }

    #endregion

    #region AC-04.2: ILowStockMonitor (Multithreading Background Polling)

    [Fact]
    public async Task LowStockMonitor_InitialState_IsIdleWithEmptyAlertsAndNullTimestamp()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);

        Assert.False(env.LowStockMonitor.IsRunning);
        Assert.Null(env.LowStockMonitor.LastCheckedAtUtc);
        Assert.Empty(env.LowStockMonitor.LatestAlerts);
    }

    [Fact]
    public async Task LowStockMonitor_RefreshNowAsync_ScansActiveLowStockBooksUpdatesStateAndRaisesAlertsUpdated()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Lap trinh");

        var bookZero = await CreateBookAsync(env, admin, "9786041000264", "Algorithms", category.Id, 120_000m, initialStock: 0, lowStockThreshold: 4);
        var bookTwo = await CreateBookAsync(env, admin, "9786041000271", "Design Patterns", category.Id, 130_000m, initialStock: 2, lowStockThreshold: 5);
        var bookOk = await CreateBookAsync(env, admin, "9786041000288", "Healthy Stock", category.Id, 90_000m, initialStock: 10, lowStockThreshold: 5);
        var bookInactive = await CreateBookAsync(env, admin, "9786041000295", "Inactive Book", category.Id, 90_000m, initialStock: 1, lowStockThreshold: 5);
        Assert.True((await env.BookService.SetBookActiveAsync(admin, bookInactive.Id, false)).Succeeded);

        IReadOnlyList<LowStockAlertDto>? eventSnapshot = null;
        var eventCount = 0;
        env.LowStockMonitor.AlertsUpdated += (_, alerts) =>
        {
            eventSnapshot = alerts;
            Interlocked.Increment(ref eventCount);
        };

        var beforeUtc = DateTime.UtcNow.AddSeconds(-1);
        var refreshed = await env.LowStockMonitor.RefreshNowAsync();
        var afterUtc = DateTime.UtcNow.AddSeconds(1);

        Assert.Equal(1, Volatile.Read(ref eventCount));
        Assert.NotNull(eventSnapshot);
        Assert.NotNull(env.LowStockMonitor.LastCheckedAtUtc);
        Assert.InRange(env.LowStockMonitor.LastCheckedAtUtc!.Value, beforeUtc, afterUtc);

        var expectedIds = new[] { bookZero.Id, bookTwo.Id };
        Assert.Equal(expectedIds, refreshed.Select(a => a.BookId).ToArray());
        Assert.Equal(expectedIds, env.LowStockMonitor.LatestAlerts.Select(a => a.BookId).ToArray());
        Assert.Equal(expectedIds, eventSnapshot!.Select(a => a.BookId).ToArray());

        Assert.DoesNotContain(refreshed, a => a.BookId == bookOk.Id || a.BookId == bookInactive.Id);
        Assert.Equal(4, refreshed[0].Deficit);
        Assert.Equal(3, refreshed[1].Deficit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5000)]
    public async Task LowStockMonitor_Start_WithZeroOrNegativeInterval_ThrowsArgumentOutOfRangeException(int intervalMs)
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            env.LowStockMonitor.Start(TimeSpan.FromMilliseconds(intervalMs)));

        Assert.Equal("interval", ex.ParamName);
        Assert.False(env.LowStockMonitor.IsRunning);
    }

    [Fact]
    public async Task LowStockMonitor_BackgroundPolling_DetectsLowStockAfterPosSale_ClearsAfterStockReceipt_AndStopsCleanly()
    {
        using var db = new TempSqliteDatabase();
        await using var env = await CreateInitializedEnvironmentAsync(db);
        var admin = await LoginAdminAsync(env);
        var cashier = await CreateAndLoginStaffAsync(env, admin, "cashier04", "Cashier@123", "Thu Ngan 04", UserRole.Cashier);
        var category = await CreateCategoryAsync(env, admin, "Ban chay");
        var book = await CreateBookAsync(env, admin, "9786041000301", "Atomic Habits", category.Id, 100_000m, initialStock: 6, lowStockThreshold: 5);

        var detectedLowStockTcs = new TaskCompletionSource<IReadOnlyList<LowStockAlertDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var clearedLowStockTcs = new TaskCompletionSource<IReadOnlyList<LowStockAlertDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var phase = 0; // 1 = waiting for low-stock detection, 2 = waiting for clear, 3 = stopped
        var eventsAfterStop = 0;

        env.LowStockMonitor.AlertsUpdated += (_, alerts) =>
        {
            var currentPhase = Volatile.Read(ref phase);
            if (currentPhase == 1 && alerts.Any(a => a.BookId == book.Id && a.StockQuantity == 4 && a.Deficit == 1))
            {
                detectedLowStockTcs.TrySetResult(alerts);
            }
            else if (currentPhase == 2 && alerts.All(a => a.BookId != book.Id))
            {
                clearedLowStockTcs.TrySetResult(alerts);
            }
            else if (currentPhase == 3)
            {
                Interlocked.Increment(ref eventsAfterStop);
            }
        };

        env.LowStockMonitor.Start(TimeSpan.FromMilliseconds(50));
        Assert.True(env.LowStockMonitor.IsRunning);

        // Step 1: POS sale drops stock from 6 -> 4 (<= Threshold 5)
        Volatile.Write(ref phase, 1);
        var saleResult = await env.PosOrderService.CreateOrderAsync(
            cashier,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 2) },
                PaymentMethod.Cash,
                AmountPaid: 200_000m));
        Assert.True(saleResult.Succeeded, saleResult.ErrorMessage);

        var detectedSnapshot = await detectedLowStockTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var alert = Assert.Single(detectedSnapshot, a => a.BookId == book.Id);
        Assert.Equal(4, alert.StockQuantity);
        Assert.Equal(5, alert.LowStockThreshold);
        Assert.Equal(1, alert.Deficit);
        Assert.Contains(env.LowStockMonitor.LatestAlerts, a => a.BookId == book.Id && a.StockQuantity == 4);
        Assert.NotNull(env.LowStockMonitor.LastCheckedAtUtc);

        // Step 2: Stock receipt raises stock from 4 -> 9 (> Threshold 5)
        Volatile.Write(ref phase, 2);
        var importResult = await env.InventoryService.CreateStockReceiptAsync(
            admin,
            new CreateStockReceiptRequest(
                "NXB The Gioi",
                new[] { new StockReceiptItemRequest(book.Id, 5, 60_000m) }));
        Assert.True(importResult.Succeeded, importResult.ErrorMessage);

        var clearedSnapshot = await clearedLowStockTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.DoesNotContain(clearedSnapshot, a => a.BookId == book.Id);
        Assert.DoesNotContain(env.LowStockMonitor.LatestAlerts, a => a.BookId == book.Id);

        // Step 3: StopAsync stops polling cleanly and emits no further AlertsUpdated events
        await env.LowStockMonitor.StopAsync();
        Assert.False(env.LowStockMonitor.IsRunning);

        Volatile.Write(ref phase, 3);
        // Trigger another stock drop to verify no background loop is still running
        var secondSale = await env.PosOrderService.CreateOrderAsync(
            cashier,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 6) },
                PaymentMethod.Cash,
                AmountPaid: 600_000m));
        Assert.True(secondSale.Succeeded, secondSale.ErrorMessage);

        await Task.Delay(250);
        Assert.Equal(0, Volatile.Read(ref eventsAfterStop));
    }

    [Fact]
    public async Task LowStockMonitor_StartAndStopAsync_AreIdempotent_AndEnvironmentDisposeStopsMonitorCleanly()
    {
        using var db = new TempSqliteDatabase();
        ILowStockMonitor monitorRef;
        var eventsAfterDispose = 0;
        var disposed = 0;

        await using (var env = await CreateInitializedEnvironmentAsync(db))
        {
            monitorRef = env.LowStockMonitor;
            var admin = await LoginAdminAsync(env);
            var category = await CreateCategoryAsync(env, admin, "Ky thuat");
            await CreateBookAsync(env, admin, "9786041000318", "System Design", category.Id, 140_000m, initialStock: 2, lowStockThreshold: 5);

            var firstTickTcs = new TaskCompletionSource<IReadOnlyList<LowStockAlertDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
            monitorRef.AlertsUpdated += (_, alerts) =>
            {
                if (Volatile.Read(ref disposed) == 1)
                {
                    Interlocked.Increment(ref eventsAfterDispose);
                    return;
                }

                if (alerts.Count > 0)
                {
                    firstTickTcs.TrySetResult(alerts);
                }
            };

            // StopAsync before Start is safe (idempotent)
            await monitorRef.StopAsync();
            Assert.False(monitorRef.IsRunning);

            // Calling Start twice while running is idempotent
            monitorRef.Start(TimeSpan.FromMilliseconds(50));
            monitorRef.Start(TimeSpan.FromMilliseconds(50));
            Assert.True(monitorRef.IsRunning);

            await firstTickTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

            // Calling StopAsync twice is safe (idempotent)
            await monitorRef.StopAsync();
            await monitorRef.StopAsync();
            Assert.False(monitorRef.IsRunning);

            // Restart monitor and leave it running to test DisposeAsync on environment
            monitorRef.Start(TimeSpan.FromMilliseconds(50));
            Assert.True(monitorRef.IsRunning);
        }

        // Environment has been disposed via await using
        Volatile.Write(ref disposed, 1);
        Assert.False(monitorRef.IsRunning);

        await Task.Delay(200);
        Assert.Equal(0, Volatile.Read(ref eventsAfterDispose));
    }

    #endregion

    #region Helpers

    private static async Task<IBookstoreInventoryEnvironment> CreateInitializedEnvironmentAsync(TempSqliteDatabase db)
    {
        var env = InventoryModuleFactory.CreateForSqlite(db.ConnectionString);
        await env.InitializeAsync();
        return env;
    }

    private static async Task<AuthSession> LoginAdminAsync(IBookstoreInventoryEnvironment env)
    {
        var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);
        return login.Session!;
    }

    private static async Task<AuthSession> CreateAndLoginStaffAsync(
        IBookstoreInventoryEnvironment env,
        AuthSession admin,
        string username,
        string password,
        string fullName,
        UserRole role)
    {
        var create = await env.StaffService.CreateStaffAsync(admin, new CreateStaffRequest(username, password, fullName, role));
        Assert.True(create.Succeeded, create.ErrorMessage);

        var login = await env.AuthService.LoginAsync(new LoginRequest(username, password));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);
        return login.Session!;
    }

    private static async Task<CategoryDto> CreateCategoryAsync(
        IBookstoreInventoryEnvironment env,
        AuthSession admin,
        string name)
    {
        var result = await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest(name));
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private static async Task<BookDto> CreateBookAsync(
        IBookstoreInventoryEnvironment env,
        AuthSession admin,
        string isbn,
        string title,
        int categoryId,
        decimal unitPrice,
        int initialStock,
        int lowStockThreshold = 5)
    {
        var result = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest(isbn, title, "Tac Gia", categoryId, unitPrice, initialStock, lowStockThreshold));
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private sealed class TempSqliteDatabase : IDisposable
    {
        public string FilePath { get; } = Path.Combine(
            Path.GetTempPath(),
            $"bookstore-pos-feat04-{Guid.NewGuid():N}.db");

        public string ConnectionString => $"Data Source={FilePath}";

        public void Dispose()
        {
            TryDeleteFile(FilePath);
            TryDeleteFile(FilePath + "-wal");
            TryDeleteFile(FilePath + "-shm");
        }

        private static void TryDeleteFile(string path)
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

    #endregion
}
