using System.Globalization;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;
using Xunit;

namespace BookstorePOS.AcceptanceTests;

public sealed class PosOrderAcceptanceTests
{
    #region Factory Validation

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateForSqlite_WithNullOrWhiteSpaceConnectionString_ThrowsArgumentException(string? connectionString)
    {
        var ex = Assert.ThrowsAny<ArgumentException>(() => PosModuleFactory.CreateForSqlite(connectionString!));
        Assert.Equal("connectionString", ex.ParamName);
    }

    #endregion

    #region AC-01: Database Initialization

    [Fact]
    public async Task InitializeAsync_CreatesSchema_SeedsDefaultAdmin_AndStartsWithZeroOrders()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();

        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        Assert.Equal(UserRole.Admin, admin.Role);

        var ordersResult = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersResult.Succeeded, ordersResult.ErrorMessage);
        Assert.NotNull(ordersResult.Data);
        Assert.Empty(ordersResult.Data!);
    }

    [Fact]
    public async Task InitializeAsync_CalledMultipleTimes_IsIdempotent_AndPreservesExistingData()
    {
        await using var scope = new TempSqliteScope();

        int createdOrderId;
        await using (var env1 = scope.CreateEnvironment())
        {
            await env1.InitializeAsync();
            await env1.InitializeAsync();

            var admin = await LoginAdminAsync(env1);
            var category = await CreateCategoryAsync(env1, admin, "Literature");
            var book = await CreateBookAsync(env1, admin, category.Id, "978-0-100000-01-1", "Idempotent Book", 50_000m, 10);

            var createResult = await env1.PosOrderService.CreateOrderAsync(
                admin,
                new CreateSaleOrderRequest(
                    new[] { new SaleOrderItemRequest(book.Id, 1) },
                    PaymentMethod.Cash,
                    50_000m));

            Assert.True(createResult.Succeeded, createResult.ErrorMessage);
            createdOrderId = createResult.Data!.Id;
        }

        await using (var env2 = scope.CreateEnvironment())
        {
            await env2.InitializeAsync();

            var admin = await LoginAdminAsync(env2);
            var staffResult = await env2.StaffService.GetAllStaffAsync(admin);
            Assert.True(staffResult.Succeeded, staffResult.ErrorMessage);
            Assert.Equal(1, staffResult.Data!.Count(s => s.Username.Equals("admin", StringComparison.OrdinalIgnoreCase)));

            var orderResult = await env2.PosOrderService.GetOrderByIdAsync(admin, createdOrderId);
            Assert.True(orderResult.Succeeded, orderResult.ErrorMessage);
            Assert.NotNull(orderResult.Data);
            Assert.Equal(createdOrderId, orderResult.Data!.Id);
        }
    }

    #endregion

    #region AC-02: CreateOrderAsync Validation, Calculation, Merging & Persistence

    [Fact]
    public async Task CreateOrderAsync_WhenActorIsNull_ReturnsFail()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Tech");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-02-1", "Null Actor Book", 100_000m, 10);

        var result = await env.PosOrderService.CreateOrderAsync(
            null,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.Cash,
                100_000m));

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task CreateOrderAsync_WhenActorStaffDoesNotExist_ReturnsFail()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Tech");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-02-2", "Ghost Staff Book", 100_000m, 10);

        var ghostSession = new AuthSession(99999, "ghost", "Ghost Staff", UserRole.Cashier);

        var result = await env.PosOrderService.CreateOrderAsync(
            ghostSession,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.Cash,
                100_000m));

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task CreateOrderAsync_WhenStaffIsDeactivatedAfterLogin_ReturnsFail_AndDoesNotChangeStock()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (cashierDto, cashierSession) = await CreateAndLoginCashierAsync(env, admin, "cashier_locked", "Cashier Locked");
        var category = await CreateCategoryAsync(env, admin, "Business");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-03-1", "Locked Staff Book", 80_000m, 10);

        var lockResult = await env.StaffService.SetStaffActiveAsync(admin, cashierDto.Id, false);
        Assert.True(lockResult.Succeeded, lockResult.ErrorMessage);

        var orderResult = await env.PosOrderService.CreateOrderAsync(
            cashierSession,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 2) },
                PaymentMethod.Cash,
                200_000m));

        Assert.False(orderResult.Succeeded);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(10, bookAfter.Data!.StockQuantity);

        var ordersAfter = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersAfter.Succeeded);
        Assert.Empty(ordersAfter.Data!);
    }

    [Fact]
    public async Task CreateOrderAsync_WhenRequestOrItemsAreInvalid_ReturnsFail()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Science");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-04-1", "Validation Book", 50_000m, 10);

        var nullRequestResult = await env.PosOrderService.CreateOrderAsync(admin, null!);
        Assert.False(nullRequestResult.Succeeded);

        var nullItemsResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(null!, PaymentMethod.Cash, 50_000m));
        Assert.False(nullItemsResult.Succeeded);

        var emptyItemsResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(Array.Empty<SaleOrderItemRequest>(), PaymentMethod.Cash, 50_000m));
        Assert.False(emptyItemsResult.Succeeded);

        var nullElementResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new SaleOrderItemRequest[] { null! }, PaymentMethod.Cash, 50_000m));
        Assert.False(nullElementResult.Succeeded);

        var zeroBookIdResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(0, 1) }, PaymentMethod.Cash, 50_000m));
        Assert.False(zeroBookIdResult.Succeeded);

        var negativeBookIdResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(-3, 1) }, PaymentMethod.Cash, 50_000m));
        Assert.False(negativeBookIdResult.Succeeded);

        var zeroQtyResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 0) }, PaymentMethod.Cash, 50_000m));
        Assert.False(zeroQtyResult.Succeeded);

        var negativeQtyResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, -2) }, PaymentMethod.Cash, 50_000m));
        Assert.False(negativeQtyResult.Succeeded);
    }

    [Fact]
    public async Task CreateOrderAsync_WhenBookDoesNotExist_ReturnsFail()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(99999, 1) },
                PaymentMethod.Cash,
                100_000m));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task CreateOrderAsync_WhenBookIsInactive_ReturnsFail_AndDoesNotChangeStock()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "History");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-05-1", "Discontinued Book", 60_000m, 10);

        var deactivateResult = await env.BookService.SetBookActiveAsync(admin, book.Id, false);
        Assert.True(deactivateResult.Succeeded, deactivateResult.ErrorMessage);

        var orderResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.Cash,
                60_000m));

        Assert.False(orderResult.Succeeded);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(10, bookAfter.Data!.StockQuantity);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(150)]
    public async Task CreateOrderAsync_WhenDiscountPercentIsOutOfRange_ReturnsFail(double discountPercentDouble)
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Math");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-06-1", "Discount Book", 100_000m, 10);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.Cash,
                200_000m,
                DiscountPercent: (decimal)discountPercentDouble));

        Assert.False(result.Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    public async Task CreateOrderAsync_WhenPaymentMethodIsInvalid_ReturnsFail(int invalidPaymentMethod)
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Finance");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-07-1", "Payment Book", 100_000m, 10);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                (PaymentMethod)invalidPaymentMethod,
                100_000m));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task CreateOrderAsync_WhenAmountPaidIsLessThanTotalAmount_ReturnsFail_AndDoesNotChangeStock()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Economics");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-08-1", "Short Payment Book", 100_000m, 10);

        var shortPayResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.Cash,
                99_999m));

        Assert.False(shortPayResult.Succeeded);

        var negativePayResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.Cash,
                -1m,
                DiscountPercent: 100m));

        Assert.False(negativePayResult.Succeeded);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(10, bookAfter.Data!.StockQuantity);

        var ordersAfter = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersAfter.Succeeded);
        Assert.Empty(ordersAfter.Data!);
    }

    [Fact]
    public async Task CreateOrderAsync_WithDiscountAndChange_CalculatesTotalsAccurately_AndDeductsStock()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (_, cashier) = await CreateAndLoginCashierAsync(env, admin, "cashier_pos", "Tran Thu Ngan");
        var category = await CreateCategoryAsync(env, admin, "Programming");
        var bookA = await CreateBookAsync(env, admin, category.Id, "978-0-100000-09-1", "Clean Architecture", 100_000m, 10);

        var beforeUtc = DateTime.UtcNow.AddSeconds(-5);
        var result = await env.PosOrderService.CreateOrderAsync(
            cashier,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(bookA.Id, 2) },
                PaymentMethod.Cash,
                AmountPaid: 200_000m,
                DiscountPercent: 10m,
                CustomerName: "Nguyen Van Khach"));
        var afterUtc = DateTime.UtcNow.AddSeconds(5);

        Assert.True(result.Succeeded, result.ErrorMessage);
        var order = Assert.IsType<SaleOrderDto>(result.Data);

        Assert.True(order.Id > 0);
        Assert.False(string.IsNullOrWhiteSpace(order.OrderCode));
        Assert.Equal(cashier.StaffId, order.StaffId);
        Assert.Equal(cashier.FullName, order.StaffName);
        Assert.Equal("Nguyen Van Khach", order.CustomerName);
        Assert.Equal(200_000m, order.Subtotal);
        Assert.Equal(10m, order.DiscountPercent);
        Assert.Equal(20_000m, order.DiscountAmount);
        Assert.Equal(180_000m, order.TotalAmount);
        Assert.Equal(PaymentMethod.Cash, order.PaymentMethod);
        Assert.Equal(200_000m, order.AmountPaid);
        Assert.Equal(20_000m, order.ChangeAmount);
        Assert.InRange(order.CreatedAtUtc, beforeUtc, afterUtc);

        var item = Assert.Single(order.Items);
        Assert.Equal(bookA.Id, item.BookId);
        Assert.Equal(bookA.Isbn, item.Isbn);
        Assert.Equal(bookA.Title, item.Title);
        Assert.Equal(100_000m, item.UnitPrice);
        Assert.Equal(2, item.Quantity);
        Assert.Equal(200_000m, item.LineTotal);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(8, bookAfter.Data!.StockQuantity);
    }

    [Fact]
    public async Task CreateOrderAsync_DiscountAmount_RoundsUsingMidpointRoundingAwayFromZero()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Rounding");
        // Subtotal = 10.05; 50% of 10.05 = 5.025 -> AwayFromZero = 5.03 (ToEven would be 5.02).
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-10-1", "Midpoint Book", 10.05m, 10);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.Card,
                AmountPaid: 10.00m,
                DiscountPercent: 50m));

        Assert.True(result.Succeeded, result.ErrorMessage);
        var order = result.Data!;
        Assert.Equal(10.05m, order.Subtotal);
        Assert.Equal(5.03m, order.DiscountAmount);
        Assert.Equal(5.02m, order.TotalAmount);
        Assert.Equal(4.98m, order.ChangeAmount);
    }

    [Fact]
    public async Task CreateOrderAsync_ZeroAndHundredPercentDiscountBoundaries_Succeed()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Promo");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-11-1", "Promo Book", 75_000m, 10);

        var zeroDiscount = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                PaymentMethod.BankTransfer,
                AmountPaid: 75_000m,
                DiscountPercent: 0m));

        Assert.True(zeroDiscount.Succeeded, zeroDiscount.ErrorMessage);
        Assert.Equal(75_000m, zeroDiscount.Data!.Subtotal);
        Assert.Equal(0m, zeroDiscount.Data.DiscountAmount);
        Assert.Equal(75_000m, zeroDiscount.Data.TotalAmount);
        Assert.Equal(0m, zeroDiscount.Data.ChangeAmount);

        var fullDiscount = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 2) },
                PaymentMethod.Cash,
                AmountPaid: 0m,
                DiscountPercent: 100m));

        Assert.True(fullDiscount.Succeeded, fullDiscount.ErrorMessage);
        Assert.Equal(150_000m, fullDiscount.Data!.Subtotal);
        Assert.Equal(150_000m, fullDiscount.Data.DiscountAmount);
        Assert.Equal(0m, fullDiscount.Data.TotalAmount);
        Assert.Equal(0m, fullDiscount.Data.ChangeAmount);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(7, bookAfter.Data!.StockQuantity);
    }

    [Theory]
    [InlineData(PaymentMethod.Cash)]
    [InlineData(PaymentMethod.BankTransfer)]
    [InlineData(PaymentMethod.Card)]
    public async Task CreateOrderAsync_AllValidPaymentMethods_Succeed(PaymentMethod paymentMethod)
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Payments");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-12-1", "Pay Method Book", 40_000m, 5);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 1) },
                paymentMethod,
                40_000m));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(paymentMethod, result.Data!.PaymentMethod);
    }

    [Fact]
    public async Task CreateOrderAsync_DuplicateBookIds_MergesIntoSingleLineItem_AndDeductsCombinedQuantity()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Fiction");
        var bookA = await CreateBookAsync(env, admin, category.Id, "978-0-100000-13-1", "Book A", 30_000m, 10);
        var bookB = await CreateBookAsync(env, admin, category.Id, "978-0-100000-13-2", "Book B", 50_000m, 6);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[]
                {
                    new SaleOrderItemRequest(bookA.Id, 2),
                    new SaleOrderItemRequest(bookB.Id, 1),
                    new SaleOrderItemRequest(bookA.Id, 3)
                },
                PaymentMethod.Cash,
                200_000m));

        Assert.True(result.Succeeded, result.ErrorMessage);
        var order = result.Data!;

        Assert.Equal(2, order.Items.Count);
        var itemA = Assert.Single(order.Items, i => i.BookId == bookA.Id);
        Assert.Equal(5, itemA.Quantity);
        Assert.Equal(150_000m, itemA.LineTotal);

        var itemB = Assert.Single(order.Items, i => i.BookId == bookB.Id);
        Assert.Equal(1, itemB.Quantity);
        Assert.Equal(50_000m, itemB.LineTotal);

        Assert.Equal(200_000m, order.Subtotal);
        Assert.Equal(200_000m, order.TotalAmount);

        var bookAAfter = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        var bookBAfter = await env.BookService.GetBookByIdAsync(admin, bookB.Id);
        Assert.Equal(5, bookAAfter.Data!.StockQuantity);
        Assert.Equal(5, bookBAfter.Data!.StockQuantity);
    }

    [Fact]
    public async Task CreateOrderAsync_CustomerName_NormalizesBlankToNull_AndTrimsNonBlank()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "General");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-14-1", "Customer Name Book", 20_000m, 10);

        var nullNameOrder = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 20_000m, CustomerName: null));
        Assert.True(nullNameOrder.Succeeded, nullNameOrder.ErrorMessage);
        Assert.Null(nullNameOrder.Data!.CustomerName);

        var emptyNameOrder = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 20_000m, CustomerName: ""));
        Assert.True(emptyNameOrder.Succeeded, emptyNameOrder.ErrorMessage);
        Assert.Null(emptyNameOrder.Data!.CustomerName);

        var whitespaceNameOrder = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 20_000m, CustomerName: "   \t  "));
        Assert.True(whitespaceNameOrder.Succeeded, whitespaceNameOrder.ErrorMessage);
        Assert.Null(whitespaceNameOrder.Data!.CustomerName);

        var paddedNameOrder = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 20_000m, CustomerName: "  Le Thi Khach  "));
        Assert.True(paddedNameOrder.Succeeded, paddedNameOrder.ErrorMessage);
        Assert.Equal("Le Thi Khach", paddedNameOrder.Data!.CustomerName);
    }

    [Fact]
    public async Task CreateOrderAsync_GeneratesUniqueOrderCodes_AndPersistsAcrossReopenedEnvironment()
    {
        await using var scope = new TempSqliteScope();

        SaleOrderDto order1;
        SaleOrderDto order2;
        int bookId;

        await using (var env1 = scope.CreateEnvironment())
        {
            await env1.InitializeAsync();
            var admin = await LoginAdminAsync(env1);
            var (_, cashier) = await CreateAndLoginCashierAsync(env1, admin, "cashier_persist", "Cashier Persist");
            var category = await CreateCategoryAsync(env1, admin, "Persistence");
            var book = await CreateBookAsync(env1, admin, category.Id, "978-0-100000-15-1", "Persistent Book", 45_000m, 10);
            bookId = book.Id;

            var r1 = await env1.PosOrderService.CreateOrderAsync(
                admin,
                new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 2) }, PaymentMethod.Cash, 100_000m, CustomerName: "Khach 1"));
            Assert.True(r1.Succeeded, r1.ErrorMessage);
            order1 = r1.Data!;

            var r2 = await env1.PosOrderService.CreateOrderAsync(
                cashier,
                new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 3) }, PaymentMethod.Card, 135_000m));
            Assert.True(r2.Succeeded, r2.ErrorMessage);
            order2 = r2.Data!;

            Assert.NotEqual(order1.OrderCode, order2.OrderCode);
        }

        await using (var env2 = scope.CreateEnvironment())
        {
            await env2.InitializeAsync();
            var admin = await LoginAdminAsync(env2);

            var persisted1 = await env2.PosOrderService.GetOrderByCodeAsync(admin, order1.OrderCode);
            Assert.True(persisted1.Succeeded, persisted1.ErrorMessage);
            Assert.Equal(order1.Id, persisted1.Data!.Id);
            Assert.Equal("Khach 1", persisted1.Data.CustomerName);
            Assert.Equal(90_000m, persisted1.Data.TotalAmount);
            Assert.Equal(10_000m, persisted1.Data.ChangeAmount);
            Assert.Single(persisted1.Data.Items);

            var persisted2 = await env2.PosOrderService.GetOrderByIdAsync(admin, order2.Id);
            Assert.True(persisted2.Succeeded, persisted2.ErrorMessage);
            Assert.Equal(order2.OrderCode, persisted2.Data!.OrderCode);
            Assert.Equal("Cashier Persist", persisted2.Data.StaffName);
            Assert.Equal(135_000m, persisted2.Data.TotalAmount);

            var persistedBook = await env2.BookService.GetBookByIdAsync(admin, bookId);
            Assert.True(persistedBook.Succeeded);
            Assert.Equal(5, persistedBook.Data!.StockQuantity);
        }
    }

    #endregion

    #region AC-03: Atomicity, Rollback, Snapshot Immutability & Concurrency

    [Fact]
    public async Task CreateOrderAsync_DeductsStock_AndUpdatesIsLowStockFlag()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Inventory");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-16-1", "Low Stock Book", 50_000m, initialStock: 8, lowStockThreshold: 5);
        Assert.False(book.IsLowStock);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 5) },
                PaymentMethod.Cash,
                250_000m));

        Assert.True(result.Succeeded, result.ErrorMessage);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(3, bookAfter.Data!.StockQuantity);
        Assert.True(bookAfter.Data.IsLowStock);
    }

    [Fact]
    public async Task CreateOrderAsync_WhenOneBookHasInsufficientStock_RollsBackEntireTransaction()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Rollback");
        var bookA = await CreateBookAsync(env, admin, category.Id, "978-0-100000-17-1", "Book A Sufficient", 50_000m, 10);
        var bookB = await CreateBookAsync(env, admin, category.Id, "978-0-100000-17-2", "Book B Insufficient", 40_000m, 1);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[]
                {
                    new SaleOrderItemRequest(bookA.Id, 2),
                    new SaleOrderItemRequest(bookB.Id, 5)
                },
                PaymentMethod.Cash,
                500_000m));

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));

        var bookAAfter = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        var bookBAfter = await env.BookService.GetBookByIdAsync(admin, bookB.Id);
        Assert.Equal(10, bookAAfter.Data!.StockQuantity);
        Assert.Equal(1, bookBAfter.Data!.StockQuantity);

        var ordersAfter = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersAfter.Succeeded);
        Assert.Empty(ordersAfter.Data!);
    }

    [Fact]
    public async Task CreateOrderAsync_WhenSecondBookIsInactive_RollsBackEntireTransaction()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Rollback Inactive");
        var bookA = await CreateBookAsync(env, admin, category.Id, "978-0-100000-18-1", "Active Book A", 50_000m, 10);
        var bookB = await CreateBookAsync(env, admin, category.Id, "978-0-100000-18-2", "Inactive Book B", 40_000m, 10);

        var deactivate = await env.BookService.SetBookActiveAsync(admin, bookB.Id, false);
        Assert.True(deactivate.Succeeded, deactivate.ErrorMessage);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[]
                {
                    new SaleOrderItemRequest(bookA.Id, 2),
                    new SaleOrderItemRequest(bookB.Id, 1)
                },
                PaymentMethod.Cash,
                200_000m));

        Assert.False(result.Succeeded);

        var bookAAfter = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        var bookBAfter = await env.BookService.GetBookByIdAsync(admin, bookB.Id);
        Assert.Equal(10, bookAAfter.Data!.StockQuantity);
        Assert.Equal(10, bookBAfter.Data!.StockQuantity);

        var ordersAfter = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersAfter.Succeeded);
        Assert.Empty(ordersAfter.Data!);
    }

    [Fact]
    public async Task CreateOrderAsync_WhenMergedDuplicateBookIdsExceedStock_RollsBackEntireTransaction()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Rollback Merge");
        var bookA = await CreateBookAsync(env, admin, category.Id, "978-0-100000-19-1", "Merge Overflow Book", 50_000m, 3);

        var result = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[]
                {
                    new SaleOrderItemRequest(bookA.Id, 2),
                    new SaleOrderItemRequest(bookA.Id, 2)
                },
                PaymentMethod.Cash,
                300_000m));

        Assert.False(result.Succeeded);

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, bookA.Id);
        Assert.Equal(3, bookAfter.Data!.StockQuantity);

        var ordersAfter = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersAfter.Succeeded);
        Assert.Empty(ordersAfter.Data!);
    }

    [Fact]
    public async Task OrderSnapshot_RemainsImmutable_AfterAdminUpdatesBookIsbnTitleAndPrice()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Snapshot");
        const string originalIsbn = "978-0-100000-20-1";
        const string originalTitle = "Original Title";
        const decimal originalPrice = 50_000m;

        var book = await CreateBookAsync(env, admin, category.Id, originalIsbn, originalTitle, originalPrice, 10);

        var createResult = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 2) },
                PaymentMethod.Cash,
                100_000m));
        Assert.True(createResult.Succeeded, createResult.ErrorMessage);
        var createdOrder = createResult.Data!;

        var updateResult = await env.BookService.UpdateBookAsync(
            admin,
            new UpdateBookRequest(
                Id: book.Id,
                Isbn: "978-0-999999-99-9",
                Title: "Updated Title",
                Author: book.Author,
                CategoryId: book.CategoryId,
                UnitPrice: 80_000m,
                LowStockThreshold: book.LowStockThreshold,
                IsActive: true,
                Publisher: book.Publisher));
        Assert.True(updateResult.Succeeded, updateResult.ErrorMessage);

        var byId = await env.PosOrderService.GetOrderByIdAsync(admin, createdOrder.Id);
        Assert.True(byId.Succeeded, byId.ErrorMessage);
        AssertSnapshotPreserved(byId.Data!, originalIsbn, originalTitle, originalPrice, quantity: 2, expectedTotal: 100_000m);

        var byCode = await env.PosOrderService.GetOrderByCodeAsync(admin, createdOrder.OrderCode);
        Assert.True(byCode.Succeeded, byCode.ErrorMessage);
        AssertSnapshotPreserved(byCode.Data!, originalIsbn, originalTitle, originalPrice, quantity: 2, expectedTotal: 100_000m);

        var allOrders = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(allOrders.Succeeded, allOrders.ErrorMessage);
        var listed = Assert.Single(allOrders.Data!);
        AssertSnapshotPreserved(listed, originalIsbn, originalTitle, originalPrice, quantity: 2, expectedTotal: 100_000m);
    }

    [Fact]
    public async Task CreateOrderAsync_ConcurrentPurchasesForLastCopy_ExactlyOneSucceeds_AndStockRemainsZero()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (_, cashierA) = await CreateAndLoginCashierAsync(env, admin, "cashier_conc_a", "Cashier Concurrency A");
        var (_, cashierB) = await CreateAndLoginCashierAsync(env, admin, "cashier_conc_b", "Cashier Concurrency B");
        var category = await CreateCategoryAsync(env, admin, "Concurrency");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-21-1", "Last Copy Book", 90_000m, initialStock: 1);

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<Domain.Contracts.Common.OperationResult<SaleOrderDto>> AttemptBuyAsync(AuthSession actor)
        {
            await startGate.Task;
            return await env.PosOrderService.CreateOrderAsync(
                actor,
                new CreateSaleOrderRequest(
                    new[] { new SaleOrderItemRequest(book.Id, 1) },
                    PaymentMethod.Cash,
                    100_000m));
        }

        var taskA = Task.Run(() => AttemptBuyAsync(cashierA));
        var taskB = Task.Run(() => AttemptBuyAsync(cashierB));
        startGate.SetResult();

        var results = await Task.WhenAll(taskA, taskB);

        Assert.Equal(1, results.Count(r => r.Succeeded));
        Assert.Equal(1, results.Count(r => !r.Succeeded));

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(0, bookAfter.Data!.StockQuantity);

        var ordersAfter = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersAfter.Succeeded);
        Assert.Single(ordersAfter.Data!);
    }

    [Fact]
    public async Task CreateOrderAsync_HighContentionConcurrentPurchases_NeverOversellsStock()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "HighContention");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-22-1", "Limited Edition Book", 120_000m, initialStock: 2);

        const int concurrentBuyers = 6;
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = Enumerable.Range(0, concurrentBuyers).Select(_ => Task.Run(async () =>
        {
            await startGate.Task;
            return await env.PosOrderService.CreateOrderAsync(
                admin,
                new CreateSaleOrderRequest(
                    new[] { new SaleOrderItemRequest(book.Id, 1) },
                    PaymentMethod.Cash,
                    120_000m));
        })).ToArray();

        startGate.SetResult();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(2, results.Count(r => r.Succeeded));
        Assert.Equal(concurrentBuyers - 2, results.Count(r => !r.Succeeded));

        var bookAfter = await env.BookService.GetBookByIdAsync(admin, book.Id);
        Assert.True(bookAfter.Succeeded);
        Assert.Equal(0, bookAfter.Data!.StockQuantity);

        var ordersAfter = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(ordersAfter.Succeeded);
        Assert.Equal(2, ordersAfter.Data!.Count);
    }

    #endregion

    #region AC-04: Querying, Filtering, Ordering & Role-Based Access

    [Fact]
    public async Task QueryMethods_WhenActorIsNull_ReturnFail()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "QueryAuth");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-23-1", "Auth Query Book", 50_000m, 10);

        var created = await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 50_000m));
        Assert.True(created.Succeeded, created.ErrorMessage);

        Assert.False((await env.PosOrderService.GetOrderByIdAsync(null, created.Data!.Id)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByCodeAsync(null, created.Data.OrderCode)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrdersAsync(null)).Succeeded);
    }

    [Fact]
    public async Task GetOrderByIdAndCode_WhenInvalidOrNotFound_ReturnFail()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);

        Assert.False((await env.PosOrderService.GetOrderByIdAsync(admin, 0)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByIdAsync(admin, -10)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByIdAsync(admin, 99999)).Succeeded);

        Assert.False((await env.PosOrderService.GetOrderByCodeAsync(admin, null!)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByCodeAsync(admin, "")).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByCodeAsync(admin, "   ")).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByCodeAsync(admin, "INV-DOES-NOT-EXIST")).Succeeded);
    }

    [Fact]
    public async Task GetOrderByCodeAsync_TrimsAndMatchesCaseInsensitively()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (_, cashier) = await CreateAndLoginCashierAsync(env, admin, "cashier_code", "Cashier Code");
        var category = await CreateCategoryAsync(env, admin, "Lookup");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-24-1", "Lookup Book", 35_000m, 10);

        var created = await env.PosOrderService.CreateOrderAsync(
            cashier,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 40_000m));
        Assert.True(created.Succeeded, created.ErrorMessage);
        var code = created.Data!.OrderCode;

        var lowerPadded = await env.PosOrderService.GetOrderByCodeAsync(admin, $"  {code.ToLowerInvariant()}  ");
        Assert.True(lowerPadded.Succeeded, lowerPadded.ErrorMessage);
        Assert.Equal(created.Data.Id, lowerPadded.Data!.Id);

        var upperPadded = await env.PosOrderService.GetOrderByCodeAsync(cashier, $"\t{code.ToUpperInvariant()} ");
        Assert.True(upperPadded.Succeeded, upperPadded.ErrorMessage);
        Assert.Equal(created.Data.Id, upperPadded.Data!.Id);
    }

    [Fact]
    public async Task GetOrdersAsync_AdminCanViewAllAndFilterByDateRangeStaffAndOrderCodeKeyword()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (_, cashierA) = await CreateAndLoginCashierAsync(env, admin, "cashier_filter_a", "Cashier Filter A");
        var (_, cashierB) = await CreateAndLoginCashierAsync(env, admin, "cashier_filter_b", "Cashier Filter B");
        var category = await CreateCategoryAsync(env, admin, "Filter");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-25-1", "Filter Book", 25_000m, 20);

        var order1 = (await env.PosOrderService.CreateOrderAsync(
            cashierA,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 25_000m))).Data!;
        await Task.Delay(1100);

        var order2 = (await env.PosOrderService.CreateOrderAsync(
            cashierB,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Card, 25_000m))).Data!;
        await Task.Delay(1100);

        var order3 = (await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.BankTransfer, 25_000m))).Data!;

        // Admin with null filter sees all orders newest-first.
        var allResult = await env.PosOrderService.GetOrdersAsync(admin, null);
        Assert.True(allResult.Succeeded, allResult.ErrorMessage);
        Assert.Equal(new[] { order3.Id, order2.Id, order1.Id }, allResult.Data!.Select(o => o.Id).ToArray());

        // Filter by StaffId.
        var byStaffB = await env.PosOrderService.GetOrdersAsync(admin, new OrderQueryFilter(StaffId: cashierB.StaffId));
        Assert.True(byStaffB.Succeeded, byStaffB.ErrorMessage);
        Assert.Equal(new[] { order2.Id }, byStaffB.Data!.Select(o => o.Id).ToArray());

        // Filter by FromUtc (inclusive).
        var fromOrder2 = await env.PosOrderService.GetOrdersAsync(admin, new OrderQueryFilter(FromUtc: order2.CreatedAtUtc));
        Assert.True(fromOrder2.Succeeded, fromOrder2.ErrorMessage);
        Assert.Equal(new[] { order3.Id, order2.Id }, fromOrder2.Data!.Select(o => o.Id).ToArray());

        // Filter by ToUtc (inclusive).
        var toOrder2 = await env.PosOrderService.GetOrdersAsync(admin, new OrderQueryFilter(ToUtc: order2.CreatedAtUtc));
        Assert.True(toOrder2.Succeeded, toOrder2.ErrorMessage);
        Assert.Equal(new[] { order2.Id, order1.Id }, toOrder2.Data!.Select(o => o.Id).ToArray());

        // Filter by OrderCodeKeyword (case-insensitive substring).
        var keyword = order2.OrderCode.Length > 2
            ? order2.OrderCode[1..].ToLowerInvariant()
            : order2.OrderCode.ToLowerInvariant();
        var byKeyword = await env.PosOrderService.GetOrdersAsync(admin, new OrderQueryFilter(OrderCodeKeyword: keyword));
        Assert.True(byKeyword.Succeeded, byKeyword.ErrorMessage);
        Assert.Contains(byKeyword.Data!, o => o.Id == order2.Id);
        Assert.All(byKeyword.Data!, o => Assert.Contains(keyword, o.OrderCode, StringComparison.OrdinalIgnoreCase));

        // Combined filter.
        var combined = await env.PosOrderService.GetOrdersAsync(
            admin,
            new OrderQueryFilter(
                FromUtc: order2.CreatedAtUtc,
                ToUtc: order2.CreatedAtUtc,
                StaffId: cashierB.StaffId,
                OrderCodeKeyword: keyword.ToUpperInvariant()));
        Assert.True(combined.Succeeded, combined.ErrorMessage);
        Assert.Equal(new[] { order2.Id }, combined.Data!.Select(o => o.Id).ToArray());

        // Non-matching keyword returns empty list.
        var noMatch = await env.PosOrderService.GetOrdersAsync(admin, new OrderQueryFilter(OrderCodeKeyword: "ZZZ-NO-MATCH-99999"));
        Assert.True(noMatch.Succeeded, noMatch.ErrorMessage);
        Assert.Empty(noMatch.Data!);
    }

    [Fact]
    public async Task QueryOrders_CashierCanOnlyViewOwnOrders_AndIsDeniedOtherStaffOrders()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (_, cashierA) = await CreateAndLoginCashierAsync(env, admin, "cashier_own_a", "Cashier Own A");
        var (_, cashierB) = await CreateAndLoginCashierAsync(env, admin, "cashier_own_b", "Cashier Own B");
        var category = await CreateCategoryAsync(env, admin, "Authorization");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-26-1", "RBAC Book", 30_000m, 20);

        var orderA = (await env.PosOrderService.CreateOrderAsync(
            cashierA,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 30_000m))).Data!;
        var orderB = (await env.PosOrderService.CreateOrderAsync(
            cashierB,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 30_000m))).Data!;
        var orderAdmin = (await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 30_000m))).Data!;

        // Cashier A can view own order by Id and Code.
        Assert.True((await env.PosOrderService.GetOrderByIdAsync(cashierA, orderA.Id)).Succeeded);
        Assert.True((await env.PosOrderService.GetOrderByCodeAsync(cashierA, orderA.OrderCode)).Succeeded);

        // Cashier A is denied Cashier B's and Admin's orders by Id and Code.
        Assert.False((await env.PosOrderService.GetOrderByIdAsync(cashierA, orderB.Id)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByCodeAsync(cashierA, orderB.OrderCode)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByIdAsync(cashierA, orderAdmin.Id)).Succeeded);
        Assert.False((await env.PosOrderService.GetOrderByCodeAsync(cashierA, orderAdmin.OrderCode)).Succeeded);

        // Cashier A GetOrdersAsync with null, StaffId == null, or StaffId == self returns only own orders.
        var listWithNullFilter = await env.PosOrderService.GetOrdersAsync(cashierA, null);
        Assert.True(listWithNullFilter.Succeeded, listWithNullFilter.ErrorMessage);
        Assert.Equal(new[] { orderA.Id }, listWithNullFilter.Data!.Select(o => o.Id).ToArray());

        var listWithNullStaffId = await env.PosOrderService.GetOrdersAsync(cashierA, new OrderQueryFilter(StaffId: null));
        Assert.True(listWithNullStaffId.Succeeded, listWithNullStaffId.ErrorMessage);
        Assert.Equal(new[] { orderA.Id }, listWithNullStaffId.Data!.Select(o => o.Id).ToArray());

        var listWithOwnStaffId = await env.PosOrderService.GetOrdersAsync(cashierA, new OrderQueryFilter(StaffId: cashierA.StaffId));
        Assert.True(listWithOwnStaffId.Succeeded, listWithOwnStaffId.ErrorMessage);
        Assert.Equal(new[] { orderA.Id }, listWithOwnStaffId.Data!.Select(o => o.Id).ToArray());

        // Cashier A querying another staff's StaffId is denied.
        var listOtherCashier = await env.PosOrderService.GetOrdersAsync(cashierA, new OrderQueryFilter(StaffId: cashierB.StaffId));
        Assert.False(listOtherCashier.Succeeded);

        var listAdminOrders = await env.PosOrderService.GetOrdersAsync(cashierA, new OrderQueryFilter(StaffId: admin.StaffId));
        Assert.False(listAdminOrders.Succeeded);

        // Admin can access all orders by Id and Code.
        Assert.True((await env.PosOrderService.GetOrderByIdAsync(admin, orderA.Id)).Succeeded);
        Assert.True((await env.PosOrderService.GetOrderByIdAsync(admin, orderB.Id)).Succeeded);
        Assert.True((await env.PosOrderService.GetOrderByCodeAsync(admin, orderB.OrderCode)).Succeeded);
    }

    [Fact]
    public async Task GetOrdersAsync_SortsByCreatedAtDescendingThenIdDescending()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "Sorting");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-27-1", "Sorting Book", 15_000m, 20);

        var o1 = (await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 15_000m))).Data!;
        var o2 = (await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 15_000m))).Data!;
        var o3 = (await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 15_000m))).Data!;

        var listed = await env.PosOrderService.GetOrdersAsync(admin);
        Assert.True(listed.Succeeded, listed.ErrorMessage);
        Assert.Equal(new[] { o3.Id, o2.Id, o1.Id }, listed.Data!.Select(o => o.Id).ToArray());
        Assert.True(listed.Data![0].CreatedAtUtc >= listed.Data[1].CreatedAtUtc);
        Assert.True(listed.Data[1].CreatedAtUtc >= listed.Data[2].CreatedAtUtc);
    }

    #endregion

    #region AC-05: Receipt Formatting (FormatReceiptTextAsync)

    [Fact]
    public async Task FormatReceiptTextAsync_EnforcesAuthorizationAndNotFound()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (_, cashierA) = await CreateAndLoginCashierAsync(env, admin, "cashier_rcpt_a", "Cashier Receipt A");
        var (_, cashierB) = await CreateAndLoginCashierAsync(env, admin, "cashier_rcpt_b", "Cashier Receipt B");
        var category = await CreateCategoryAsync(env, admin, "Receipts");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-28-1", "Receipt Auth Book", 50_000m, 10);

        var orderA = (await env.PosOrderService.CreateOrderAsync(
            cashierA,
            new CreateSaleOrderRequest(new[] { new SaleOrderItemRequest(book.Id, 1) }, PaymentMethod.Cash, 50_000m))).Data!;

        Assert.False((await env.PosOrderService.FormatReceiptTextAsync(null, orderA.Id)).Succeeded);
        Assert.False((await env.PosOrderService.FormatReceiptTextAsync(admin, 0)).Succeeded);
        Assert.False((await env.PosOrderService.FormatReceiptTextAsync(admin, -1)).Succeeded);
        Assert.False((await env.PosOrderService.FormatReceiptTextAsync(admin, 99999)).Succeeded);
        Assert.False((await env.PosOrderService.FormatReceiptTextAsync(cashierB, orderA.Id)).Succeeded);

        var ownReceipt = await env.PosOrderService.FormatReceiptTextAsync(cashierA, orderA.Id);
        Assert.True(ownReceipt.Succeeded, ownReceipt.ErrorMessage);
        Assert.False(string.IsNullOrWhiteSpace(ownReceipt.Data));

        var adminReceipt = await env.PosOrderService.FormatReceiptTextAsync(admin, orderA.Id);
        Assert.True(adminReceipt.Succeeded, adminReceipt.ErrorMessage);
        Assert.False(string.IsNullOrWhiteSpace(adminReceipt.Data));
    }

    [Fact]
    public async Task FormatReceiptTextAsync_WithCustomerName_ContainsAllRequiredOrderDetails()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var (_, cashier) = await CreateAndLoginCashierAsync(env, admin, "cashier_rcpt_full", "Pham Minh Thu");
        var category = await CreateCategoryAsync(env, admin, "ReceiptDetail");
        var book1 = await CreateBookAsync(env, admin, category.Id, "978-0-100000-29-1", "Domain Driven Design", 100_000m, 10);
        var book2 = await CreateBookAsync(env, admin, category.Id, "978-0-100000-29-2", "Refactoring Edition 2", 50_000m, 10);

        // Subtotal = 2*100,000 + 3*50,000 = 350,000; Discount 10% = 35,000; Total = 315,000; Paid = 400,000; Change = 85,000
        var order = (await env.PosOrderService.CreateOrderAsync(
            cashier,
            new CreateSaleOrderRequest(
                new[]
                {
                    new SaleOrderItemRequest(book1.Id, 2),
                    new SaleOrderItemRequest(book2.Id, 3)
                },
                PaymentMethod.BankTransfer,
                AmountPaid: 400_000m,
                DiscountPercent: 10m,
                CustomerName: "Hoang Thi Khach Hang"))).Data!;

        var receiptResult = await env.PosOrderService.FormatReceiptTextAsync(cashier, order.Id);
        Assert.True(receiptResult.Succeeded, receiptResult.ErrorMessage);
        var receipt = receiptResult.Data!;
        Assert.False(string.IsNullOrWhiteSpace(receipt));

        Assert.Contains(order.OrderCode, receipt);
        Assert.Contains(order.StaffName, receipt);
        Assert.Contains("Hoang Thi Khach Hang", receipt);
        Assert.Contains("Domain Driven Design", receipt);
        Assert.Contains("Refactoring Edition 2", receipt);
        Assert.Contains("2", receipt);
        Assert.Contains("3", receipt);
        Assert.Contains(order.PaymentMethod.ToString(), receipt, StringComparison.OrdinalIgnoreCase);

        AssertReceiptContainsAmount(receipt, order.Subtotal, nameof(order.Subtotal));
        AssertReceiptContainsAmount(receipt, order.TotalAmount, nameof(order.TotalAmount));
        AssertReceiptContainsAmount(receipt, order.AmountPaid, nameof(order.AmountPaid));
        AssertReceiptContainsAmount(receipt, order.ChangeAmount, nameof(order.ChangeAmount));
    }

    [Fact]
    public async Task FormatReceiptTextAsync_WithoutCustomerName_SucceedsAndContainsRequiredFields()
    {
        await using var scope = new TempSqliteScope();
        await using var env = scope.CreateEnvironment();
        await env.InitializeAsync();

        var admin = await LoginAdminAsync(env);
        var category = await CreateCategoryAsync(env, admin, "WalkInReceipt");
        var book = await CreateBookAsync(env, admin, category.Id, "978-0-100000-30-1", "Pragmatic Programmer", 120_000m, 10);

        var order = (await env.PosOrderService.CreateOrderAsync(
            admin,
            new CreateSaleOrderRequest(
                new[] { new SaleOrderItemRequest(book.Id, 2) },
                PaymentMethod.Cash,
                AmountPaid: 300_000m,
                DiscountPercent: 0m,
                CustomerName: null))).Data!;

        var receiptResult = await env.PosOrderService.FormatReceiptTextAsync(admin, order.Id);
        Assert.True(receiptResult.Succeeded, receiptResult.ErrorMessage);
        var receipt = receiptResult.Data!;
        Assert.False(string.IsNullOrWhiteSpace(receipt));

        Assert.Contains(order.OrderCode, receipt);
        Assert.Contains(order.StaffName, receipt);
        Assert.Contains("Pragmatic Programmer", receipt);
        Assert.Contains("2", receipt);
        Assert.Contains(PaymentMethod.Cash.ToString(), receipt, StringComparison.OrdinalIgnoreCase);

        AssertReceiptContainsAmount(receipt, order.Subtotal, nameof(order.Subtotal));
        AssertReceiptContainsAmount(receipt, order.TotalAmount, nameof(order.TotalAmount));
        AssertReceiptContainsAmount(receipt, order.AmountPaid, nameof(order.AmountPaid));
        AssertReceiptContainsAmount(receipt, order.ChangeAmount, nameof(order.ChangeAmount));
    }

    #endregion

    #region Test Helpers

    private static async Task<AuthSession> LoginAdminAsync(IBookstorePosEnvironment env)
    {
        var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);
        return login.Session!;
    }

    private static async Task<(StaffDto Staff, AuthSession Session)> CreateAndLoginCashierAsync(
        IBookstorePosEnvironment env,
        AuthSession admin,
        string username,
        string fullName,
        string password = "Cashier@123")
    {
        var created = await env.StaffService.CreateStaffAsync(
            admin,
            new CreateStaffRequest(username, password, fullName, UserRole.Cashier));
        Assert.True(created.Succeeded, created.ErrorMessage);
        Assert.NotNull(created.Data);

        var login = await env.AuthService.LoginAsync(new LoginRequest(username, password));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);

        return (created.Data!, login.Session!);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(
        IBookstorePosEnvironment env,
        AuthSession admin,
        string name)
    {
        var result = await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest(name));
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private static async Task<BookDto> CreateBookAsync(
        IBookstorePosEnvironment env,
        AuthSession admin,
        int categoryId,
        string isbn,
        string title,
        decimal unitPrice,
        int initialStock,
        int lowStockThreshold = 5)
    {
        var result = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest(
                Isbn: isbn,
                Title: title,
                Author: "Test Author",
                CategoryId: categoryId,
                UnitPrice: unitPrice,
                InitialStock: initialStock,
                LowStockThreshold: lowStockThreshold,
                Publisher: "Test Publisher"));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private static void AssertSnapshotPreserved(
        SaleOrderDto order,
        string expectedIsbn,
        string expectedTitle,
        decimal expectedUnitPrice,
        int quantity,
        decimal expectedTotal)
    {
        var item = Assert.Single(order.Items);
        Assert.Equal(expectedIsbn, item.Isbn);
        Assert.Equal(expectedTitle, item.Title);
        Assert.Equal(expectedUnitPrice, item.UnitPrice);
        Assert.Equal(quantity, item.Quantity);
        Assert.Equal(expectedTotal, item.LineTotal);
        Assert.Equal(expectedTotal, order.Subtotal);
        Assert.Equal(expectedTotal, order.TotalAmount);
    }

    private static void AssertReceiptContainsAmount(string receipt, decimal amount, string fieldName)
    {
        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        var candidates = new[]
        {
            amount.ToString("N0", CultureInfo.InvariantCulture),
            amount.ToString("N2", CultureInfo.InvariantCulture),
            amount.ToString("F0", CultureInfo.InvariantCulture),
            amount.ToString("F2", CultureInfo.InvariantCulture),
            amount.ToString("G29", CultureInfo.InvariantCulture),
            amount.ToString("N0", viCulture),
            amount.ToString("N2", viCulture),
            amount.ToString("F2", viCulture)
        };

        Assert.True(
            candidates.Any(c => receipt.Contains(c, StringComparison.Ordinal)),
            $"Expected receipt to contain formatted {fieldName} ({amount}), but it did not.\nReceipt:\n{receipt}");
    }

    private sealed class TempSqliteScope : IAsyncDisposable
    {
        public string DbPath { get; } = Path.Combine(Path.GetTempPath(), $"bookstore-pos-feat03-{Guid.NewGuid():N}.db");

        public IBookstorePosEnvironment CreateEnvironment() =>
            PosModuleFactory.CreateForSqlite($"Data Source={DbPath}");

        public ValueTask DisposeAsync()
        {
            TryDeleteFile(DbPath);
            TryDeleteFile($"{DbPath}-wal");
            TryDeleteFile($"{DbPath}-shm");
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
            catch (IOException)
            {
                // Ignore transient file locks on Windows during test cleanup.
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore transient file locks on Windows during test cleanup.
            }
        }
    }

    #endregion
}
