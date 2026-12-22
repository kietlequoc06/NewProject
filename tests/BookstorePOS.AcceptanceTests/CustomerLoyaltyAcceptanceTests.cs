using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Customers;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;
using Microsoft.Data.Sqlite;

namespace BookstorePOS.AcceptanceTests;

public sealed class CustomerLoyaltyAcceptanceTests
{
    #region Factory Validation

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateForSqlite_ThrowsArgumentException_WhenConnectionStringIsNullOrWhiteSpace(string? connectionString)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() => CustomerModuleFactory.CreateForSqlite(connectionString!));
        Assert.Equal("connectionString", ex.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateForSqliteFromEnvironment_ThrowsArgumentException_WhenConnectionStringIsNullOrWhiteSpace(string? connectionString)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() => CustomerModuleFactory.CreateForSqliteFromEnvironment(connectionString!));
        Assert.Equal("connectionString", ex.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5000)]
    public void CreateForSqlite_ThrowsArgumentOutOfRangeException_WhenAiTimeoutIsZeroOrNegative(int milliseconds)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => CustomerModuleFactory.CreateForSqlite(
                "Data Source=:memory:",
                aiTimeout: TimeSpan.FromMilliseconds(milliseconds)));

        Assert.Equal("aiTimeout", ex.ParamName);
    }

    [Fact]
    public async Task CreateForSqliteFromEnvironment_InitializesAllServices_WhenConnectionStringIsValid()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqliteFromEnvironment(scope.ConnectionString);
        await env.InitializeAsync();

        Assert.NotNull(env.AuthService);
        Assert.NotNull(env.StaffService);
        Assert.NotNull(env.CategoryService);
        Assert.NotNull(env.BookService);
        Assert.NotNull(env.PosOrderService);
        Assert.NotNull(env.InventoryService);
        Assert.NotNull(env.LowStockMonitor);
        Assert.NotNull(env.AiAssistantService);
        Assert.NotNull(env.CustomerService);

        var admin = await LoginDefaultAdminAsync(env);
        var search = await env.CustomerService.SearchCustomersAsync(admin);
        Assert.True(search.Succeeded);
        Assert.Empty(search.Data!);
    }

    #endregion

    #region AC-01: Database Initialization & Schema

    [Fact]
    public async Task InitializeAsync_CreatesAllNineTables_StartsWithEmptyCustomerTables_AndIsIdempotent()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);

        await env.InitializeAsync();
        await env.InitializeAsync();

        var tableNames = await GetTableNamesAsync(scope.ConnectionString);
        string[] expectedTables =
        [
            "StaffAccounts",
            "Categories",
            "Books",
            "SaleOrders",
            "SaleOrderItems",
            "StockReceipts",
            "StockReceiptItems",
            "Customers",
            "CustomerOrderRecords"
        ];

        foreach (var table in expectedTables)
        {
            Assert.Contains(table, tableNames);
        }

        Assert.Equal(0, await GetRowCountAsync(scope.ConnectionString, "Customers"));
        Assert.Equal(0, await GetRowCountAsync(scope.ConnectionString, "CustomerOrderRecords"));

        var admin = await LoginDefaultAdminAsync(env);
        var initialCustomers = await env.CustomerService.SearchCustomersAsync(
            admin,
            new CustomerSearchFilter(IncludeInactive: true));
        Assert.True(initialCustomers.Succeeded);
        Assert.Empty(initialCustomers.Data!);

        var created = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Nguyen Van A", "0901234567"));
        Assert.True(created.Succeeded);

        // Calling InitializeAsync again must remain idempotent and preserve existing data.
        await env.InitializeAsync();

        var afterReInit = await env.CustomerService.GetCustomerByIdAsync(admin, created.Data!.Id);
        Assert.True(afterReInit.Succeeded);
        Assert.Equal("Nguyen Van A", afterReInit.Data!.FullName);
    }

    #endregion

    #region AC-02: Customer Management, Phone Normalization & Authorization

    [Fact]
    public async Task CreateCustomerAsync_AllowsAdminAndCashier_InitializesZeroPointsAndPersistsToSqlite()
    {
        await using var scope = new TempDbScope();
        int adminCustomerId;
        int cashierCustomerId;

        await using (var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString))
        {
            await env.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(env);
            var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier01", "Cashier@123", "Thu Ngan 01");

            var adminCreate = await env.CustomerService.CreateCustomerAsync(
                admin,
                new CreateCustomerRequest("  Nguyen Van An  ", "  0901 234 567  ", "  an.nguyen@example.com  "));

            Assert.True(adminCreate.Succeeded);
            Assert.NotNull(adminCreate.Data);
            Assert.True(adminCreate.Data!.Id > 0);
            Assert.Equal("Nguyen Van An", adminCreate.Data.FullName);
            Assert.Equal("an.nguyen@example.com", adminCreate.Data.Email);
            Assert.Equal(0, adminCreate.Data.LoyaltyPoints);
            Assert.Equal(0m, adminCreate.Data.TotalSpent);
            Assert.True(adminCreate.Data.IsActive);
            Assert.NotEqual(default, adminCreate.Data.CreatedAtUtc);
            adminCustomerId = adminCreate.Data.Id;

            var cashierCreate = await env.CustomerService.CreateCustomerAsync(
                cashier,
                new CreateCustomerRequest("Tran Thi Binh", "+84 912-345.678", "   "));

            Assert.True(cashierCreate.Succeeded);
            Assert.NotNull(cashierCreate.Data);
            Assert.True(cashierCreate.Data!.Id > 0);
            Assert.Equal("Tran Thi Binh", cashierCreate.Data.FullName);
            Assert.Null(cashierCreate.Data.Email);
            Assert.Equal(0, cashierCreate.Data.LoyaltyPoints);
            Assert.Equal(0m, cashierCreate.Data.TotalSpent);
            Assert.True(cashierCreate.Data.IsActive);
            cashierCustomerId = cashierCreate.Data.Id;
        }

        // Verify persistence across a fresh environment instance on the same SQLite database.
        await using (var reopenedEnv = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString))
        {
            await reopenedEnv.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(reopenedEnv);

            var c1 = await reopenedEnv.CustomerService.GetCustomerByIdAsync(admin, adminCustomerId);
            var c2 = await reopenedEnv.CustomerService.GetCustomerByIdAsync(admin, cashierCustomerId);

            Assert.True(c1.Succeeded);
            Assert.Equal("Nguyen Van An", c1.Data!.FullName);
            Assert.Equal("an.nguyen@example.com", c1.Data.Email);
            Assert.Equal(0, c1.Data.LoyaltyPoints);
            Assert.Equal(0m, c1.Data.TotalSpent);

            Assert.True(c2.Succeeded);
            Assert.Equal("Tran Thi Binh", c2.Data!.FullName);
            Assert.Null(c2.Data.Email);
        }
    }

    [Fact]
    public async Task CreateCustomerAsync_Fails_WhenActorIsNullOrRequestIsNull()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var nullActor = await env.CustomerService.CreateCustomerAsync(
            null,
            new CreateCustomerRequest("Nguyen Van A", "0901234567"));
        Assert.False(nullActor.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(nullActor.ErrorMessage));

        var nullRequest = await env.CustomerService.CreateCustomerAsync(admin, null!);
        Assert.False(nullRequest.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(nullRequest.ErrorMessage));
    }

    [Fact]
    public async Task CreateCustomerAsync_ValidatesFullNameLengthBoundaries()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        string[] invalidNames =
        [
            "",
            "   ",
            "A",
            "  A  ",
            new string('A', 151)
        ];

        for (var i = 0; i < invalidNames.Length; i++)
        {
            var result = await env.CustomerService.CreateCustomerAsync(
                admin,
                new CreateCustomerRequest(invalidNames[i], $"090100000{i}"));
            Assert.False(result.Succeeded);
        }

        var minValid = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("  An  ", "0901111111"));
        Assert.True(minValid.Succeeded);
        Assert.Equal("An", minValid.Data!.FullName);

        var maxName = new string('B', 150);
        var maxValid = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest(maxName, "0902222222"));
        Assert.True(maxValid.Succeeded);
        Assert.Equal(maxName, maxValid.Data!.FullName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("01234567")]
    [InlineData("+12345678")]
    [InlineData("1234567890123456")]
    [InlineData("+1234567890123456")]
    [InlineData("090abc1234")]
    [InlineData("090+1234567")]
    [InlineData("++84901234567")]
    [InlineData("0901_234_567")]
    public async Task CreateCustomerAsync_Fails_WhenPhoneNumberIsInvalid(string? invalidPhone)
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var result = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Hang", invalidPhone!));

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Theory]
    [InlineData("012345678")]
    [InlineData("+012345678")]
    [InlineData("123456789012345")]
    [InlineData("+123 456-789.012 345")]
    public async Task CreateCustomerAsync_Succeeds_AtPhoneNumberDigitLengthBoundaries(string validPhone)
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var result = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Hop Le", validPhone));

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
    }

    [Fact]
    public async Task CreateCustomerAsync_RejectsDuplicatePhoneNumberAcrossDifferentFormats()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var first = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Mot", "0901 234 567"));
        Assert.True(first.Succeeded);

        string[] duplicateFormats =
        [
            "0901-234-567",
            "0901.234.567",
            "0901234567",
            "  0901 234.567  "
        ];

        foreach (var dup in duplicateFormats)
        {
            var attempt = await env.CustomerService.CreateCustomerAsync(
                admin,
                new CreateCustomerRequest("Khach Trung", dup));
            Assert.False(attempt.Succeeded);
        }

        var intlFirst = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Quoc Te", "+84 909 111 222"));
        Assert.True(intlFirst.Succeeded);

        var intlDup = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Quoc Te 2", "+84-909.111.222"));
        Assert.False(intlDup.Succeeded);
    }

    [Fact]
    public async Task CreateCustomerAsync_ValidatesOptionalEmailFormatAndLength()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        string[] invalidEmails =
        [
            "khong-hop-le",
            "@example.com",
            "user@",
            "user name@example.com",
            "user@exam ple.com",
            new string('a', 140) + "@example.com"
        ];

        for (var i = 0; i < invalidEmails.Length; i++)
        {
            var result = await env.CustomerService.CreateCustomerAsync(
                admin,
                new CreateCustomerRequest("Khach Email Loi", $"090800000{i}", invalidEmails[i]));
            Assert.False(result.Succeeded);
        }

        var nullEmail = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Null Email", "0908111111", null));
        Assert.True(nullEmail.Succeeded);
        Assert.Null(nullEmail.Data!.Email);

        var emptyEmail = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Empty Email", "0908222222", ""));
        Assert.True(emptyEmail.Succeeded);
        Assert.Null(emptyEmail.Data!.Email);
    }

    [Fact]
    public async Task UpdateCustomerAsync_And_SetCustomerActiveAsync_RejectNullActorAndCashier()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier02", "Cashier@123", "Thu Ngan 02");

        var created = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Nguyen Van Goc", "0901234567", "goc@example.com"));
        Assert.True(created.Succeeded);
        var id = created.Data!.Id;

        var updateByNull = await env.CustomerService.UpdateCustomerAsync(
            null,
            new UpdateCustomerRequest(id, "Ten Moi", "0901234567", "moi@example.com"));
        Assert.False(updateByNull.Succeeded);

        var updateByCashier = await env.CustomerService.UpdateCustomerAsync(
            cashier,
            new UpdateCustomerRequest(id, "Ten Moi", "0901234567", "moi@example.com"));
        Assert.False(updateByCashier.Succeeded);

        var deactivateByNull = await env.CustomerService.SetCustomerActiveAsync(null, id, false);
        Assert.False(deactivateByNull.Succeeded);

        var deactivateByCashier = await env.CustomerService.SetCustomerActiveAsync(cashier, id, false);
        Assert.False(deactivateByCashier.Succeeded);

        // Verify original profile remained intact.
        var reloaded = await env.CustomerService.GetCustomerByIdAsync(admin, id);
        Assert.True(reloaded.Succeeded);
        Assert.Equal("Nguyen Van Goc", reloaded.Data!.FullName);
        Assert.Equal("goc@example.com", reloaded.Data.Email);
        Assert.True(reloaded.Data.IsActive);
    }

    [Fact]
    public async Task UpdateCustomerAsync_AllowsOwnPhoneReformatted_RejectsOtherDuplicate_AndPreservesPointsAndTotalSpent()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var customerA = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach A", "0901 234 567", "a@example.com"));
        var customerB = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach B", "0902 345 678", "b@example.com"));
        Assert.True(customerA.Succeeded);
        Assert.True(customerB.Succeeded);

        var book = await SeedBookAsync(env, admin, "ISBN-UPD-001", "Clean Code", 120_000m, 10);
        var order = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customerA.Data!.Id,
                [new SaleOrderItemRequest(book.Id, 1)],
                PaymentMethod.Cash,
                120_000m));
        Assert.True(order.Succeeded);
        Assert.Equal(12, order.Data!.RemainingLoyaltyPoints);

        // Invalid request / IDs / duplicate phone with another customer must fail.
        Assert.False((await env.CustomerService.UpdateCustomerAsync(admin, null!)).Succeeded);
        Assert.False((await env.CustomerService.UpdateCustomerAsync(admin, new UpdateCustomerRequest(0, "Valid", "0901234567"))).Succeeded);
        Assert.False((await env.CustomerService.UpdateCustomerAsync(admin, new UpdateCustomerRequest(99999, "Valid", "0901234567"))).Succeeded);
        Assert.False((await env.CustomerService.UpdateCustomerAsync(admin, new UpdateCustomerRequest(customerA.Data.Id, "A", "0901234567"))).Succeeded);
        Assert.False((await env.CustomerService.UpdateCustomerAsync(admin, new UpdateCustomerRequest(customerA.Data.Id, "Khach A", "123"))).Succeeded);
        Assert.False((await env.CustomerService.UpdateCustomerAsync(admin, new UpdateCustomerRequest(customerA.Data.Id, "Khach A", "0901234567", "bad-email"))).Succeeded);
        Assert.False((await env.CustomerService.UpdateCustomerAsync(admin, new UpdateCustomerRequest(customerA.Data.Id, "Khach A", "0902-345-678"))).Succeeded);

        // Keeping own phone with different formatting must succeed and preserve LoyaltyPoints & TotalSpent.
        var updated = await env.CustomerService.UpdateCustomerAsync(
            admin,
            new UpdateCustomerRequest(
                customerA.Data.Id,
                "  Khach A Da Cap Nhat  ",
                "0901-234.567",
                "  a.updated@example.com  ",
                IsActive: true));

        Assert.True(updated.Succeeded);
        Assert.Equal("Khach A Da Cap Nhat", updated.Data!.FullName);
        Assert.Equal("a.updated@example.com", updated.Data.Email);
        Assert.Equal(12, updated.Data.LoyaltyPoints);
        Assert.Equal(120_000m, updated.Data.TotalSpent);

        var reloaded = await env.CustomerService.GetCustomerByIdAsync(admin, customerA.Data.Id);
        Assert.True(reloaded.Succeeded);
        Assert.Equal("Khach A Da Cap Nhat", reloaded.Data!.FullName);
        Assert.Equal(12, reloaded.Data.LoyaltyPoints);
        Assert.Equal(120_000m, reloaded.Data.TotalSpent);
    }

    [Fact]
    public async Task SetCustomerActiveAsync_ValidatesId_AndTogglesStatus()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        Assert.False((await env.CustomerService.SetCustomerActiveAsync(admin, 0, false)).Succeeded);
        Assert.False((await env.CustomerService.SetCustomerActiveAsync(admin, -5, false)).Succeeded);
        Assert.False((await env.CustomerService.SetCustomerActiveAsync(admin, 99999, false)).Succeeded);

        var created = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Khoa", "0909876543"));
        Assert.True(created.Succeeded);

        var deactivated = await env.CustomerService.SetCustomerActiveAsync(admin, created.Data!.Id, false);
        Assert.True(deactivated.Succeeded);
        var afterDeactivate = await env.CustomerService.GetCustomerByIdAsync(admin, created.Data.Id);
        Assert.True(afterDeactivate.Succeeded);
        Assert.False(afterDeactivate.Data!.IsActive);

        var reactivated = await env.CustomerService.SetCustomerActiveAsync(admin, created.Data.Id, true);
        Assert.True(reactivated.Succeeded);
        var afterReactivate = await env.CustomerService.GetCustomerByIdAsync(admin, created.Data.Id);
        Assert.True(afterReactivate.Succeeded);
        Assert.True(afterReactivate.Data!.IsActive);
    }

    [Fact]
    public async Task GetCustomerByIdAndByPhone_NormalizesPhoneLookup_AndValidatesActor()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier03", "Cashier@123", "Thu Ngan 03");

        var created = await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Le Thi Tra Cuu", "0901 234 567", "tracuu@example.com"));
        Assert.True(created.Succeeded);

        Assert.False((await env.CustomerService.GetCustomerByIdAsync(null, created.Data!.Id)).Succeeded);
        Assert.False((await env.CustomerService.GetCustomerByIdAsync(cashier, 0)).Succeeded);
        Assert.False((await env.CustomerService.GetCustomerByIdAsync(cashier, 99999)).Succeeded);

        Assert.False((await env.CustomerService.GetCustomerByPhoneAsync(null, "0901234567")).Succeeded);
        Assert.False((await env.CustomerService.GetCustomerByPhoneAsync(cashier, "")).Succeeded);
        Assert.False((await env.CustomerService.GetCustomerByPhoneAsync(cashier, "0999999999")).Succeeded);

        foreach (var query in new[] { "0901-234-567", "0901.234.567", "0901234567", "  0901 234 567  " })
        {
            var found = await env.CustomerService.GetCustomerByPhoneAsync(cashier, query);
            Assert.True(found.Succeeded);
            Assert.Equal(created.Data.Id, found.Data!.Id);
            Assert.Equal("Le Thi Tra Cuu", found.Data.FullName);
        }
    }

    [Fact]
    public async Task SearchCustomersAsync_ExcludesInactiveByDefault_MatchesKeywordAcrossFields_AndSortsByNameThenId()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier04", "Cashier@123", "Thu Ngan 04");

        Assert.False((await env.CustomerService.SearchCustomersAsync(null)).Succeeded);

        var c1 = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Tran Thi Bich", "0901 111 222", "bich.tran@shop.vn"))).Data!;
        var c2 = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("an nguyen", "0902-222-333", "an1@shop.vn"))).Data!;
        var c3 = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("An Nguyen", "0903.333.444", "an2@shop.vn"))).Data!;
        var c4 = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Le Van Cuong", "0904 444 555", "cuong@shop.vn"))).Data!;

        Assert.True((await env.CustomerService.SetCustomerActiveAsync(admin, c4.Id, false)).Succeeded);

        // Default filter excludes inactive and sorts FullName ASC (case-insensitive) then Id ASC.
        var defaultSearch = await env.CustomerService.SearchCustomersAsync(cashier);
        Assert.True(defaultSearch.Succeeded);
        Assert.Equal([c2.Id, c3.Id, c1.Id], defaultSearch.Data!.Select(x => x.Id).ToArray());

        // IncludeInactive = true returns all 4 sorted properly.
        var allSearch = await env.CustomerService.SearchCustomersAsync(
            admin,
            new CustomerSearchFilter(IncludeInactive: true));
        Assert.True(allSearch.Succeeded);
        Assert.Equal([c2.Id, c3.Id, c4.Id, c1.Id], allSearch.Data!.Select(x => x.Id).ToArray());

        // Keyword on FullName (case-insensitive).
        var byName = await env.CustomerService.SearchCustomersAsync(
            cashier,
            new CustomerSearchFilter(Keyword: "BICH"));
        Assert.True(byName.Succeeded);
        Assert.Single(byName.Data!);
        Assert.Equal(c1.Id, byName.Data![0].Id);

        // Keyword on PhoneNumber (formatted).
        var byFormattedPhone = await env.CustomerService.SearchCustomersAsync(
            cashier,
            new CustomerSearchFilter(Keyword: "0901 111"));
        Assert.True(byFormattedPhone.Succeeded);
        Assert.Single(byFormattedPhone.Data!);
        Assert.Equal(c1.Id, byFormattedPhone.Data![0].Id);

        // Keyword on NormalizedPhoneNumber even when stored with spaces.
        var byNormalizedPhone = await env.CustomerService.SearchCustomersAsync(
            cashier,
            new CustomerSearchFilter(Keyword: "0901111222"));
        Assert.True(byNormalizedPhone.Succeeded);
        Assert.Single(byNormalizedPhone.Data!);
        Assert.Equal(c1.Id, byNormalizedPhone.Data![0].Id);

        // Keyword on Email (case-insensitive).
        var byEmail = await env.CustomerService.SearchCustomersAsync(
            cashier,
            new CustomerSearchFilter(Keyword: "AN2@SHOP"));
        Assert.True(byEmail.Succeeded);
        Assert.Single(byEmail.Data!);
        Assert.Equal(c3.Id, byEmail.Data![0].Id);
    }

    #endregion

    #region AC-03: Member Orders, Points Earning/Redemption, Rollback & Concurrency

    [Fact]
    public async Task CreateMemberOrderAsync_EarnsPoints_UpdatesTotalSpent_DeductsStock_AndIntegratesWithPosOrderService()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier05", "Cashier@123", "Thu Ngan 05");

        var customer = (await env.CustomerService.CreateCustomerAsync(
            cashier,
            new CreateCustomerRequest("Pham Minh Tuan", "0905123456"))).Data!;
        var book = await SeedBookAsync(env, admin, "ISBN-LOY-001", "Designing Data-Intensive Applications", 255_000m, 10);

        var result = await env.CustomerService.CreateMemberOrderAsync(
            cashier,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(book.Id, 1)],
                PaymentMethod.Cash,
                AmountPaid: 300_000m,
                DiscountPercent: 0m,
                PointsToRedeem: 0));

        Assert.True(result.Succeeded);
        var data = result.Data!;
        Assert.Equal(customer.Id, data.CustomerId);
        Assert.Equal("0905123456", data.CustomerPhone);
        Assert.Equal("Pham Minh Tuan", data.Order.CustomerName);
        Assert.Equal(255_000m, data.Order.Subtotal);
        Assert.Equal(0m, data.Order.DiscountAmount);
        Assert.Equal(255_000m, data.Order.TotalAmount);
        Assert.Equal(300_000m, data.Order.AmountPaid);
        Assert.Equal(45_000m, data.Order.ChangeAmount);
        Assert.Equal(0, data.PointsRedeemed);
        Assert.Equal(0m, data.LoyaltyDiscountAmount);
        Assert.Equal(25, data.PointsEarned);
        Assert.Equal(25, data.RemainingLoyaltyPoints);

        // Verify persisted customer points, total spent, book stock, and CustomerOrderRecords row.
        var reloadedCustomer = await env.CustomerService.GetCustomerByIdAsync(cashier, customer.Id);
        Assert.True(reloadedCustomer.Succeeded);
        Assert.Equal(25, reloadedCustomer.Data!.LoyaltyPoints);
        Assert.Equal(255_000m, reloadedCustomer.Data.TotalSpent);

        var reloadedBook = await env.BookService.GetBookByIdAsync(cashier, book.Id);
        Assert.True(reloadedBook.Succeeded);
        Assert.Equal(9, reloadedBook.Data!.StockQuantity);
        Assert.Equal(1, await GetRowCountAsync(scope.ConnectionString, "CustomerOrderRecords"));

        // Verify full interoperability with IPosOrderService.
        var byId = await env.PosOrderService.GetOrderByIdAsync(cashier, data.Order.Id);
        Assert.True(byId.Succeeded);
        Assert.Equal(data.Order.OrderCode, byId.Data!.OrderCode);
        Assert.Equal("Pham Minh Tuan", byId.Data.CustomerName);

        var byCode = await env.PosOrderService.GetOrderByCodeAsync(admin, data.Order.OrderCode);
        Assert.True(byCode.Succeeded);
        Assert.Equal(data.Order.Id, byCode.Data!.Id);

        var receipt = await env.PosOrderService.FormatReceiptTextAsync(cashier, data.Order.Id);
        Assert.True(receipt.Succeeded);
        Assert.Contains(data.Order.OrderCode, receipt.Data!);
        Assert.Contains("Pham Minh Tuan", receipt.Data!);
        Assert.Contains("Designing Data-Intensive Applications", receipt.Data!);
    }

    [Fact]
    public async Task CreateMemberOrderAsync_RedeemsPoints_AndEarnsPointsOnActualPaidTotalAmount()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier06", "Cashier@123", "Thu Ngan 06");

        var customer = (await env.CustomerService.CreateCustomerAsync(
            cashier,
            new CreateCustomerRequest("Nguyen Thi Hoa", "0906123456"))).Data!;
        var book1 = await SeedBookAsync(env, admin, "ISBN-LOY-002", "Book 255k", 255_000m, 10);
        var book2 = await SeedBookAsync(env, admin, "ISBN-LOY-003", "Book 120k", 120_000m, 10);

        // First purchase: 255,000 -> earns 25 points.
        var first = await env.CustomerService.CreateMemberOrderAsync(
            cashier,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(book1.Id, 1)],
                PaymentMethod.Cash,
                255_000m));
        Assert.True(first.Succeeded);
        Assert.Equal(25, first.Data!.RemainingLoyaltyPoints);

        // Second purchase: 120,000, redeem 20 points (-20,000), TotalAmount = 100,000 -> earns 10 points -> remaining 15.
        var second = await env.CustomerService.CreateMemberOrderAsync(
            cashier,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(book2.Id, 1)],
                PaymentMethod.Card,
                AmountPaid: 100_000m,
                DiscountPercent: 0m,
                PointsToRedeem: 20));

        Assert.True(second.Succeeded);
        var data = second.Data!;
        Assert.Equal(120_000m, data.Order.Subtotal);
        Assert.Equal(20_000m, data.LoyaltyDiscountAmount);
        Assert.Equal(20_000m, data.Order.DiscountAmount);
        Assert.Equal(100_000m, data.Order.TotalAmount);
        Assert.Equal(0m, data.Order.ChangeAmount);
        Assert.Equal(20, data.PointsRedeemed);
        Assert.Equal(10, data.PointsEarned);
        Assert.Equal(15, data.RemainingLoyaltyPoints);

        var reloaded = await env.CustomerService.GetCustomerByIdAsync(cashier, customer.Id);
        Assert.True(reloaded.Succeeded);
        Assert.Equal(15, reloaded.Data!.LoyaltyPoints);
        Assert.Equal(355_000m, reloaded.Data.TotalSpent);
    }

    [Fact]
    public async Task CreateMemberOrderAsync_CombinesPercentDiscountWithPointsRedemption_AndMergesDuplicateBookLines()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var customer = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Vo Quoc Bao", "0907123456"))).Data!;
        var seedBook = await SeedBookAsync(env, admin, "ISBN-LOY-004", "Seed Points Book", 200_000m, 10);
        var targetBook = await SeedBookAsync(env, admin, "ISBN-LOY-005", "Target Book 100k", 100_000m, 10);

        // Earn 20 points first.
        var initial = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(seedBook.Id, 1)],
                PaymentMethod.BankTransfer,
                200_000m));
        Assert.True(initial.Succeeded);
        Assert.Equal(20, initial.Data!.RemainingLoyaltyPoints);

        // Duplicate BookId rows (1 + 1 = 2 -> Subtotal 200,000), 10% discount (-20,000 -> AfterPercent 180,000),
        // redeem 15 points (-15,000 -> Total 165,000), DiscountAmount = 35,000, PointsEarned = 16, Remaining = 20 - 15 + 16 = 21.
        var combined = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [
                    new SaleOrderItemRequest(targetBook.Id, 1),
                    new SaleOrderItemRequest(targetBook.Id, 1)
                ],
                PaymentMethod.Cash,
                AmountPaid: 170_000m,
                DiscountPercent: 10m,
                PointsToRedeem: 15));

        Assert.True(combined.Succeeded);
        var data = combined.Data!;
        Assert.Single(data.Order.Items);
        Assert.Equal(2, data.Order.Items[0].Quantity);
        Assert.Equal(200_000m, data.Order.Subtotal);
        Assert.Equal(10m, data.Order.DiscountPercent);
        Assert.Equal(15_000m, data.LoyaltyDiscountAmount);
        Assert.Equal(35_000m, data.Order.DiscountAmount);
        Assert.Equal(165_000m, data.Order.TotalAmount);
        Assert.Equal(5_000m, data.Order.ChangeAmount);
        Assert.Equal(15, data.PointsRedeemed);
        Assert.Equal(16, data.PointsEarned);
        Assert.Equal(21, data.RemainingLoyaltyPoints);

        var reloadedBook = await env.BookService.GetBookByIdAsync(admin, targetBook.Id);
        Assert.Equal(8, reloadedBook.Data!.StockQuantity);
    }

    [Fact]
    public async Task CreateMemberOrderAsync_AllowsPayingEntireOrderWithPoints_WithZeroAmountPaid()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var customer = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Tran Gia Huy", "0908123456"))).Data!;
        var bigBook = await SeedBookAsync(env, admin, "ISBN-LOY-006", "Big Book", 200_000m, 10);
        var smallBook = await SeedBookAsync(env, admin, "ISBN-LOY-007", "Small Book", 20_000m, 10);

        Assert.True((await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(bigBook.Id, 1)],
                PaymentMethod.Cash,
                200_000m))).Succeeded);

        var freeOrder = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(smallBook.Id, 1)],
                PaymentMethod.Cash,
                AmountPaid: 0m,
                DiscountPercent: 0m,
                PointsToRedeem: 20));

        Assert.True(freeOrder.Succeeded);
        Assert.Equal(20_000m, freeOrder.Data!.LoyaltyDiscountAmount);
        Assert.Equal(0m, freeOrder.Data.Order.TotalAmount);
        Assert.Equal(0m, freeOrder.Data.Order.ChangeAmount);
        Assert.Equal(0, freeOrder.Data.PointsEarned);
        Assert.Equal(0, freeOrder.Data.RemainingLoyaltyPoints);
    }

    [Fact]
    public async Task CreateMemberOrderAsync_Fails_WhenActorOrCustomerIsInvalidOrInactive()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier07", "Cashier@123", "Thu Ngan 07");

        var customer = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Test Trang Thai", "0909123456"))).Data!;
        var book = await SeedBookAsync(env, admin, "ISBN-LOY-008", "Status Test Book", 50_000m, 10);

        // Null actor & null request.
        Assert.False((await env.CustomerService.CreateMemberOrderAsync(
            null,
            new CreateMemberSaleOrderRequest(customer.Id, [new SaleOrderItemRequest(book.Id, 1)], PaymentMethod.Cash, 50_000m))).Succeeded);
        Assert.False((await env.CustomerService.CreateMemberOrderAsync(admin, null!)).Succeeded);

        // Invalid / non-existent customer ID.
        Assert.False((await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(0, [new SaleOrderItemRequest(book.Id, 1)], PaymentMethod.Cash, 50_000m))).Succeeded);
        Assert.False((await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(99999, [new SaleOrderItemRequest(book.Id, 1)], PaymentMethod.Cash, 50_000m))).Succeeded);

        // Inactive customer must fail.
        Assert.True((await env.CustomerService.SetCustomerActiveAsync(admin, customer.Id, false)).Succeeded);
        var inactiveCustomerResult = await env.CustomerService.CreateMemberOrderAsync(
            cashier,
            new CreateMemberSaleOrderRequest(customer.Id, [new SaleOrderItemRequest(book.Id, 1)], PaymentMethod.Cash, 50_000m));
        Assert.False(inactiveCustomerResult.Succeeded);

        // Reactivate customer, then deactivate cashier -> locked cashier's stale session must fail.
        Assert.True((await env.CustomerService.SetCustomerActiveAsync(admin, customer.Id, true)).Succeeded);
        Assert.True((await env.StaffService.SetStaffActiveAsync(admin, cashier.StaffId, false)).Succeeded);
        var lockedStaffResult = await env.CustomerService.CreateMemberOrderAsync(
            cashier,
            new CreateMemberSaleOrderRequest(customer.Id, [new SaleOrderItemRequest(book.Id, 1)], PaymentMethod.Cash, 50_000m));
        Assert.False(lockedStaffResult.Succeeded);

        // Stock must remain untouched.
        Assert.Equal(10, (await env.BookService.GetBookByIdAsync(admin, book.Id)).Data!.StockQuantity);
    }

    [Fact]
    public async Task CreateMemberOrderAsync_Fails_OnInvalidCartPaymentOrRedemption_WithoutMutatingState()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var customer = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Validate", "0910123456"))).Data!;
        var seedBook = await SeedBookAsync(env, admin, "ISBN-LOY-009", "Seed 200k", 200_000m, 10);
        var cheapBook = await SeedBookAsync(env, admin, "ISBN-LOY-010", "Cheap Book 15k", 15_000m, 10);

        // Earn 20 points.
        Assert.True((await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(seedBook.Id, 1)],
                PaymentMethod.Cash,
                200_000m))).Succeeded);

        CreateMemberSaleOrderRequest[] invalidRequests =
        [
            // Empty items
            new(customer.Id, [], PaymentMethod.Cash, 15_000m),
            // Invalid BookId / Quantity
            new(customer.Id, [new SaleOrderItemRequest(0, 1)], PaymentMethod.Cash, 15_000m),
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, 0)], PaymentMethod.Cash, 15_000m),
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, -2)], PaymentMethod.Cash, 15_000m),
            // Out-of-range DiscountPercent
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, 1)], PaymentMethod.Cash, 15_000m, DiscountPercent: -1m),
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, 1)], PaymentMethod.Cash, 15_000m, DiscountPercent: 100.01m),
            // Invalid PaymentMethod
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, 1)], (PaymentMethod)999, 15_000m),
            // Negative PointsToRedeem
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, 1)], PaymentMethod.Cash, 15_000m, PointsToRedeem: -1),
            // PointsToRedeem > Customer.LoyaltyPoints (21 > 20)
            new(customer.Id, [new SaleOrderItemRequest(seedBook.Id, 1)], PaymentMethod.Cash, 200_000m, PointsToRedeem: 21),
            // LoyaltyDiscountAmount > AfterPercentDiscount (20 * 1,000 = 20,000 > 15,000)
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, 1)], PaymentMethod.Cash, 0m, PointsToRedeem: 20),
            // AmountPaid < TotalAmount (14,999 < 15,000)
            new(customer.Id, [new SaleOrderItemRequest(cheapBook.Id, 1)], PaymentMethod.Cash, 14_999m)
        ];

        foreach (var req in invalidRequests)
        {
            var res = await env.CustomerService.CreateMemberOrderAsync(admin, req);
            Assert.False(res.Succeeded);
        }

        // Verify zero side effects across stock, customer points/spent, and order history.
        Assert.Equal(10, (await env.BookService.GetBookByIdAsync(admin, cheapBook.Id)).Data!.StockQuantity);
        Assert.Equal(9, (await env.BookService.GetBookByIdAsync(admin, seedBook.Id)).Data!.StockQuantity);

        var reloadedCustomer = (await env.CustomerService.GetCustomerByIdAsync(admin, customer.Id)).Data!;
        Assert.Equal(20, reloadedCustomer.LoyaltyPoints);
        Assert.Equal(200_000m, reloadedCustomer.TotalSpent);

        var history = await env.CustomerService.GetCustomerPurchaseHistoryAsync(admin, customer.Id);
        Assert.True(history.Succeeded);
        Assert.Single(history.Data!);
    }

    [Fact]
    public async Task CreateMemberOrderAsync_RollsBackCompletely_WhenAnyBookHasInsufficientStockOrIsInactive()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);

        var customer = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Rollback", "0911123456"))).Data!;
        var seedBook = await SeedBookAsync(env, admin, "ISBN-RB-000", "Seed 100k", 100_000m, 10);
        var bookA = await SeedBookAsync(env, admin, "ISBN-RB-001", "Book A Sufficient", 50_000m, 10);
        var bookB = await SeedBookAsync(env, admin, "ISBN-RB-002", "Book B Low Stock", 50_000m, 1);
        var bookC = await SeedBookAsync(env, admin, "ISBN-RB-003", "Book C Inactive", 50_000m, 10);
        Assert.True((await env.BookService.SetBookActiveAsync(admin, bookC.Id, false)).Succeeded);

        // Give customer 10 loyalty points.
        Assert.True((await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(seedBook.Id, 1)],
                PaymentMethod.Cash,
                100_000m))).Succeeded);

        // Case 1: Book A sufficient (buy 2 of 10), Book B insufficient (buy 5 of 1), redeeming 5 points.
        var insufficientStock = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [
                    new SaleOrderItemRequest(bookA.Id, 2),
                    new SaleOrderItemRequest(bookB.Id, 5)
                ],
                PaymentMethod.Cash,
                AmountPaid: 500_000m,
                PointsToRedeem: 5));
        Assert.False(insufficientStock.Succeeded);

        // Case 2: Book A sufficient, Book C inactive, redeeming 5 points.
        var inactiveBook = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [
                    new SaleOrderItemRequest(bookA.Id, 2),
                    new SaleOrderItemRequest(bookC.Id, 1)
                ],
                PaymentMethod.Cash,
                AmountPaid: 200_000m,
                PointsToRedeem: 5));
        Assert.False(inactiveBook.Succeeded);

        // Case 3: Merged duplicate lines for Book B exceed stock (1 + 1 = 2 > 1), redeeming 5 points.
        var mergedOverflow = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [
                    new SaleOrderItemRequest(bookB.Id, 1),
                    new SaleOrderItemRequest(bookB.Id, 1)
                ],
                PaymentMethod.Cash,
                AmountPaid: 200_000m,
                PointsToRedeem: 5));
        Assert.False(mergedOverflow.Succeeded);

        // Assert complete rollback across all tables.
        Assert.Equal(10, (await env.BookService.GetBookByIdAsync(admin, bookA.Id)).Data!.StockQuantity);
        Assert.Equal(1, (await env.BookService.GetBookByIdAsync(admin, bookB.Id)).Data!.StockQuantity);

        var reloadedCustomer = (await env.CustomerService.GetCustomerByIdAsync(admin, customer.Id)).Data!;
        Assert.Equal(10, reloadedCustomer.LoyaltyPoints);
        Assert.Equal(100_000m, reloadedCustomer.TotalSpent);

        var allOrders = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(allOrders.Succeeded);
        Assert.Single(allOrders.Data!);

        var history = await env.CustomerService.GetCustomerPurchaseHistoryAsync(admin, customer.Id);
        Assert.True(history.Succeeded);
        Assert.Single(history.Data!);
        Assert.Equal(1, await GetRowCountAsync(scope.ConnectionString, "CustomerOrderRecords"));
    }

    [Fact]
    public async Task CreateMemberOrderAsync_PreventsNegativeLoyaltyPoints_UnderConcurrentRedemption()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier1 = await CreateAndLoginCashierAsync(env, admin, "cashier_c1", "Cashier@123", "Thu Ngan C1");
        var cashier2 = await CreateAndLoginCashierAsync(env, admin, "cashier_c2", "Cashier@123", "Thu Ngan C2");

        var customer = (await env.CustomerService.CreateCustomerAsync(
            admin,
            new CreateCustomerRequest("Khach Concurrency", "0912123456"))).Data!;
        var seedBook = await SeedBookAsync(env, admin, "ISBN-CONC-001", "Seed 200k", 200_000m, 20);
        var redeemBook = await SeedBookAsync(env, admin, "ISBN-CONC-002", "Redeemable 20k", 20_000m, 50);

        // Give customer exactly 20 loyalty points.
        var seedOrder = await env.CustomerService.CreateMemberOrderAsync(
            admin,
            new CreateMemberSaleOrderRequest(
                customer.Id,
                [new SaleOrderItemRequest(seedBook.Id, 1)],
                PaymentMethod.Cash,
                200_000m));
        Assert.True(seedOrder.Succeeded);
        Assert.Equal(20, seedOrder.Data!.RemainingLoyaltyPoints);

        // Two cashiers attempt to redeem the same 20 points simultaneously (book has plenty of stock: 50).
        var req = new CreateMemberSaleOrderRequest(
            customer.Id,
            [new SaleOrderItemRequest(redeemBook.Id, 1)],
            PaymentMethod.Cash,
            AmountPaid: 0m,
            DiscountPercent: 0m,
            PointsToRedeem: 20);

        var results = await Task.WhenAll(
            Task.Run(() => env.CustomerService.CreateMemberOrderAsync(cashier1, req)),
            Task.Run(() => env.CustomerService.CreateMemberOrderAsync(cashier2, req)));

        Assert.Equal(1, results.Count(r => r.Succeeded));
        Assert.Equal(1, results.Count(r => !r.Succeeded));

        var reloadedCustomer = (await env.CustomerService.GetCustomerByIdAsync(admin, customer.Id)).Data!;
        Assert.True(reloadedCustomer.LoyaltyPoints >= 0);
        Assert.Equal(0, reloadedCustomer.LoyaltyPoints);

        var reloadedBook = (await env.BookService.GetBookByIdAsync(admin, redeemBook.Id)).Data!;
        Assert.Equal(49, reloadedBook.StockQuantity);

        var history = await env.CustomerService.GetCustomerPurchaseHistoryAsync(admin, customer.Id);
        Assert.True(history.Succeeded);
        Assert.Equal(2, history.Data!.Count);
    }

    #endregion

    #region AC-04: Customer Purchase History

    [Fact]
    public async Task GetCustomerPurchaseHistoryAsync_ValidatesActorAndCustomerId_AndReturnsEmptyListWhenNoOrders()
    {
        await using var scope = new TempDbScope();
        await using var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString);
        await env.InitializeAsync();
        var admin = await LoginDefaultAdminAsync(env);
        var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier08", "Cashier@123", "Thu Ngan 08");

        var customer = (await env.CustomerService.CreateCustomerAsync(
            cashier,
            new CreateCustomerRequest("Khach Chua Mua", "0913123456"))).Data!;

        Assert.False((await env.CustomerService.GetCustomerPurchaseHistoryAsync(null, customer.Id)).Succeeded);
        Assert.False((await env.CustomerService.GetCustomerPurchaseHistoryAsync(admin, 0)).Succeeded);
        Assert.False((await env.CustomerService.GetCustomerPurchaseHistoryAsync(admin, -1)).Succeeded);
        Assert.False((await env.CustomerService.GetCustomerPurchaseHistoryAsync(cashier, 99999)).Succeeded);

        var emptyAdmin = await env.CustomerService.GetCustomerPurchaseHistoryAsync(admin, customer.Id);
        Assert.True(emptyAdmin.Succeeded);
        Assert.Empty(emptyAdmin.Data!);

        var emptyCashier = await env.CustomerService.GetCustomerPurchaseHistoryAsync(cashier, customer.Id);
        Assert.True(emptyCashier.Succeeded);
        Assert.Empty(emptyCashier.Data!);
    }

    [Fact]
    public async Task GetCustomerPurchaseHistoryAsync_ReturnsOnlyTargetCustomerOrders_NewestFirst_ForBothAdminAndCashier()
    {
        await using var scope = new TempDbScope();
        int customerAId;
        int order1Id;
        int order3Id;

        await using (var env = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString))
        {
            await env.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(env);
            var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier09", "Cashier@123", "Thu Ngan 09");

            var customerA = (await env.CustomerService.CreateCustomerAsync(
                admin,
                new CreateCustomerRequest("Khach Lich Su A", "0914111111"))).Data!;
            var customerB = (await env.CustomerService.CreateCustomerAsync(
                admin,
                new CreateCustomerRequest("Khach Lich Su B", "0914222222"))).Data!;
            customerAId = customerA.Id;

            var book1 = await SeedBookAsync(env, admin, "ISBN-HIS-001", "History Book 1", 50_000m, 20);
            var book2 = await SeedBookAsync(env, admin, "ISBN-HIS-002", "History Book 2", 80_000m, 20);

            // Order 1: Admin sells to Customer A.
            var o1 = await env.CustomerService.CreateMemberOrderAsync(
                admin,
                new CreateMemberSaleOrderRequest(
                    customerA.Id,
                    [new SaleOrderItemRequest(book1.Id, 1)],
                    PaymentMethod.Cash,
                    50_000m));
            Assert.True(o1.Succeeded);
            order1Id = o1.Data!.Order.Id;

            // Walk-in order (must not appear in Customer A history).
            var walkIn = await env.PosOrderService.CreateOrderAsync(
                cashier,
                new CreateSaleOrderRequest(
                    [new SaleOrderItemRequest(book1.Id, 1)],
                    PaymentMethod.Cash,
                    50_000m,
                    CustomerName: "Khach Vang Lai"));
            Assert.True(walkIn.Succeeded);

            // Order 2: Cashier sells to Customer B (must not appear in Customer A history).
            var o2 = await env.CustomerService.CreateMemberOrderAsync(
                cashier,
                new CreateMemberSaleOrderRequest(
                    customerB.Id,
                    [new SaleOrderItemRequest(book2.Id, 1)],
                    PaymentMethod.Cash,
                    80_000m));
            Assert.True(o2.Succeeded);

            await Task.Delay(25);

            // Order 3: Cashier sells to Customer A (newer than Order 1).
            var o3 = await env.CustomerService.CreateMemberOrderAsync(
                cashier,
                new CreateMemberSaleOrderRequest(
                    customerA.Id,
                    [
                        new SaleOrderItemRequest(book1.Id, 1),
                        new SaleOrderItemRequest(book2.Id, 2)
                    ],
                    PaymentMethod.BankTransfer,
                    210_000m));
            Assert.True(o3.Succeeded);
            order3Id = o3.Data!.Order.Id;

            // Admin sees [Order 3, Order 1].
            var adminHistory = await env.CustomerService.GetCustomerPurchaseHistoryAsync(admin, customerA.Id);
            Assert.True(adminHistory.Succeeded);
            Assert.Equal([order3Id, order1Id], adminHistory.Data!.Select(o => o.Id).ToArray());
            Assert.Equal(2, adminHistory.Data![0].Items.Count);
            Assert.Single(adminHistory.Data[1].Items);

            // Cashier ALSO sees Customer A's full purchase history (including Admin's Order 1).
            var cashierHistory = await env.CustomerService.GetCustomerPurchaseHistoryAsync(cashier, customerA.Id);
            Assert.True(cashierHistory.Succeeded);
            Assert.Equal([order3Id, order1Id], cashierHistory.Data!.Select(o => o.Id).ToArray());
        }

        // Verify persistence after reopening SQLite database.
        await using (var reopenedEnv = CustomerModuleFactory.CreateForSqlite(scope.ConnectionString))
        {
            await reopenedEnv.InitializeAsync();
            var admin = await LoginDefaultAdminAsync(reopenedEnv);
            var persisted = await reopenedEnv.CustomerService.GetCustomerPurchaseHistoryAsync(admin, customerAId);
            Assert.True(persisted.Succeeded);
            Assert.Equal([order3Id, order1Id], persisted.Data!.Select(o => o.Id).ToArray());
        }
    }

    #endregion

    #region Helpers

    private static async Task<AuthSession> LoginDefaultAdminAsync(IBookstoreCustomerEnvironment env)
    {
        var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
        Assert.True(login.Succeeded);
        Assert.NotNull(login.Session);
        return login.Session!;
    }

    private static async Task<AuthSession> CreateAndLoginCashierAsync(
        IBookstoreCustomerEnvironment env,
        AuthSession admin,
        string username,
        string password,
        string fullName)
    {
        var created = await env.StaffService.CreateStaffAsync(
            admin,
            new CreateStaffRequest(username, password, fullName, UserRole.Cashier));
        Assert.True(created.Succeeded);

        var login = await env.AuthService.LoginAsync(new LoginRequest(username, password));
        Assert.True(login.Succeeded);
        return login.Session!;
    }

    private static async Task<BookDto> SeedBookAsync(
        IBookstoreCustomerEnvironment env,
        AuthSession admin,
        string isbn,
        string title,
        decimal unitPrice,
        int initialStock)
    {
        var categories = await env.CategoryService.GetCategoriesAsync(admin, includeInactive: true);
        Assert.True(categories.Succeeded);

        int categoryId;
        if (categories.Data!.Count > 0)
        {
            categoryId = categories.Data[0].Id;
        }
        else
        {
            var createdCategory = await env.CategoryService.CreateCategoryAsync(
                admin,
                new CreateCategoryRequest("Cong Nghe Thong Tin", "Sach lap trinh va kien truc"));
            Assert.True(createdCategory.Succeeded);
            categoryId = createdCategory.Data!.Id;
        }

        var createdBook = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest(isbn, title, "Tac Gia Mau", categoryId, unitPrice, initialStock));
        Assert.True(createdBook.Succeeded);
        return createdBook.Data!;
    }

    private static async Task<HashSet<string>> GetTableNamesAsync(string connectionString)
    {
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    private static async Task<long> GetRowCountAsync(string connectionString, string tableName)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM \"{tableName}\";";
        var scalar = await command.ExecuteScalarAsync();
        return Convert.ToInt64(scalar);
    }

    private sealed class TempDbScope : IAsyncDisposable
    {
        public string DbPath { get; }
        public string ConnectionString => $"Data Source={DbPath}";

        public TempDbScope()
        {
            DbPath = Path.Combine(Path.GetTempPath(), $"bookstore_feat06_{Guid.NewGuid():N}.db");
        }

        public ValueTask DisposeAsync()
        {
            SqliteConnection.ClearAllPools();
            TryDeleteFile(DbPath);
            TryDeleteFile(DbPath + "-wal");
            TryDeleteFile(DbPath + "-shm");
            return ValueTask.CompletedTask;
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
            catch
            {
                // Ignore best-effort cleanup failure on Windows file handle release.
            }
        }
    }

    #endregion
}
