using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;
using Xunit;

namespace BookstorePOS.AcceptanceTests;

public sealed class CatalogAcceptanceTests
{
    private const string DefaultAdminUsername = "admin";
    private const string DefaultAdminPassword = "Admin@123";

    private sealed class TempDatabaseScope : IDisposable
    {
        public string DbPath { get; }
        public string ConnectionString => $"Data Source={DbPath}";

        public TempDatabaseScope()
        {
            DbPath = Path.Combine(
                Path.GetTempPath(),
                $"bookstorepos-feat02-{Guid.NewGuid():N}.db");
        }

        public IBookstoreCatalogEnvironment CreateEnvironment()
        {
            return CatalogModuleFactory.CreateForSqlite(ConnectionString);
        }

        public void Dispose()
        {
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
                // Ignore transient file locks on Windows after disposing SQLite connections.
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore transient file locks on Windows after disposing SQLite connections.
            }
        }
    }

    private static async Task<AuthSession> LoginDefaultAdminAsync(IBookstoreCatalogEnvironment env)
    {
        var login = await env.AuthService.LoginAsync(
            new LoginRequest(DefaultAdminUsername, DefaultAdminPassword));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);
        Assert.Equal(UserRole.Admin, login.Session!.Role);
        return login.Session;
    }

    private static async Task<AuthSession> CreateAndLoginCashierAsync(
        IBookstoreCatalogEnvironment env,
        AuthSession admin,
        string username = "cashier01",
        string password = "Cashier@123",
        string fullName = "Thu Ngan 01")
    {
        var created = await env.StaffService.CreateStaffAsync(
            admin,
            new CreateStaffRequest(username, password, fullName, UserRole.Cashier));
        Assert.True(created.Succeeded, created.ErrorMessage);

        var login = await env.AuthService.LoginAsync(new LoginRequest(username, password));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);
        Assert.Equal(UserRole.Cashier, login.Session!.Role);
        return login.Session;
    }

    private static async Task<CategoryDto> CreateCategoryOrFailAsync(
        IBookstoreCatalogEnvironment env,
        AuthSession admin,
        string name,
        string? description = null)
    {
        var result = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest(name, description));
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private static async Task<BookDto> CreateBookOrFailAsync(
        IBookstoreCatalogEnvironment env,
        AuthSession admin,
        CreateBookRequest request)
    {
        var result = await env.BookService.CreateBookAsync(admin, request);
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    #region Factory Validation

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void CreateForSqlite_ThrowsArgumentException_WhenConnectionStringIsNullOrWhiteSpace(string? connectionString)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() =>
            CatalogModuleFactory.CreateForSqlite(connectionString!));

        Assert.Equal("connectionString", ex.ParamName);
    }

    #endregion

    #region AC-01: Database Initialization

    [Fact]
    public async Task InitializeAsync_CreatesTables_SeedsDefaultAdmin_AndStartsWithEmptyCatalog()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();

        await env.InitializeAsync();

        var admin = await LoginDefaultAdminAsync(env);
        Assert.Equal(DefaultAdminUsername, admin.Username);

        var categories = await env.CategoryService.GetCategoriesAsync(admin, includeInactive: true);
        Assert.True(categories.Succeeded, categories.ErrorMessage);
        Assert.NotNull(categories.Data);
        Assert.Empty(categories.Data!);

        var books = await env.BookService.SearchBooksAsync(
            admin,
            new BookSearchFilter(IncludeInactive: true));
        Assert.True(books.Succeeded, books.ErrorMessage);
        Assert.NotNull(books.Data);
        Assert.Empty(books.Data!);
    }

    [Fact]
    public async Task InitializeAsync_IsIdempotent_WhenCalledMultipleTimes()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();

        await env.InitializeAsync();
        await env.InitializeAsync();

        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học", "Tiểu thuyết");
        var book = await CreateBookOrFailAsync(
            env,
            admin,
            new CreateBookRequest("978-604-1-0001", "Mắt Biếc", "Nguyễn Nhật Ánh", category.Id, 110000m, 10));

        await env.InitializeAsync();

        var staff = await env.StaffService.GetAllStaffAsync(admin);
        Assert.True(staff.Succeeded, staff.ErrorMessage);
        Assert.Single(staff.Data!, s => string.Equals(s.Username, DefaultAdminUsername, StringComparison.OrdinalIgnoreCase));

        var categories = await env.CategoryService.GetCategoriesAsync(admin, includeInactive: true);
        Assert.True(categories.Succeeded, categories.ErrorMessage);
        Assert.Single(categories.Data!);

        var fetchedBook = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(fetchedBook.Succeeded, fetchedBook.ErrorMessage);
        Assert.Equal(book.Isbn, fetchedBook.Data!.Isbn);
    }

    #endregion

    #region AC-02: Category Management (ICategoryService)

    [Fact]
    public async Task CreateCategoryAsync_AdminCreatesValidCategory_TrimsAndPersistsAcrossReopen()
    {
        using var db = new TempDatabaseScope();
        int createdId;

        await using (var env = db.CreateEnvironment())
        {
            await env.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(env);

            var result = await env.CategoryService.CreateCategoryAsync(
                admin,
                new CreateCategoryRequest("  Văn học ", "  Tiểu thuyết  "));

            Assert.True(result.Succeeded, result.ErrorMessage);
            Assert.NotNull(result.Data);
            Assert.True(result.Data!.Id > 0);
            Assert.Equal("Văn học", result.Data.Name);
            Assert.Equal("Tiểu thuyết", result.Data.Description);
            Assert.True(result.Data.IsActive);

            createdId = result.Data.Id;
        }

        await using (var reopened = db.CreateEnvironment())
        {
            await reopened.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(reopened);

            var list = await reopened.CategoryService.GetCategoriesAsync(admin, includeInactive: true);
            Assert.True(list.Succeeded, list.ErrorMessage);
            var persisted = Assert.Single(list.Data!);
            Assert.Equal(createdId, persisted.Id);
            Assert.Equal("Văn học", persisted.Name);
            Assert.Equal("Tiểu thuyết", persisted.Description);
            Assert.True(persisted.IsActive);
        }
    }

    [Fact]
    public async Task CreateCategoryAsync_SupportsBoundaryNameLengths_2And100Chars()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var name2 = "AB";
        var name100 = new string('C', 100);

        var res2 = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest($"  {name2}  "));
        Assert.True(res2.Succeeded, res2.ErrorMessage);
        Assert.Equal(name2, res2.Data!.Name);

        var res100 = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest($" {name100} "));
        Assert.True(res100.Succeeded, res100.ErrorMessage);
        Assert.Equal(name100, res100.Data!.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public async Task CreateCategoryAsync_NormalizesNullEmptyOrWhitespaceDescriptionToNull(string? description)
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var result = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest("Khoa học", description));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        Assert.Null(result.Data!.Description);
    }

    [Fact]
    public async Task CreateCategoryAsync_RejectsNullActorAndCashier()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);

        var nullActorResult = await env.CategoryService.CreateCategoryAsync(
            null,
            new CreateCategoryRequest("Kinh tế"));
        Assert.False(nullActorResult.Succeeded);
        Assert.Null(nullActorResult.Data);

        var cashierResult = await env.CategoryService.CreateCategoryAsync(
            cashier,
            new CreateCategoryRequest("Kinh tế"));
        Assert.False(cashierResult.Succeeded);
        Assert.Null(cashierResult.Data);
    }

    [Fact]
    public async Task CreateCategoryAsync_RejectsNullRequest()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var result = await env.CategoryService.CreateCategoryAsync(admin, null!);

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("  A  ")]
    public async Task CreateCategoryAsync_RejectsNameShorterThan2CharsAfterTrim(string? invalidName)
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var result = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest(invalidName!));

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task CreateCategoryAsync_RejectsNameLongerThan100CharsAfterTrim()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var result = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest(new string('X', 101)));

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task CreateCategoryAsync_RejectsDuplicateName_CaseInsensitiveAfterTrim()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        await CreateCategoryOrFailAsync(env, admin, "Văn học");
        await CreateCategoryOrFailAsync(env, admin, "Science");

        var dupUpperVi = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest("VĂN HỌC"));
        Assert.False(dupUpperVi.Succeeded);

        var dupTrimLowerVi = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest("  văn học "));
        Assert.False(dupTrimLowerVi.Succeeded);

        var dupAscii = await env.CategoryService.CreateCategoryAsync(
            admin,
            new CreateCategoryRequest("  SCIENCE  "));
        Assert.False(dupAscii.Succeeded);
    }

    [Fact]
    public async Task UpdateCategoryAsync_AdminUpdatesNameDescriptionIsActive_AndPersists()
    {
        using var db = new TempDatabaseScope();
        int categoryId;

        await using (var env = db.CreateEnvironment())
        {
            await env.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(env);
            var created = await CreateCategoryOrFailAsync(env, admin, "Lịch sử", "Sách sử");
            categoryId = created.Id;

            var updated = await env.CategoryService.UpdateCategoryAsync(
                admin,
                new UpdateCategoryRequest(categoryId, "  Lịch sử Việt Nam  ", "   ", IsActive: false));

            Assert.True(updated.Succeeded, updated.ErrorMessage);
            Assert.NotNull(updated.Data);
            Assert.Equal(categoryId, updated.Data!.Id);
            Assert.Equal("Lịch sử Việt Nam", updated.Data.Name);
            Assert.Null(updated.Data.Description);
            Assert.False(updated.Data.IsActive);
        }

        await using (var reopened = db.CreateEnvironment())
        {
            await reopened.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(reopened);

            var all = await reopened.CategoryService.GetCategoriesAsync(admin, includeInactive: true);
            Assert.True(all.Succeeded, all.ErrorMessage);
            var persisted = Assert.Single(all.Data!);
            Assert.Equal(categoryId, persisted.Id);
            Assert.Equal("Lịch sử Việt Nam", persisted.Name);
            Assert.Null(persisted.Description);
            Assert.False(persisted.IsActive);
        }
    }

    [Fact]
    public async Task UpdateCategoryAsync_AllowsKeepingOwnNameWithDifferentCasing()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var created = await CreateCategoryOrFailAsync(env, admin, "Văn học", "Mô tả cũ");

        var updated = await env.CategoryService.UpdateCategoryAsync(
            admin,
            new UpdateCategoryRequest(created.Id, "  VĂN HỌC  ", "  Mô tả mới  ", IsActive: true));

        Assert.True(updated.Succeeded, updated.ErrorMessage);
        Assert.NotNull(updated.Data);
        Assert.Equal("VĂN HỌC", updated.Data!.Name);
        Assert.Equal("Mô tả mới", updated.Data.Description);
        Assert.True(updated.Data.IsActive);
    }

    [Fact]
    public async Task UpdateCategoryAsync_RejectsDuplicateNameOfAnotherCategory_CaseInsensitive()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        await CreateCategoryOrFailAsync(env, admin, "Văn học");
        var second = await CreateCategoryOrFailAsync(env, admin, "Kinh tế");

        var conflict = await env.CategoryService.UpdateCategoryAsync(
            admin,
            new UpdateCategoryRequest(second.Id, "  văn học  ", null, IsActive: true));

        Assert.False(conflict.Succeeded);
        Assert.Null(conflict.Data);
    }

    [Fact]
    public async Task UpdateCategoryAsync_RejectsNullActorAndCashier()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Thiếu nhi");

        var nullActorResult = await env.CategoryService.UpdateCategoryAsync(
            null,
            new UpdateCategoryRequest(category.Id, "Thiếu nhi mới"));
        Assert.False(nullActorResult.Succeeded);

        var cashierResult = await env.CategoryService.UpdateCategoryAsync(
            cashier,
            new UpdateCategoryRequest(category.Id, "Thiếu nhi mới"));
        Assert.False(cashierResult.Succeeded);
    }

    [Fact]
    public async Task UpdateCategoryAsync_RejectsNullRequestInvalidIdNotFoundAndInvalidName()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Ngoại ngữ");

        Assert.False((await env.CategoryService.UpdateCategoryAsync(admin, null!)).Succeeded);
        Assert.False((await env.CategoryService.UpdateCategoryAsync(admin, new UpdateCategoryRequest(0, "Valid"))).Succeeded);
        Assert.False((await env.CategoryService.UpdateCategoryAsync(admin, new UpdateCategoryRequest(-5, "Valid"))).Succeeded);
        Assert.False((await env.CategoryService.UpdateCategoryAsync(admin, new UpdateCategoryRequest(9999, "Valid"))).Succeeded);
        Assert.False((await env.CategoryService.UpdateCategoryAsync(admin, new UpdateCategoryRequest(category.Id, "A"))).Succeeded);
        Assert.False((await env.CategoryService.UpdateCategoryAsync(admin, new UpdateCategoryRequest(category.Id, new string('Z', 101)))).Succeeded);
    }

    [Fact]
    public async Task GetCategoriesAsync_AllowsAdminAndCashier_RejectsNullActor()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        await CreateCategoryOrFailAsync(env, admin, "Công nghệ");

        var nullResult = await env.CategoryService.GetCategoriesAsync(null);
        Assert.False(nullResult.Succeeded);

        var adminResult = await env.CategoryService.GetCategoriesAsync(admin);
        Assert.True(adminResult.Succeeded, adminResult.ErrorMessage);
        Assert.Single(adminResult.Data!);

        var cashierResult = await env.CategoryService.GetCategoriesAsync(cashier);
        Assert.True(cashierResult.Succeeded, cashierResult.ErrorMessage);
        Assert.Single(cashierResult.Data!);
    }

    [Fact]
    public async Task GetCategoriesAsync_FiltersInactiveAndSortsByNameCaseInsensitive()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);

        await CreateCategoryOrFailAsync(env, admin, "charlie");
        await CreateCategoryOrFailAsync(env, admin, "Alpha");
        var inactive = await CreateCategoryOrFailAsync(env, admin, "bravo");

        var deactivate = await env.CategoryService.UpdateCategoryAsync(
            admin,
            new UpdateCategoryRequest(inactive.Id, inactive.Name, inactive.Description, IsActive: false));
        Assert.True(deactivate.Succeeded, deactivate.ErrorMessage);

        var activeOnly = await env.CategoryService.GetCategoriesAsync(cashier);
        Assert.True(activeOnly.Succeeded, activeOnly.ErrorMessage);
        Assert.Equal(new[] { "Alpha", "charlie" }, activeOnly.Data!.Select(c => c.Name).ToArray());

        var includeInactive = await env.CategoryService.GetCategoriesAsync(cashier, includeInactive: true);
        Assert.True(includeInactive.Succeeded, includeInactive.ErrorMessage);
        Assert.Equal(new[] { "Alpha", "bravo", "charlie" }, includeInactive.Data!.Select(c => c.Name).ToArray());
    }

    #endregion

    #region AC-03: Book Write Operations (IBookService)

    [Fact]
    public async Task CreateBookAsync_AdminCreatesValidBook_TrimsPopulatesFieldsAndPersists()
    {
        using var db = new TempDatabaseScope();
        int bookId;
        int categoryId;

        await using (var env = db.CreateEnvironment())
        {
            await env.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(env);
            var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");
            categoryId = category.Id;

            var result = await env.BookService.CreateBookAsync(
                admin,
                new CreateBookRequest(
                    Isbn: "  978-604-1-12345  ",
                    Title: "  Cho Tôi Xin Một Vé Đi Tuổi Thơ  ",
                    Author: "  Nguyễn Nhật Ánh  ",
                    CategoryId: categoryId,
                    UnitPrice: 85000m,
                    InitialStock: 20,
                    LowStockThreshold: 5,
                    Publisher: "  NXB Trẻ  "));

            Assert.True(result.Succeeded, result.ErrorMessage);
            Assert.NotNull(result.Data);
            var book = result.Data!;
            Assert.True(book.Id > 0);
            Assert.Equal("978-604-1-12345", book.Isbn);
            Assert.Equal("Cho Tôi Xin Một Vé Đi Tuổi Thơ", book.Title);
            Assert.Equal("Nguyễn Nhật Ánh", book.Author);
            Assert.Equal("NXB Trẻ", book.Publisher);
            Assert.Equal(categoryId, book.CategoryId);
            Assert.Equal("Văn học", book.CategoryName);
            Assert.Equal(85000m, book.UnitPrice);
            Assert.Equal(20, book.StockQuantity);
            Assert.Equal(5, book.LowStockThreshold);
            Assert.False(book.IsLowStock);
            Assert.True(book.IsActive);

            bookId = book.Id;
        }

        await using (var reopened = db.CreateEnvironment())
        {
            await reopened.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(reopened);

            var fetched = await reopened.BookService.GetBookByIdAsync(admin, bookId);
            Assert.True(fetched.Succeeded, fetched.ErrorMessage);
            Assert.NotNull(fetched.Data);
            Assert.Equal("978-604-1-12345", fetched.Data!.Isbn);
            Assert.Equal("Cho Tôi Xin Một Vé Đi Tuổi Thơ", fetched.Data.Title);
            Assert.Equal("Nguyễn Nhật Ánh", fetched.Data.Author);
            Assert.Equal("NXB Trẻ", fetched.Data.Publisher);
            Assert.Equal(categoryId, fetched.Data.CategoryId);
            Assert.Equal("Văn học", fetched.Data.CategoryName);
            Assert.Equal(85000m, fetched.Data.UnitPrice);
            Assert.Equal(20, fetched.Data.StockQuantity);
            Assert.Equal(5, fetched.Data.LowStockThreshold);
            Assert.False(fetched.Data.IsLowStock);
            Assert.True(fetched.Data.IsActive);
        }
    }

    [Fact]
    public async Task CreateBookAsync_SupportsBoundaryFieldLengthsZeroStockAndNullPublisher()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Kỹ thuật");

        var minBook = await CreateBookOrFailAsync(
            env,
            admin,
            new CreateBookRequest(
                Isbn: "  123  ",
                Title: " A ",
                Author: " B ",
                CategoryId: category.Id,
                UnitPrice: 0.01m,
                InitialStock: 0,
                LowStockThreshold: 0,
                Publisher: "   "));

        Assert.Equal("123", minBook.Isbn);
        Assert.Equal("A", minBook.Title);
        Assert.Equal("B", minBook.Author);
        Assert.Null(minBook.Publisher);
        Assert.Equal(0, minBook.StockQuantity);
        Assert.Equal(0, minBook.LowStockThreshold);
        Assert.True(minBook.IsLowStock);

        var maxIsbn = new string('9', 32);
        var maxTitle = new string('T', 200);
        var maxAuthor = new string('A', 150);

        var maxBook = await CreateBookOrFailAsync(
            env,
            admin,
            new CreateBookRequest(
                Isbn: maxIsbn,
                Title: maxTitle,
                Author: maxAuthor,
                CategoryId: category.Id,
                UnitPrice: 500000m,
                InitialStock: 100,
                LowStockThreshold: 10,
                Publisher: null));

        Assert.Equal(maxIsbn, maxBook.Isbn);
        Assert.Equal(maxTitle, maxBook.Title);
        Assert.Equal(maxAuthor, maxBook.Author);
        Assert.Null(maxBook.Publisher);
        Assert.False(maxBook.IsLowStock);
    }

    [Theory]
    [InlineData(5, 5, true)]
    [InlineData(6, 5, false)]
    [InlineData(0, 5, true)]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, false)]
    public async Task CreateBookAsync_ComputesIsLowStockAtBoundary(
        int initialStock,
        int lowStockThreshold,
        bool expectedIsLowStock)
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Khoa học");

        var book = await CreateBookOrFailAsync(
            env,
            admin,
            new CreateBookRequest(
                Isbn: $"ISBN-{initialStock}-{lowStockThreshold}",
                Title: "Sách mẫu",
                Author: "Tác giả mẫu",
                CategoryId: category.Id,
                UnitPrice: 50000m,
                InitialStock: initialStock,
                LowStockThreshold: lowStockThreshold));

        Assert.Equal(initialStock, book.StockQuantity);
        Assert.Equal(lowStockThreshold, book.LowStockThreshold);
        Assert.Equal(expectedIsLowStock, book.IsLowStock);
    }

    [Fact]
    public async Task CreateBookAsync_RejectsNullActorAndCashier()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        var request = new CreateBookRequest("ISBN-001", "Dế Mèn", "Tô Hoài", category.Id, 60000m, 10);

        Assert.False((await env.BookService.CreateBookAsync(null, request)).Succeeded);
        Assert.False((await env.BookService.CreateBookAsync(cashier, request)).Succeeded);
    }

    [Fact]
    public async Task CreateBookAsync_RejectsNullRequest()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var result = await env.BookService.CreateBookAsync(admin, null!);

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AB")]
    [InlineData("  AB  ")]
    [InlineData("978 604")]
    [InlineData("  978 604  ")]
    [InlineData("ISBN\t001")]
    public async Task CreateBookAsync_RejectsInvalidIsbn(string? invalidIsbn)
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        var result = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest(invalidIsbn!, "Tên sách", "Tác giả", category.Id, 50000m, 5));

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task CreateBookAsync_RejectsIsbnLongerThan32Chars()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        var result = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest(new string('1', 33), "Tên sách", "Tác giả", category.Id, 50000m, 5));

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task CreateBookAsync_RejectsDuplicateIsbn_CaseInsensitiveAfterTrim()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        await CreateBookOrFailAsync(
            env,
            admin,
            new CreateBookRequest("978-604-1", "Sách 1", "Tác giả 1", category.Id, 50000m, 10));
        await CreateBookOrFailAsync(
            env,
            admin,
            new CreateBookRequest("isbn-abc", "Sách 2", "Tác giả 2", category.Id, 60000m, 10));

        var exactDup = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("978-604-1", "Sách trùng 1", "Tác giả", category.Id, 50000m, 5));
        Assert.False(exactDup.Succeeded);

        var caseTrimDup = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("  ISBN-ABC  ", "Sách trùng 2", "Tác giả", category.Id, 50000m, 5));
        Assert.False(caseTrimDup.Succeeded);
    }

    [Fact]
    public async Task CreateBookAsync_RejectsInvalidTitleOrAuthor()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-001", "", "Tác giả", category.Id, 50000m, 5))).Succeeded);
        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-002", "   ", "Tác giả", category.Id, 50000m, 5))).Succeeded);
        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-003", new string('T', 201), "Tác giả", category.Id, 50000m, 5))).Succeeded);

        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-004", "Tên sách", "", category.Id, 50000m, 5))).Succeeded);
        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-005", "Tên sách", "   ", category.Id, 50000m, 5))).Succeeded);
        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-006", "Tên sách", new string('A', 151), category.Id, 50000m, 5))).Succeeded);
    }

    [Theory]
    [InlineData(0, 10, 5)]
    [InlineData(-1000, 10, 5)]
    [InlineData(50000, -1, 5)]
    [InlineData(50000, 10, -1)]
    public async Task CreateBookAsync_RejectsInvalidPriceStockOrThreshold(
        decimal unitPrice,
        int initialStock,
        int lowStockThreshold)
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        var result = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest("ISBN-VAL", "Tên sách", "Tác giả", category.Id, unitPrice, initialStock, lowStockThreshold));

        Assert.False(result.Succeeded);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task CreateBookAsync_RejectsMissingOrInactiveCategory()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var inactiveCategory = await CreateCategoryOrFailAsync(env, admin, "Thể loại đã khóa");
        var deactivate = await env.CategoryService.UpdateCategoryAsync(
            admin,
            new UpdateCategoryRequest(inactiveCategory.Id, inactiveCategory.Name, null, IsActive: false));
        Assert.True(deactivate.Succeeded, deactivate.ErrorMessage);

        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-C0", "Tên", "TG", 0, 50000m, 5))).Succeeded);
        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-C99", "Tên", "TG", 9999, 50000m, 5))).Succeeded);
        Assert.False((await env.BookService.CreateBookAsync(
            admin, new CreateBookRequest("ISBN-CIN", "Tên", "TG", inactiveCategory.Id, 50000m, 5))).Succeeded);
    }

    [Fact]
    public async Task UpdateBookAsync_PreservesStockQuantity_RecomputesIsLowStock_AndPersists()
    {
        using var db = new TempDatabaseScope();
        int bookId;
        int secondCategoryId;

        await using (var env = db.CreateEnvironment())
        {
            await env.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(env);
            var cat1 = await CreateCategoryOrFailAsync(env, admin, "Văn học");
            var cat2 = await CreateCategoryOrFailAsync(env, admin, "Kinh tế");
            secondCategoryId = cat2.Id;

            var created = await CreateBookOrFailAsync(
                env,
                admin,
                new CreateBookRequest("ISBN-100", "Sách gốc", "Tác giả gốc", cat1.Id, 90000m, InitialStock: 12, LowStockThreshold: 5, Publisher: "NXB A"));
            Assert.Equal(12, created.StockQuantity);
            Assert.False(created.IsLowStock);
            bookId = created.Id;

            var raisedThreshold = await env.BookService.UpdateBookAsync(
                admin,
                new UpdateBookRequest(
                    Id: bookId,
                    Isbn: "  ISBN-100-NEW  ",
                    Title: "  Sách cập nhật  ",
                    Author: "  Tác giả mới  ",
                    CategoryId: secondCategoryId,
                    UnitPrice: 125000m,
                    LowStockThreshold: 15,
                    IsActive: true,
                    Publisher: "   "));

            Assert.True(raisedThreshold.Succeeded, raisedThreshold.ErrorMessage);
            Assert.NotNull(raisedThreshold.Data);
            Assert.Equal("ISBN-100-NEW", raisedThreshold.Data!.Isbn);
            Assert.Equal("Sách cập nhật", raisedThreshold.Data.Title);
            Assert.Equal("Tác giả mới", raisedThreshold.Data.Author);
            Assert.Null(raisedThreshold.Data.Publisher);
            Assert.Equal(secondCategoryId, raisedThreshold.Data.CategoryId);
            Assert.Equal("Kinh tế", raisedThreshold.Data.CategoryName);
            Assert.Equal(125000m, raisedThreshold.Data.UnitPrice);
            Assert.Equal(12, raisedThreshold.Data.StockQuantity);
            Assert.Equal(15, raisedThreshold.Data.LowStockThreshold);
            Assert.True(raisedThreshold.Data.IsLowStock);

            var loweredThreshold = await env.BookService.UpdateBookAsync(
                admin,
                new UpdateBookRequest(
                    Id: bookId,
                    Isbn: "ISBN-100-NEW",
                    Title: "Sách cập nhật",
                    Author: "Tác giả mới",
                    CategoryId: secondCategoryId,
                    UnitPrice: 125000m,
                    LowStockThreshold: 11,
                    IsActive: true,
                    Publisher: "NXB B"));

            Assert.True(loweredThreshold.Succeeded, loweredThreshold.ErrorMessage);
            Assert.Equal(12, loweredThreshold.Data!.StockQuantity);
            Assert.False(loweredThreshold.Data.IsLowStock);
            Assert.Equal("NXB B", loweredThreshold.Data.Publisher);
        }

        await using (var reopened = db.CreateEnvironment())
        {
            await reopened.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(reopened);

            var fetched = await reopened.BookService.GetBookByIdAsync(admin, bookId);
            Assert.True(fetched.Succeeded, fetched.ErrorMessage);
            Assert.Equal(12, fetched.Data!.StockQuantity);
            Assert.Equal(11, fetched.Data.LowStockThreshold);
            Assert.False(fetched.Data.IsLowStock);
            Assert.Equal(secondCategoryId, fetched.Data.CategoryId);
            Assert.Equal("Kinh tế", fetched.Data.CategoryName);
            Assert.Equal("NXB B", fetched.Data.Publisher);
        }
    }

    [Fact]
    public async Task UpdateBookAsync_AllowsKeepingOwnIsbnWithDifferentCasing_RejectsOtherBookIsbn()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Lập trình");

        var book1 = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("isbn-001", "Clean Code", "Robert Martin", category.Id, 200000m, 10));
        var book2 = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("isbn-002", "Refactoring", "Martin Fowler", category.Id, 220000m, 8));

        var ownCaseChange = await env.BookService.UpdateBookAsync(
            admin,
            new UpdateBookRequest(book1.Id, "  ISBN-001  ", book1.Title, book1.Author, category.Id, 210000m, 5, true));
        Assert.True(ownCaseChange.Succeeded, ownCaseChange.ErrorMessage);
        Assert.Equal("ISBN-001", ownCaseChange.Data!.Isbn);

        var duplicateOther = await env.BookService.UpdateBookAsync(
            admin,
            new UpdateBookRequest(book2.Id, "  isbn-001  ", book2.Title, book2.Author, category.Id, 220000m, 5, true));
        Assert.False(duplicateOther.Succeeded);
    }

    [Fact]
    public async Task UpdateBookAsync_AllowsKeepingCurrentInactiveCategory_RejectsSwitchingToInactiveOrMissingCategory()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var originalCat = await CreateCategoryOrFailAsync(env, admin, "Thể loại cũ");
        var otherInactiveCat = await CreateCategoryOrFailAsync(env, admin, "Thể loại khóa khác");

        var book = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-CAT", "Sách A", "Tác giả A", originalCat.Id, 75000m, 9));

        Assert.True((await env.CategoryService.UpdateCategoryAsync(
            admin, new UpdateCategoryRequest(originalCat.Id, originalCat.Name, null, IsActive: false))).Succeeded);
        Assert.True((await env.CategoryService.UpdateCategoryAsync(
            admin, new UpdateCategoryRequest(otherInactiveCat.Id, otherInactiveCat.Name, null, IsActive: false))).Succeeded);

        var keepCurrentCategory = await env.BookService.UpdateBookAsync(
            admin,
            new UpdateBookRequest(book.Id, book.Isbn, "Sách A sửa giá", book.Author, originalCat.Id, 80000m, 5, true));
        Assert.True(keepCurrentCategory.Succeeded, keepCurrentCategory.ErrorMessage);
        Assert.Equal(originalCat.Id, keepCurrentCategory.Data!.CategoryId);
        Assert.Equal(80000m, keepCurrentCategory.Data.UnitPrice);

        var switchToInactive = await env.BookService.UpdateBookAsync(
            admin,
            new UpdateBookRequest(book.Id, book.Isbn, "Sách A", book.Author, otherInactiveCat.Id, 80000m, 5, true));
        Assert.False(switchToInactive.Succeeded);

        var switchToMissing = await env.BookService.UpdateBookAsync(
            admin,
            new UpdateBookRequest(book.Id, book.Isbn, "Sách A", book.Author, 9999, 80000m, 5, true));
        Assert.False(switchToMissing.Succeeded);
    }

    [Fact]
    public async Task UpdateBookAsync_RejectsUnauthorizedInvalidRequestAndInvalidFields()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Kỹ năng");
        var book = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-UPD", "Đắc Nhân Tâm", "Dale Carnegie", category.Id, 95000m, 15));

        var validUpdate = new UpdateBookRequest(book.Id, book.Isbn, "Tên mới", book.Author, category.Id, 99000m, 5, true);

        Assert.False((await env.BookService.UpdateBookAsync(null, validUpdate)).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(cashier, validUpdate)).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, null!)).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Id = 0 })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Id = -1 })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Id = 9999 })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Isbn = "A B C" })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Isbn = "12" })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Isbn = new string('1', 33) })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Title = "   " })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Title = new string('T', 201) })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Author = "   " })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { Author = new string('A', 151) })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { UnitPrice = 0m })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { UnitPrice = -10m })).Succeeded);
        Assert.False((await env.BookService.UpdateBookAsync(admin, validUpdate with { LowStockThreshold = -1 })).Succeeded);
    }

    [Fact]
    public async Task SetBookActiveAsync_AdminTogglesActiveStateAndPersists()
    {
        using var db = new TempDatabaseScope();
        int bookId;

        await using (var env = db.CreateEnvironment())
        {
            await env.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(env);
            var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");
            var book = await CreateBookOrFailAsync(
                env, admin, new CreateBookRequest("ISBN-ACT", "Sách hoạt động", "Tác giả", category.Id, 70000m, 5));
            bookId = book.Id;

            var disable = await env.BookService.SetBookActiveAsync(admin, bookId, false);
            Assert.True(disable.Succeeded, disable.ErrorMessage);

            var afterDisable = await env.BookService.GetBookByIdAsync(admin, bookId);
            Assert.True(afterDisable.Succeeded, afterDisable.ErrorMessage);
            Assert.False(afterDisable.Data!.IsActive);
        }

        await using (var reopened = db.CreateEnvironment())
        {
            await reopened.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(reopened);

            var stillDisabled = await reopened.BookService.GetBookByIdAsync(admin, bookId);
            Assert.True(stillDisabled.Succeeded, stillDisabled.ErrorMessage);
            Assert.False(stillDisabled.Data!.IsActive);

            var enable = await reopened.BookService.SetBookActiveAsync(admin, bookId, true);
            Assert.True(enable.Succeeded, enable.ErrorMessage);

            var afterEnable = await reopened.BookService.GetBookByIdAsync(admin, bookId);
            Assert.True(afterEnable.Succeeded, afterEnable.ErrorMessage);
            Assert.True(afterEnable.Data!.IsActive);
        }
    }

    [Fact]
    public async Task SetBookActiveAsync_RejectsNullActorCashierAndInvalidOrMissingBookId()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");
        var book = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-TOG", "Sách", "Tác giả", category.Id, 50000m, 5));

        Assert.False((await env.BookService.SetBookActiveAsync(null, book.Id, false)).Succeeded);
        Assert.False((await env.BookService.SetBookActiveAsync(cashier, book.Id, false)).Succeeded);
        Assert.False((await env.BookService.SetBookActiveAsync(admin, 0, false)).Succeeded);
        Assert.False((await env.BookService.SetBookActiveAsync(admin, -1, false)).Succeeded);
        Assert.False((await env.BookService.SetBookActiveAsync(admin, 9999, false)).Succeeded);
    }

    #endregion

    #region AC-04: Book Read & Quick Counter Search (IBookService)

    [Fact]
    public async Task ReadOperations_RejectNullActor()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");
        var book = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-READ", "Sách đọc", "Tác giả", category.Id, 50000m, 5));

        Assert.False((await env.BookService.GetBookByIdAsync(null, book.Id)).Succeeded);
        Assert.False((await env.BookService.GetBookByIsbnAsync(null, book.Isbn)).Succeeded);
        Assert.False((await env.BookService.SearchBooksAsync(null)).Succeeded);
    }

    [Fact]
    public async Task GetBookByIdAsync_ReturnsBookForAdminAndCashier_FailsWhenNotFoundOrInvalid()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Thiếu nhi");
        var book = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-ID1", "Kính Vạn Hoa", "Nguyễn Nhật Ánh", category.Id, 88000m, InitialStock: 3, LowStockThreshold: 5));

        var adminFetch = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(adminFetch.Succeeded, adminFetch.ErrorMessage);
        Assert.Equal("Thiếu nhi", adminFetch.Data!.CategoryName);
        Assert.True(adminFetch.Data.IsLowStock);

        var cashierFetch = await env.BookService.GetBookByIdAsync(cashier, book.Id);
        Assert.True(cashierFetch.Succeeded, cashierFetch.ErrorMessage);
        Assert.Equal(book.Isbn, cashierFetch.Data!.Isbn);
        Assert.Equal("Thiếu nhi", cashierFetch.Data.CategoryName);
        Assert.True(cashierFetch.Data.IsLowStock);

        Assert.False((await env.BookService.GetBookByIdAsync(cashier, 0)).Succeeded);
        Assert.False((await env.BookService.GetBookByIdAsync(cashier, -1)).Succeeded);
        Assert.False((await env.BookService.GetBookByIdAsync(cashier, 9999)).Succeeded);
    }

    [Fact]
    public async Task GetBookByIsbnAsync_MatchesTrimmedCaseInsensitive_ForAdminAndCashier_FailsWhenInvalidOrMissing()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Kinh tế");
        var book = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("978-604-ABC", "Nhà Giả Kim", "Paulo Coelho", category.Id, 79000m, 10));

        var byCashier = await env.BookService.GetBookByIsbnAsync(cashier, "  978-604-abc  ");
        Assert.True(byCashier.Succeeded, byCashier.ErrorMessage);
        Assert.Equal(book.Id, byCashier.Data!.Id);
        Assert.Equal("Kinh tế", byCashier.Data.CategoryName);

        var byAdmin = await env.BookService.GetBookByIsbnAsync(admin, "978-604-ABC");
        Assert.True(byAdmin.Succeeded, byAdmin.ErrorMessage);
        Assert.Equal(book.Id, byAdmin.Data!.Id);

        Assert.False((await env.BookService.GetBookByIsbnAsync(cashier, null!)).Succeeded);
        Assert.False((await env.BookService.GetBookByIsbnAsync(cashier, "")).Succeeded);
        Assert.False((await env.BookService.GetBookByIsbnAsync(cashier, "   ")).Succeeded);
        Assert.False((await env.BookService.GetBookByIsbnAsync(cashier, "UNKNOWN-ISBN")).Succeeded);
    }

    [Fact]
    public async Task SearchBooksAsync_HidesInactiveByDefault_AndShowsWhenIncludeInactiveIsTrue()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        var activeBook = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-A1", "Alpha Book", "Author A", category.Id, 50000m, 10));
        var inactiveBook = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-B1", "Beta Book", "Author B", category.Id, 60000m, 10));

        var deactivate = await env.BookService.SetBookActiveAsync(admin, inactiveBook.Id, false);
        Assert.True(deactivate.Succeeded, deactivate.ErrorMessage);

        var defaultSearch = await env.BookService.SearchBooksAsync(cashier);
        Assert.True(defaultSearch.Succeeded, defaultSearch.ErrorMessage);
        var singleActive = Assert.Single(defaultSearch.Data!);
        Assert.Equal(activeBook.Id, singleActive.Id);

        var includeInactiveSearch = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(IncludeInactive: true));
        Assert.True(includeInactiveSearch.Succeeded, includeInactiveSearch.ErrorMessage);
        Assert.Equal(2, includeInactiveSearch.Data!.Count);
        Assert.Contains(includeInactiveSearch.Data, b => b.Id == activeBook.Id && b.IsActive);
        Assert.Contains(includeInactiveSearch.Data, b => b.Id == inactiveBook.Id && !b.IsActive);
    }

    [Fact]
    public async Task SearchBooksAsync_FiltersByKeywordAcrossIsbnTitleAndAuthor_CaseInsensitive()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "Văn học");

        var b1 = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("978-604-001", "Mat Biec", "Nguyen Nhat Anh", category.Id, 110000m, 10));
        var b2 = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("978-604-002", "Clean Architecture", "Robert Martin", category.Id, 250000m, 8));
        var b3 = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-XYZ-99", "Domain Driven Design", "Eric Evans", category.Id, 300000m, 4));

        var byAuthor = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(Keyword: "  nguyen nhat anh  "));
        Assert.True(byAuthor.Succeeded, byAuthor.ErrorMessage);
        Assert.Equal(b1.Id, Assert.Single(byAuthor.Data!).Id);

        var byTitle = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(Keyword: "ARCHITECTURE"));
        Assert.True(byTitle.Succeeded, byTitle.ErrorMessage);
        Assert.Equal(b2.Id, Assert.Single(byTitle.Data!).Id);

        var byIsbn = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(Keyword: "xyz-99"));
        Assert.True(byIsbn.Succeeded, byIsbn.ErrorMessage);
        Assert.Equal(b3.Id, Assert.Single(byIsbn.Data!).Id);

        var whitespaceKeyword = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(Keyword: "   "));
        Assert.True(whitespaceKeyword.Succeeded, whitespaceKeyword.ErrorMessage);
        Assert.Equal(3, whitespaceKeyword.Data!.Count);

        var noMatch = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(Keyword: "khong-ton-tai-999"));
        Assert.True(noMatch.Succeeded, noMatch.ErrorMessage);
        Assert.Empty(noMatch.Data!);
    }

    [Fact]
    public async Task SearchBooksAsync_FiltersByCategoryIdLowStockOnlyAndCombinedCriteria()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);

        var catTech = await CreateCategoryOrFailAsync(env, admin, "Tech");
        var catNovel = await CreateCategoryOrFailAsync(env, admin, "Novel");

        var techLowActive = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-T1", "C# In Depth", "Jon Skeet", catTech.Id, 200000m, InitialStock: 5, LowStockThreshold: 5));
        var techNormalActive = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-T2", "C# Cookbook", "Joe Mayo", catTech.Id, 180000m, InitialStock: 6, LowStockThreshold: 5));
        var techLowInactive = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-T3", "C# Legacy", "Old Author", catTech.Id, 150000m, InitialStock: 2, LowStockThreshold: 5));
        var novelLowActive = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-N1", "C# Story", "Fiction Writer", catNovel.Id, 90000m, InitialStock: 1, LowStockThreshold: 5));

        Assert.True((await env.BookService.SetBookActiveAsync(admin, techLowInactive.Id, false)).Succeeded);

        var byCategory = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(CategoryId: catTech.Id));
        Assert.True(byCategory.Succeeded, byCategory.ErrorMessage);
        Assert.Equal(new[] { techNormalActive.Id, techLowActive.Id }, byCategory.Data!.Select(b => b.Id).ToArray());

        var lowStockOnly = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(LowStockOnly: true));
        Assert.True(lowStockOnly.Succeeded, lowStockOnly.ErrorMessage);
        Assert.Equal(new[] { techLowActive.Id, novelLowActive.Id }, lowStockOnly.Data!.Select(b => b.Id).ToArray());

        var combinedActive = await env.BookService.SearchBooksAsync(
            cashier,
            new BookSearchFilter(Keyword: "c#", CategoryId: catTech.Id, IncludeInactive: false, LowStockOnly: true));
        Assert.True(combinedActive.Succeeded, combinedActive.ErrorMessage);
        Assert.Equal(techLowActive.Id, Assert.Single(combinedActive.Data!).Id);

        var combinedWithInactive = await env.BookService.SearchBooksAsync(
            admin,
            new BookSearchFilter(Keyword: "c#", CategoryId: catTech.Id, IncludeInactive: true, LowStockOnly: true));
        Assert.True(combinedWithInactive.Succeeded, combinedWithInactive.ErrorMessage);
        Assert.Equal(new[] { techLowActive.Id, techLowInactive.Id }, combinedWithInactive.Data!.Select(b => b.Id).ToArray());
    }

    [Fact]
    public async Task SearchBooksAsync_SortsByTitleAscendingCaseInsensitive_ThenByIdAscending()
    {
        using var db = new TempDatabaseScope();
        await using var env = db.CreateEnvironment();
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin);
        var category = await CreateCategoryOrFailAsync(env, admin, "General");

        var zeta = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-S1", "zeta", "Author 1", category.Id, 50000m, 10));
        var alphaFirst = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-S2", "Alpha", "Author 2", category.Id, 50000m, 10));
        var beta = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-S3", "beta", "Author 3", category.Id, 50000m, 10));
        var alphaSecond = await CreateBookOrFailAsync(
            env, admin, new CreateBookRequest("ISBN-S4", "alpha", "Author 4", category.Id, 50000m, 10));

        var result = await env.BookService.SearchBooksAsync(cashier);
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(
            new[] { alphaFirst.Id, alphaSecond.Id, beta.Id, zeta.Id },
            result.Data!.Select(b => b.Id).ToArray());
    }

    #endregion
}
