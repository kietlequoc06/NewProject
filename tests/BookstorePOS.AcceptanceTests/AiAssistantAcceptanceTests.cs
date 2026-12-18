using System.Net.Http;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;

namespace BookstorePOS.AcceptanceTests;

public sealed class AiAssistantAcceptanceTests
{
    private const string DefaultAdminUsername = "admin";
    private const string DefaultAdminPassword = "Admin@123";

    #region Factory Validation

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateForSqlite_WithNullOrWhitespaceConnectionString_ThrowsArgumentException(string? connectionString)
    {
        var ex = Assert.Throws<ArgumentException>(() => AiModuleFactory.CreateForSqlite(connectionString!));
        Assert.Equal("connectionString", ex.ParamName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CreateForSqliteFromEnvironment_WithNullOrWhitespaceConnectionString_ThrowsArgumentException(string? connectionString)
    {
        var ex = Assert.Throws<ArgumentException>(() => AiModuleFactory.CreateForSqliteFromEnvironment(connectionString!));
        Assert.Equal("connectionString", ex.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5000)]
    public void CreateForSqlite_WithNonPositiveTimeout_ThrowsArgumentOutOfRangeException(int timeoutMs)
    {
        var dbPath = CreateTempDbPath();
        try
        {
            var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
                AiModuleFactory.CreateForSqlite($"Data Source={dbPath}", null, TimeSpan.FromMilliseconds(timeoutMs)));
            Assert.Equal("aiTimeout", ex.ParamName);
        }
        finally
        {
            DeleteTempDb(dbPath);
        }
    }

    #endregion

    #region AC-01: Authorization & Input Validation

    [Fact]
    public async Task RecommendBooksAsync_WhenActorIsNull_ReturnsFail()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var result = await env.AiAssistantService.RecommendBooksAsync(null, new BookRecommendationRequest());

            Assert.False(result.Succeeded);
            Assert.Null(result.Data);
            Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_AllowsBothAdminAndCashier()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier_ai_01");
            var category = await CreateCategoryAsync(env, admin, "Kỹ thuật");
            await CreateBookAsync(env, admin, "978-0001-0001", "Clean Code", "Robert C. Martin", category.Id, 150_000m, 10);

            var adminResult = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());
            var cashierResult = await env.AiAssistantService.RecommendBooksAsync(cashier, new BookRecommendationRequest());

            Assert.True(adminResult.Succeeded);
            Assert.NotNull(adminResult.Data);
            Assert.NotEmpty(adminResult.Data!.Recommendations);

            Assert.True(cashierResult.Succeeded);
            Assert.NotNull(cashierResult.Data);
            Assert.NotEmpty(cashierResult.Data!.Recommendations);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    [InlineData(100)]
    public async Task RecommendBooksAsync_WhenMaxResultsOutOfRange_ReturnsFail(int invalidMaxResults)
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(MaxResults: invalidMaxResults));

            Assert.False(result.Succeeded);
            Assert.Null(result.Data);
            Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public async Task RecommendBooksAsync_WhenMaxResultsAtValidBoundaries_Succeeds(int validMaxResults)
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var category = await CreateCategoryAsync(env, admin, "Công nghệ");
            await CreateBookAsync(env, admin, "978-0001-0010", "Sách A", "Tác giả A", category.Id, 100_000m, 5);
            await CreateBookAsync(env, admin, "978-0001-0011", "Sách B", "Tác giả B", category.Id, 120_000m, 5);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(MaxResults: validMaxResults));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.True(result.Data!.Recommendations.Count <= validMaxResults);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenRequestIsNull_UsesDefaultMaxResults5AndOnlyInStockTrue()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var category = await CreateCategoryAsync(env, admin, "Khoa học");

            for (var i = 1; i <= 7; i++)
            {
                await CreateBookAsync(env, admin, $"978-0001-010{i}", $"Sách còn hàng {i}", $"Tác giả {i}", category.Id, 100_000m, 5);
            }

            var outOfStock = await CreateBookAsync(env, admin, "978-0001-0199", "Sách hết hàng", "Tác giả X", category.Id, 100_000m, 0);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, request: null);

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(5, result.Data!.Recommendations.Count);
            Assert.DoesNotContain(result.Data.Recommendations, r => r.BookId == outOfStock.Id);
            Assert.All(result.Data.Recommendations, r => Assert.True(r.StockQuantity > 0));
        });
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_WhenActorIsNullOrCashier_ReturnsFail()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier_trend_01");

            var nullResult = await env.AiAssistantService.GetSalesTrendSummaryAsync(null, new SalesTrendRequest());
            var cashierResult = await env.AiAssistantService.GetSalesTrendSummaryAsync(cashier, new SalesTrendRequest());

            Assert.False(nullResult.Succeeded);
            Assert.Null(nullResult.Data);
            Assert.False(string.IsNullOrWhiteSpace(nullResult.ErrorMessage));

            Assert.False(cashierResult.Succeeded);
            Assert.Null(cashierResult.Data);
            Assert.False(string.IsNullOrWhiteSpace(cashierResult.ErrorMessage));
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(21)]
    [InlineData(50)]
    public async Task GetSalesTrendSummaryAsync_WhenTopCountOutOfRange_ReturnsFail(int invalidTopCount)
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(TopCount: invalidTopCount));

            Assert.False(result.Succeeded);
            Assert.Null(result.Data);
            Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public async Task GetSalesTrendSummaryAsync_WhenTopCountAtValidBoundaries_Succeeds(int validTopCount)
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(TopCount: validTopCount));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
        });
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_WhenFromUtcGreaterThanToUtc_ReturnsFail()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var now = DateTime.UtcNow;

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(FromUtc: now.AddHours(1), ToUtc: now));

            Assert.False(result.Succeeded);
            Assert.Null(result.Data);
            Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
        });
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_WhenRequestIsNull_UsesDefaultTopCount5()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var category = await CreateCategoryAsync(env, admin, "Văn học");

            for (var i = 1; i <= 6; i++)
            {
                var book = await CreateBookAsync(env, admin, $"978-0001-020{i}", $"Tiểu thuyết {i}", $"Tác giả {i}", category.Id, 80_000m, 20);
                await CreateOrderAsync(env, admin, (book, i));
            }

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, request: null);

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(6, result.Data!.TotalOrders);
            Assert.Equal(5, result.Data.TopSellingBooks.Count);
        });
    }

    #endregion

    #region AC-02: Candidate Filtering, Gemini AI & Anti-Hallucination Guardrail

    [Fact]
    public async Task RecommendBooksAsync_WhenNoEligibleCandidatesExist_ReturnsEmptyWithoutCallingAiClient()
    {
        var fakeAi = FakeAiTextGenerationClient.FromStaticResponse("""{"summary":"unused","recommendations":[]}""");

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var category = await CreateCategoryAsync(env, admin, "Kỹ năng");

            var inCartBook = await CreateBookAsync(env, admin, "978-0002-0001", "Đang trong giỏ", "Tác giả A", category.Id, 100_000m, 5);
            var outOfStockBook = await CreateBookAsync(env, admin, "978-0002-0002", "Hết hàng", "Tác giả B", category.Id, 100_000m, 0);
            var inactiveBook = await CreateBookAsync(env, admin, "978-0002-0003", "Ngừng bán", "Tác giả C", category.Id, 100_000m, 10);
            var deactivate = await env.BookService.SetBookActiveAsync(admin, inactiveBook.Id, false);
            Assert.True(deactivate.Succeeded);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(
                    CartBookIds: new[] { inCartBook.Id },
                    OnlyInStock: true));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Empty(result.Data!.Recommendations);
            Assert.Equal(0, fakeAi.CallCount);
            Assert.NotEqual(0, outOfStockBook.Id);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenAiReturnsValidJson_ReturnsGeminiSourceWithDbMetadataAndPromptContext()
    {
        BookDto? cartBook = null;
        BookDto? rec1 = null;
        BookDto? rec2 = null;
        BookDto? rec3 = null;

        var fakeAi = FakeAiTextGenerationClient.FromDelegate((prompt, ct) =>
        {
            var json = $$"""
            {
              "summary": "Gợi ý các sách lập trình phù hợp nhất cho khách.",
              "recommendations": [
                { "bookId": {{rec1!.Id}}, "reason": "Bổ sung thực hành kiến trúc sạch", "score": 0.96 },
                { "bookId": {{rec2!.Id}}, "reason": "   ", "score": 0.85 },
                { "bookId": {{rec3!.Id}}, "reason": "Mục thứ 3 bị cắt theo MaxResults", "score": 0.70 }
              ]
            }
            """;
            return Task.FromResult(json);
        });

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier_gemini_01");
            var cat = await CreateCategoryAsync(env, admin, "Lập trình");

            cartBook = await CreateBookAsync(env, admin, "978-0002-0101", "Clean Code", "Robert C. Martin", cat.Id, 210_000m, 12);
            rec1 = await CreateBookAsync(env, admin, "978-0002-0102", "Clean Architecture", "Robert C. Martin", cat.Id, 250_000m, 8);
            rec2 = await CreateBookAsync(env, admin, "978-0002-0103", "Domain-Driven Design", "Eric Evans", cat.Id, 320_000m, 4);
            rec3 = await CreateBookAsync(env, admin, "978-0002-0104", "Refactoring", "Martin Fowler", cat.Id, 280_000m, 6);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                cashier,
                new BookRecommendationRequest(
                    CartBookIds: new[] { cartBook.Id },
                    CustomerInterest: "kiến trúc phần mềm",
                    MaxResults: 2,
                    OnlyInStock: true));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);

            var data = result.Data!;
            Assert.Equal(RecommendationSource.GeminiAi, data.Source);
            Assert.False(data.UsedFallback);
            Assert.Null(data.FallbackReason);
            Assert.False(string.IsNullOrWhiteSpace(data.Summary));
            Assert.Equal(1, fakeAi.CallCount);

            // Verify prompt includes cart context, customer interest, and eligible candidates
            Assert.NotNull(fakeAi.LastPrompt);
            Assert.Contains("Clean Code", fakeAi.LastPrompt!, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("kiến trúc phần mềm", fakeAi.LastPrompt!, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Clean Architecture", fakeAi.LastPrompt!, StringComparison.OrdinalIgnoreCase);

            // Verify MaxResults = 2 is enforced and DB metadata is accurate
            Assert.Equal(2, data.Recommendations.Count);

            var first = data.Recommendations[0];
            Assert.Equal(rec1.Id, first.BookId);
            Assert.Equal(rec1.Isbn, first.Isbn);
            Assert.Equal(rec1.Title, first.Title);
            Assert.Equal(rec1.Author, first.Author);
            Assert.Equal("Lập trình", first.CategoryName);
            Assert.Equal(250_000m, first.UnitPrice);
            Assert.Equal(8, first.StockQuantity);
            Assert.Equal("Bổ sung thực hành kiến trúc sạch", first.Reason);

            // Empty AI reason must be replaced with a non-empty default reason
            var second = data.Recommendations[1];
            Assert.Equal(rec2.Id, second.BookId);
            Assert.Equal(rec2.Isbn, second.Isbn);
            Assert.False(string.IsNullOrWhiteSpace(second.Reason));
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenAiReturnsMarkdownWrappedJson_ParsesSuccessfully()
    {
        BookDto? validBook = null;
        var fakeAi = FakeAiTextGenerationClient.FromDelegate((_, _) =>
            Task.FromResult($$"""
            ```json
            {
              "summary": "Gợi ý được bọc trong khối markdown.",
              "recommendations": [
                { "bookId": {{validBook!.Id}}, "reason": "Phù hợp nhu cầu học thuật", "score": 0.92 }
              ]
            }
            ```
            """));

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Toán học");
            validBook = await CreateBookAsync(env, admin, "978-0002-0201", "Giải tích ứng dụng", "Nguyễn Văn A", cat.Id, 145_000m, 9);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(CustomerInterest: "toán học", MaxResults: 3));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(RecommendationSource.GeminiAi, result.Data!.Source);
            Assert.False(result.Data.UsedFallback);
            Assert.Null(result.Data.FallbackReason);

            var item = Assert.Single(result.Data.Recommendations);
            Assert.Equal(validBook.Id, item.BookId);
            Assert.Equal("Phù hợp nhu cầu học thuật", item.Reason);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_AntiHallucination_FiltersHallucinatedInactiveOutOfStockCartAndDuplicateIds()
    {
        BookDto? bookInCart = null;
        BookDto? bookOutOfStock = null;
        BookDto? bookInactive = null;
        BookDto? bookValid = null;

        var fakeAi = FakeAiTextGenerationClient.FromDelegate((_, _) =>
            Task.FromResult($$"""
            {
              "summary": "Danh sách có lẫn sách bịa và không hợp lệ.",
              "recommendations": [
                { "bookId": 99999, "reason": "Sách bịa không tồn tại", "score": 0.99 },
                { "bookId": {{bookInactive!.Id}}, "reason": "Sách đã ngừng bán", "score": 0.97 },
                { "bookId": {{bookOutOfStock!.Id}}, "reason": "Sách đã hết hàng", "score": 0.95 },
                { "bookId": {{bookInCart!.Id}}, "reason": "Sách đã có sẵn trong giỏ", "score": 0.93 },
                { "bookId": {{bookValid!.Id}}, "reason": "Gợi ý hợp lệ duy nhất", "score": 0.90 },
                { "bookId": {{bookValid!.Id}}, "reason": "Trùng lặp bookId", "score": 0.80 }
              ]
            }
            """));

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Công nghệ thông tin");

            bookInCart = await CreateBookAsync(env, admin, "978-0002-0301", "Sách Trong Giỏ", "Author 1", cat.Id, 110_000m, 10);
            bookOutOfStock = await CreateBookAsync(env, admin, "978-0002-0302", "Sách Hết Hàng", "Author 2", cat.Id, 120_000m, 0);
            bookInactive = await CreateBookAsync(env, admin, "978-0002-0303", "Sách Ngừng Bán", "Author 3", cat.Id, 130_000m, 10);
            bookValid = await CreateBookAsync(env, admin, "978-0002-0304", "Sách Hợp Lệ", "Author 4", cat.Id, 140_000m, 7);

            Assert.True((await env.BookService.SetBookActiveAsync(admin, bookInactive.Id, false)).Succeeded);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(
                    CartBookIds: new[] { bookInCart.Id },
                    MaxResults: 5,
                    OnlyInStock: true));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(RecommendationSource.GeminiAi, result.Data!.Source);
            Assert.False(result.Data.UsedFallback);
            Assert.Null(result.Data.FallbackReason);

            var only = Assert.Single(result.Data.Recommendations);
            Assert.Equal(bookValid.Id, only.BookId);
            Assert.Equal(bookValid.Isbn, only.Isbn);
            Assert.Equal(bookValid.Title, only.Title);
            Assert.Equal(bookValid.Author, only.Author);
            Assert.Equal(bookValid.UnitPrice, only.UnitPrice);
            Assert.Equal(7, only.StockQuantity);
            Assert.Equal("Gợi ý hợp lệ duy nhất", only.Reason);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenOnlyInStockIsFalse_AllowsActiveZeroStockBookButExcludesInactiveAndCartBooks()
    {
        BookDto? bookOutOfStock = null;
        BookDto? bookInactive = null;
        BookDto? bookInCart = null;

        var fakeAi = FakeAiTextGenerationClient.FromDelegate((_, _) =>
            Task.FromResult($$"""
            {
              "summary": "Gợi ý bao gồm cả sách tạm hết hàng.",
              "recommendations": [
                { "bookId": {{bookInactive!.Id}}, "reason": "Không hoạt động", "score": 0.99 },
                { "bookId": {{bookInCart!.Id}}, "reason": "Trong giỏ", "score": 0.98 },
                { "bookId": {{bookOutOfStock!.Id}}, "reason": "Sách sắp về hàng nhưng rất phù hợp", "score": 0.91 }
              ]
            }
            """));

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Kinh tế");

            bookOutOfStock = await CreateBookAsync(env, admin, "978-0002-0401", "Sách Tạm Hết", "Author A", cat.Id, 160_000m, 0);
            bookInactive = await CreateBookAsync(env, admin, "978-0002-0402", "Sách Đã Ẩn", "Author B", cat.Id, 160_000m, 5);
            bookInCart = await CreateBookAsync(env, admin, "978-0002-0403", "Sách Trong Giỏ", "Author C", cat.Id, 160_000m, 5);

            Assert.True((await env.BookService.SetBookActiveAsync(admin, bookInactive.Id, false)).Succeeded);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(
                    CartBookIds: new[] { bookInCart.Id },
                    MaxResults: 5,
                    OnlyInStock: false));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(RecommendationSource.GeminiAi, result.Data!.Source);
            Assert.False(result.Data.UsedFallback);

            var rec = Assert.Single(result.Data.Recommendations);
            Assert.Equal(bookOutOfStock.Id, rec.BookId);
            Assert.Equal(0, rec.StockQuantity);
        });

        // Also verify OnlyInStock = false in LocalFallback mode
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Kinh tế");

            var outOfStock = await CreateBookAsync(env, admin, "978-0002-0411", "Sách Hết Hàng Local", "Author A", cat.Id, 160_000m, 0);
            var inactive = await CreateBookAsync(env, admin, "978-0002-0412", "Sách Ẩn Local", "Author B", cat.Id, 160_000m, 5);
            Assert.True((await env.BookService.SetBookActiveAsync(admin, inactive.Id, false)).Succeeded);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(MaxResults: 5, OnlyInStock: false));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(RecommendationSource.LocalFallback, result.Data!.Source);
            var rec = Assert.Single(result.Data.Recommendations);
            Assert.Equal(outOfStock.Id, rec.BookId);
            Assert.Equal(0, rec.StockQuantity);
        });
    }

    #endregion

    #region AC-03: Automatic Local Fallback & CancellationToken

    [Fact]
    public async Task RecommendBooksAsync_WhenAiClientIsNull_FallsBackToLocal()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Lập trình");
            var book = await CreateBookAsync(env, admin, "978-0003-0001", "C# in Depth", "Jon Skeet", cat.Id, 260_000m, 6);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: book.Id);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenAiClientIsNotConfigured_FallsBackToLocalWithoutCallingClient()
    {
        var unconfiguredClient = FakeAiTextGenerationClient.Unconfigured();

        await RunWithEnvironmentAsync(unconfiguredClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Lập trình");
            var book = await CreateBookAsync(env, admin, "978-0003-0002", "CLR via C#", "Jeffrey Richter", cat.Id, 300_000m, 4);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: book.Id);
            Assert.Equal(0, unconfiguredClient.CallCount);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenAiClientThrowsHttpRequestException_FallsBackToLocal()
    {
        var failingClient = FakeAiTextGenerationClient.Throwing(new HttpRequestException("Simulated network outage"));

        await RunWithEnvironmentAsync(failingClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Kinh doanh");
            var book = await CreateBookAsync(env, admin, "978-0003-0003", "Khởi nghiệp tinh gọn", "Eric Ries", cat.Id, 175_000m, 10);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: book.Id);
            Assert.Equal(1, failingClient.CallCount);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenAiClientThrowsInvalidOperationOrTimeoutException_FallsBackToLocal()
    {
        var apiErrorClient = FakeAiTextGenerationClient.Throwing(new InvalidOperationException("Gemini 500 error"));
        await RunWithEnvironmentAsync(apiErrorClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Tâm lý");
            var book = await CreateBookAsync(env, admin, "978-0003-0004", "Tư duy nhanh và chậm", "Daniel Kahneman", cat.Id, 230_000m, 8);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: book.Id);
        });

        var timeoutExClient = FakeAiTextGenerationClient.Throwing(new TimeoutException("Gateway timed out"));
        await RunWithEnvironmentAsync(timeoutExClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Tâm lý");
            var book = await CreateBookAsync(env, admin, "978-0003-0005", "Nghệ thuật tư duy rõ ràng", "Rolf Dobelli", cat.Id, 150_000m, 8);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: book.Id);
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json at all")]
    [InlineData("{ \"recommendations\": [ broken }")]
    public async Task RecommendBooksAsync_WhenAiReturnsEmptyOrMalformedJson_FallsBackToLocal(string badResponse)
    {
        var badClient = FakeAiTextGenerationClient.FromStaticResponse(badResponse);

        await RunWithEnvironmentAsync(badClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Khoa học");
            var book = await CreateBookAsync(env, admin, "978-0003-0006", "Lược sử thời gian", "Stephen Hawking", cat.Id, 190_000m, 9);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: book.Id);
            Assert.Equal(1, badClient.CallCount);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenAiReturnsOnlyHallucinatedBookIds_FallsBackToLocal()
    {
        var hallucinatingClient = FakeAiTextGenerationClient.FromStaticResponse("""
        {
          "summary": "Gợi ý toàn sách không có trong kho.",
          "recommendations": [
            { "bookId": 88888, "reason": "Sách ảo 1", "score": 0.99 },
            { "bookId": 99999, "reason": "Sách ảo 2", "score": 0.95 }
          ]
        }
        """);

        await RunWithEnvironmentAsync(hallucinatingClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Lịch sử");
            var realBook = await CreateBookAsync(env, admin, "978-0003-0007", "Sapiens: Lược sử loài người", "Yuval Noah Harari", cat.Id, 240_000m, 11);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: realBook.Id);
            Assert.Equal(1, hallucinatingClient.CallCount);
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenAiExceedsConfiguredTimeout_FallsBackToLocal()
    {
        var slowClient = FakeAiTextGenerationClient.Delayed(TimeSpan.FromSeconds(5), """{"summary":"too slow","recommendations":[]}""");

        await RunWithEnvironmentAsync(slowClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Kỹ năng");
            var book = await CreateBookAsync(env, admin, "978-0003-0008", "Atomic Habits", "James Clear", cat.Id, 185_000m, 7);

            var result = await env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest());

            AssertLocalFallbackSucceeded(result, expectedBookId: book.Id);
            Assert.Equal(1, slowClient.CallCount);
        }, aiTimeout: TimeSpan.FromMilliseconds(150));
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenCallerCancelsTokenBeforeCall_ThrowsOperationCanceledException()
    {
        var fakeAi = FakeAiTextGenerationClient.FromStaticResponse("""{"summary":"ok","recommendations":[]}""");

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Lập trình");
            await CreateBookAsync(env, admin, "978-0003-0009", "Design Patterns", "GoF", cat.Id, 290_000m, 5);

            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest(), cts.Token));
        });
    }

    [Fact]
    public async Task RecommendBooksAsync_WhenCallerCancelsTokenInFlight_ThrowsOperationCanceledInsteadOfFallback()
    {
        var slowClient = FakeAiTextGenerationClient.Delayed(TimeSpan.FromSeconds(5), """{"summary":"late","recommendations":[]}""");

        await RunWithEnvironmentAsync(slowClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Lập trình");
            await CreateBookAsync(env, admin, "978-0003-0010", "Effective C#", "Bill Wagner", cat.Id, 220_000m, 5);

            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                env.AiAssistantService.RecommendBooksAsync(admin, new BookRecommendationRequest(), cts.Token));
        }, aiTimeout: TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_WhenCallerCancelsTokenBeforeOrDuringCall_ThrowsOperationCanceledException()
    {
        var slowClient = FakeAiTextGenerationClient.Delayed(TimeSpan.FromSeconds(5), "Insight chậm");

        await RunWithEnvironmentAsync(slowClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Lập trình");
            var book = await CreateBookAsync(env, admin, "978-0003-0011", "Async in C#", "Alex Davies", cat.Id, 180_000m, 10);
            await CreateOrderAsync(env, admin, (book, 1));

            using (var preCanceled = new CancellationTokenSource())
            {
                preCanceled.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest(), preCanceled.Token));
            }

            using (var inFlightCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100)))
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest(), inFlightCts.Token));
            }
        }, aiTimeout: TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task LocalFallback_Signal1_CoOccurrenceInSaleHistoryRanksHighestAndExcludesCartBook()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cashier = await CreateAndLoginCashierAsync(env, admin, "cashier_cooc");

            // Use distinct categories & authors so Signal 1 (Co-occurrence) is isolated
            var cat1 = await CreateCategoryAsync(env, admin, "Thể loại 1");
            var cat2 = await CreateCategoryAsync(env, admin, "Thể loại 2");
            var cat3 = await CreateCategoryAsync(env, admin, "Thể loại 3");

            var bookA = await CreateBookAsync(env, admin, "978-0003-0101", "Sách Giỏ Hàng A", "Author A", cat1.Id, 100_000m, 20);
            var bookB = await CreateBookAsync(env, admin, "978-0003-0102", "Sách Mua Kèm B", "Author B", cat2.Id, 100_000m, 20);
            var bookC = await CreateBookAsync(env, admin, "978-0003-0103", "Sách Không Liên Quan C", "Author C", cat3.Id, 100_000m, 20);

            // 3 orders buying Book A + Book B together
            for (var i = 0; i < 3; i++)
            {
                await CreateOrderAsync(env, cashier, (bookA, 1), (bookB, 1));
            }

            // Book C bought once by itself
            await CreateOrderAsync(env, cashier, (bookC, 1));

            var result = await env.AiAssistantService.RecommendBooksAsync(
                cashier,
                new BookRecommendationRequest(CartBookIds: new[] { bookA.Id }, MaxResults: 5));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            var data = result.Data!;

            Assert.Equal(RecommendationSource.LocalFallback, data.Source);
            Assert.True(data.UsedFallback);
            Assert.False(string.IsNullOrWhiteSpace(data.FallbackReason));
            Assert.DoesNotContain(data.Recommendations, r => r.BookId == bookA.Id);
            Assert.True(data.Recommendations.Count >= 2);
            Assert.Equal(bookB.Id, data.Recommendations[0].BookId);
            AssertValidLocalRecommendationInvariants(data.Recommendations, maxResults: 5);
        });
    }

    [Fact]
    public async Task LocalFallback_Signal2_SameCategoryOrSameAuthorRanksAboveUnrelatedWhenNoOrderHistory()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var catTech = await CreateCategoryAsync(env, admin, "Công nghệ");
            var catFood = await CreateCategoryAsync(env, admin, "Ẩm thực");
            var catSkill = await CreateCategoryAsync(env, admin, "Kỹ năng sống");

            // Same Category check (different authors, no orders)
            var cartBook = await CreateBookAsync(env, admin, "978-0003-0201", "Hệ phân tán", "Tác giả Chung", catTech.Id, 180_000m, 10);
            var sameCategoryBook = await CreateBookAsync(env, admin, "978-0003-0202", "Cơ sở dữ liệu", "Tác giả Khác 1", catTech.Id, 170_000m, 10);
            var sameAuthorBook = await CreateBookAsync(env, admin, "978-0003-0203", "Tư duy hệ thống", "Tác giả Chung", catSkill.Id, 160_000m, 10);
            var unrelatedBook = await CreateBookAsync(env, admin, "978-0003-0204", "Món ngon cuối tuần", "Đầu bếp X", catFood.Id, 120_000m, 10);

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(CartBookIds: new[] { cartBook.Id }, MaxResults: 5));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            var recs = result.Data!.Recommendations;

            Assert.Equal(RecommendationSource.LocalFallback, result.Data.Source);
            Assert.True(result.Data.UsedFallback);
            Assert.DoesNotContain(recs, r => r.BookId == cartBook.Id);

            var sameCatIdx = FindIndex(recs, sameCategoryBook.Id);
            var sameAuthorIdx = FindIndex(recs, sameAuthorBook.Id);
            var unrelatedIdx = FindIndex(recs, unrelatedBook.Id);

            Assert.True(sameCatIdx >= 0 && sameAuthorIdx >= 0 && unrelatedIdx >= 0);
            Assert.True(sameCatIdx < unrelatedIdx, "Same-category book must rank higher than unrelated book.");
            Assert.True(sameAuthorIdx < unrelatedIdx, "Same-author book must rank higher than unrelated book.");
            AssertValidLocalRecommendationInvariants(recs, maxResults: 5);
        });
    }

    [Fact]
    public async Task LocalFallback_Signal3_CustomerInterestMatchesTitleCategoryAndAuthorCaseInsensitively()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var catProgramming = await CreateCategoryAsync(env, admin, "Lập trình C# nâng cao");
            var catGeneral = await CreateCategoryAsync(env, admin, "Khoa học máy tính");
            var catNovel = await CreateCategoryAsync(env, admin, "Tiểu thuyết");

            var titleMatch = await CreateBookAsync(env, admin, "978-0003-0301", "Lập trình C# Thực Chiến", "Nguyễn Văn A", catGeneral.Id, 200_000m, 10);
            var categoryMatch = await CreateBookAsync(env, admin, "978-0003-0302", "Thiết kế ứng dụng Desktop", "Trần Văn B", catProgramming.Id, 190_000m, 10);
            var authorMatch = await CreateBookAsync(env, admin, "978-0003-0303", "Mắt Biếc", "Nguyễn Nhật Ánh", catNovel.Id, 110_000m, 10);
            var unrelated = await CreateBookAsync(env, admin, "978-0003-0304", "Chuyện tình cổ điển", "Tác giả Vô Danh", catNovel.Id, 95_000m, 10);

            // Match by Title & Category (lowercase query against mixed-case DB values)
            var csharpResult = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(CustomerInterest: "lập trình c#", MaxResults: 5));

            Assert.True(csharpResult.Succeeded);
            Assert.NotNull(csharpResult.Data);
            var csharpRecs = csharpResult.Data!.Recommendations;
            Assert.Equal(RecommendationSource.LocalFallback, csharpResult.Data.Source);

            var titleIdx = FindIndex(csharpRecs, titleMatch.Id);
            var catIdx = FindIndex(csharpRecs, categoryMatch.Id);
            var unrelatedIdx = FindIndex(csharpRecs, unrelated.Id);

            Assert.True(titleIdx >= 0 && catIdx >= 0 && unrelatedIdx >= 0);
            Assert.True(titleIdx < unrelatedIdx, "Book matching CustomerInterest in Title must rank above unrelated book.");
            Assert.True(catIdx < unrelatedIdx, "Book matching CustomerInterest in CategoryName must rank above unrelated book.");

            // Match by Author (case-insensitive)
            var authorResult = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(CustomerInterest: "nguyễn nhật ánh", MaxResults: 5));

            Assert.True(authorResult.Succeeded);
            Assert.NotNull(authorResult.Data);
            Assert.Equal(authorMatch.Id, authorResult.Data!.Recommendations[0].BookId);
            AssertValidLocalRecommendationInvariants(authorResult.Data.Recommendations, maxResults: 5);
        });
    }

    [Fact]
    public async Task LocalFallback_Signal4_BestsellerRanksHighestWhenNoCartAndNoInterest()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat1 = await CreateCategoryAsync(env, admin, "Thể loại A");
            var cat2 = await CreateCategoryAsync(env, admin, "Thể loại B");
            var cat3 = await CreateCategoryAsync(env, admin, "Thể loại C");

            var neverSold = await CreateBookAsync(env, admin, "978-0003-0401", "Sách chưa bán", "Author 1", cat1.Id, 100_000m, 20);
            var mediumSeller = await CreateBookAsync(env, admin, "978-0003-0402", "Sách bán trung bình", "Author 2", cat2.Id, 100_000m, 20);
            var bestSeller = await CreateBookAsync(env, admin, "978-0003-0403", "Sách bán chạy nhất", "Author 3", cat3.Id, 100_000m, 30);

            await CreateOrderAsync(env, admin, (mediumSeller, 3));
            await CreateOrderAsync(env, admin, (bestSeller, 6));
            await CreateOrderAsync(env, admin, (bestSeller, 4));

            var result = await env.AiAssistantService.RecommendBooksAsync(
                admin,
                new BookRecommendationRequest(CartBookIds: null, CustomerInterest: null, MaxResults: 3));

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            var recs = result.Data!.Recommendations;
            Assert.Equal(RecommendationSource.LocalFallback, result.Data.Source);
            Assert.Equal(3, recs.Count);
            Assert.Equal(bestSeller.Id, recs[0].BookId);
            Assert.Equal(mediumSeller.Id, recs[1].BookId);
            Assert.Equal(neverSold.Id, recs[2].BookId);
            AssertValidLocalRecommendationInvariants(recs, maxResults: 3);
        });
    }

    #endregion

    #region AC-04: Smart Sales Trend Summary

    [Fact]
    public async Task GetSalesTrendSummaryAsync_CalculatesExactAggregatesTieBreakSortingTopCountAndLiveStock()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Tổng hợp");

            // Create in exact order so BookId ordering is deterministic: book1.Id < book2.Id < book3.Id < book4.Id
            var book1 = await CreateBookAsync(env, admin, "978-0004-0001", "Sách Tie 1", "Author 1", cat.Id, 50_000m, 20);
            var book2 = await CreateBookAsync(env, admin, "978-0004-0002", "Sách Tie 2", "Author 2", cat.Id, 50_000m, 20);
            var book3 = await CreateBookAsync(env, admin, "978-0004-0003", "Sách Revenue Cao", "Author 3", cat.Id, 80_000m, 20);
            var book4 = await CreateBookAsync(env, admin, "978-0004-0004", "Sách Qty Cao Nhất", "Author 4", cat.Id, 40_000m, 20);

            Assert.True(book1.Id < book2.Id && book2.Id < book3.Id && book3.Id < book4.Id);

            // Order 1: book1 x2 (100k), book3 x3 (240k) => 340k, 5 books
            await CreateOrderAsync(env, admin, (book1, 2), (book3, 3));
            // Order 2: book1 x1 (50k), book2 x3 (150k), book4 x5 (200k) => 400k, 9 books
            await CreateOrderAsync(env, admin, (book1, 1), (book2, 3), (book4, 5));

            // Restock book4 by +10 so live CurrentStock becomes 20 - 5 + 10 = 25
            var receipt = await env.InventoryService.CreateStockReceiptAsync(
                admin,
                new CreateStockReceiptRequest(
                    "NXB Trẻ",
                    new[] { new StockReceiptItemRequest(book4.Id, 10, 25_000m) }));
            Assert.True(receipt.Succeeded);

            // Totals: 2 orders, 14 books sold, 740,000 revenue
            // Expected ranking (Qty DESC -> Revenue DESC -> BookId ASC):
            // 1. book4 (Qty 5, Rev 200k, Stock 25)
            // 2. book3 (Qty 3, Rev 240k, Stock 17)
            // 3. book1 (Qty 3, Rev 150k, Stock 17, lower BookId)
            // 4. book2 (Qty 3, Rev 150k, Stock 17, higher BookId)
            var fullResult = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(TopCount: 10));

            Assert.True(fullResult.Succeeded);
            Assert.NotNull(fullResult.Data);
            var summary = fullResult.Data!;

            Assert.Equal(2, summary.TotalOrders);
            Assert.Equal(14, summary.TotalBooksSold);
            Assert.Equal(740_000m, summary.TotalRevenue);
            Assert.Equal(4, summary.TopSellingBooks.Count);

            Assert.Equal(book4.Id, summary.TopSellingBooks[0].BookId);
            Assert.Equal(5, summary.TopSellingBooks[0].QuantitySold);
            Assert.Equal(200_000m, summary.TopSellingBooks[0].Revenue);
            Assert.Equal(25, summary.TopSellingBooks[0].CurrentStock);
            Assert.Equal("Tổng hợp", summary.TopSellingBooks[0].CategoryName);

            Assert.Equal(book3.Id, summary.TopSellingBooks[1].BookId);
            Assert.Equal(3, summary.TopSellingBooks[1].QuantitySold);
            Assert.Equal(240_000m, summary.TopSellingBooks[1].Revenue);
            Assert.Equal(17, summary.TopSellingBooks[1].CurrentStock);

            Assert.Equal(book1.Id, summary.TopSellingBooks[2].BookId);
            Assert.Equal(3, summary.TopSellingBooks[2].QuantitySold);
            Assert.Equal(150_000m, summary.TopSellingBooks[2].Revenue);
            Assert.Equal(17, summary.TopSellingBooks[2].CurrentStock);

            Assert.Equal(book2.Id, summary.TopSellingBooks[3].BookId);
            Assert.Equal(3, summary.TopSellingBooks[3].QuantitySold);
            Assert.Equal(150_000m, summary.TopSellingBooks[3].Revenue);

            // TopCount = 2 cuts accurately
            var top2Result = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(TopCount: 2));

            Assert.True(top2Result.Succeeded);
            Assert.Equal(2, top2Result.Data!.TopSellingBooks.Count);
            Assert.Equal(book4.Id, top2Result.Data.TopSellingBooks[0].BookId);
            Assert.Equal(book3.Id, top2Result.Data.TopSellingBooks[1].BookId);
        });
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_FiltersByInclusiveFromUtcAndToUtc()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Kinh tế");
            var bookA = await CreateBookAsync(env, admin, "978-0004-0101", "Sách A", "Author A", cat.Id, 90_000m, 20);
            var bookB = await CreateBookAsync(env, admin, "978-0004-0102", "Sách B", "Author B", cat.Id, 100_000m, 20);

            var order1 = await CreateOrderAsync(env, admin, (bookA, 2)); // 180,000
            await Task.Delay(60);
            var midUtc = DateTime.UtcNow;
            await Task.Delay(60);
            var order2 = await CreateOrderAsync(env, admin, (bookB, 1)); // 100,000

            // Only Order 1 (ToUtc = midUtc)
            var firstOnly = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(ToUtc: midUtc));

            Assert.True(firstOnly.Succeeded);
            Assert.Equal(1, firstOnly.Data!.TotalOrders);
            Assert.Equal(2, firstOnly.Data.TotalBooksSold);
            Assert.Equal(180_000m, firstOnly.Data.TotalRevenue);
            Assert.Single(firstOnly.Data.TopSellingBooks);
            Assert.Equal(bookA.Id, firstOnly.Data.TopSellingBooks[0].BookId);

            // Only Order 2 (FromUtc = midUtc)
            var secondOnly = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(FromUtc: midUtc));

            Assert.True(secondOnly.Succeeded);
            Assert.Equal(1, secondOnly.Data!.TotalOrders);
            Assert.Equal(1, secondOnly.Data.TotalBooksSold);
            Assert.Equal(100_000m, secondOnly.Data.TotalRevenue);
            Assert.Single(secondOnly.Data.TopSellingBooks);
            Assert.Equal(bookB.Id, secondOnly.Data.TopSellingBooks[0].BookId);

            // Exact inclusive boundary on Order 1 timestamp
            var exactBoundary = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(FromUtc: order1.CreatedAtUtc, ToUtc: order1.CreatedAtUtc));

            Assert.True(exactBoundary.Succeeded);
            Assert.Equal(1, exactBoundary.Data!.TotalOrders);
            Assert.Equal(180_000m, exactBoundary.Data.TotalRevenue);

            // Full inclusive range covering both orders
            var both = await env.AiAssistantService.GetSalesTrendSummaryAsync(
                admin,
                new SalesTrendRequest(FromUtc: order1.CreatedAtUtc, ToUtc: order2.CreatedAtUtc));

            Assert.True(both.Succeeded);
            Assert.Equal(2, both.Data!.TotalOrders);
            Assert.Equal(3, both.Data.TotalBooksSold);
            Assert.Equal(280_000m, both.Data.TotalRevenue);
        });
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_WhenAiReturnsPlainText_UsesAiInsightWhilePreservingExactDbMetrics()
    {
        const string aiInsight = "Nhóm sách kỹ thuật tăng trưởng tốt; nên nhập thêm hàng cho các tựa bán chạy.";
        var fakeAi = FakeAiTextGenerationClient.FromStaticResponse(aiInsight);

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Kỹ thuật");
            var bookA = await CreateBookAsync(env, admin, "978-0004-0201", "Sách Kỹ Thuật A", "Author A", cat.Id, 90_000m, 10);
            var bookB = await CreateBookAsync(env, admin, "978-0004-0202", "Sách Kỹ Thuật B", "Author B", cat.Id, 100_000m, 10);

            await CreateOrderAsync(env, admin, (bookA, 2)); // 180,000
            await CreateOrderAsync(env, admin, (bookB, 1)); // 100,000

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            var data = result.Data!;

            Assert.Equal(RecommendationSource.GeminiAi, data.Source);
            Assert.False(data.UsedFallback);
            Assert.Null(data.FallbackReason);
            Assert.Equal(aiInsight, data.InsightText.Trim());
            Assert.Equal(1, fakeAi.CallCount);

            // Real DB metrics remain 100% authoritative
            Assert.Equal(2, data.TotalOrders);
            Assert.Equal(3, data.TotalBooksSold);
            Assert.Equal(280_000m, data.TotalRevenue);
            Assert.Equal(2, data.TopSellingBooks.Count);
        });
    }

    [Theory]
    [InlineData("""{"insight": "Doanh thu tập trung mạnh vào thể loại Lập trình."}""")]
    [InlineData("```json\n{\"insight\": \"Doanh thu tập trung mạnh vào thể loại Lập trình.\"}\n```")]
    public async Task GetSalesTrendSummaryAsync_WhenAiReturnsJsonInsight_ExtractsInsightText(string aiPayload)
    {
        var fakeAi = FakeAiTextGenerationClient.FromStaticResponse(aiPayload);

        await RunWithEnvironmentAsync(fakeAi, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Lập trình");
            var book = await CreateBookAsync(env, admin, "978-0004-0210", "Pro .NET", "Author X", cat.Id, 200_000m, 10);
            await CreateOrderAsync(env, admin, (book, 2));

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(RecommendationSource.GeminiAi, result.Data!.Source);
            Assert.False(result.Data.UsedFallback);
            Assert.Null(result.Data.FallbackReason);
            Assert.Equal("Doanh thu tập trung mạnh vào thể loại Lập trình.", result.Data.InsightText.Trim());
            Assert.Equal(1, result.Data.TotalOrders);
            Assert.Equal(400_000m, result.Data.TotalRevenue);
        });
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_WhenAiUnavailableFailsTimesOutOrReturnsEmpty_FallsBackWithNonEmptyInsight()
    {
        // 1. aiClient == null & empty database (0 orders)
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Data);
            Assert.Equal(0, result.Data!.TotalOrders);
            Assert.Equal(0, result.Data.TotalBooksSold);
            Assert.Equal(0m, result.Data.TotalRevenue);
            Assert.Empty(result.Data.TopSellingBooks);
            Assert.Equal(RecommendationSource.LocalFallback, result.Data.Source);
            Assert.True(result.Data.UsedFallback);
            Assert.False(string.IsNullOrWhiteSpace(result.Data.FallbackReason));
            Assert.False(string.IsNullOrWhiteSpace(result.Data.InsightText));
        });

        // 2. Unconfigured client
        var unconfigured = FakeAiTextGenerationClient.Unconfigured();
        await RunWithEnvironmentAsync(unconfigured, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(result.Succeeded);
            Assert.Equal(RecommendationSource.LocalFallback, result.Data!.Source);
            Assert.True(result.Data.UsedFallback);
            Assert.False(string.IsNullOrWhiteSpace(result.Data.FallbackReason));
            Assert.False(string.IsNullOrWhiteSpace(result.Data.InsightText));
            Assert.Equal(0, unconfigured.CallCount);
        });

        // 3. Network error (HttpRequestException)
        var networkError = FakeAiTextGenerationClient.Throwing(new HttpRequestException("Offline"));
        await RunWithEnvironmentAsync(networkError, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Văn học");
            var book = await CreateBookAsync(env, admin, "978-0004-0301", "Nhà Giả Kim", "Paulo Coelho", cat.Id, 100_000m, 10);
            await CreateOrderAsync(env, admin, (book, 2));

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(result.Succeeded);
            Assert.Equal(1, result.Data!.TotalOrders);
            Assert.Equal(2, result.Data.TotalBooksSold);
            Assert.Equal(200_000m, result.Data.TotalRevenue);
            Assert.Equal(RecommendationSource.LocalFallback, result.Data.Source);
            Assert.True(result.Data.UsedFallback);
            Assert.False(string.IsNullOrWhiteSpace(result.Data.FallbackReason));
            Assert.False(string.IsNullOrWhiteSpace(result.Data.InsightText));
        });

        // 4. Timeout
        var slowClient = FakeAiTextGenerationClient.Delayed(TimeSpan.FromSeconds(5), "Quá chậm");
        await RunWithEnvironmentAsync(slowClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Văn học");
            var book = await CreateBookAsync(env, admin, "978-0004-0302", "Đắc Nhân Tâm", "Dale Carnegie", cat.Id, 120_000m, 10);
            await CreateOrderAsync(env, admin, (book, 1));

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(result.Succeeded);
            Assert.Equal(1, result.Data!.TotalOrders);
            Assert.Equal(120_000m, result.Data.TotalRevenue);
            Assert.Equal(RecommendationSource.LocalFallback, result.Data.Source);
            Assert.True(result.Data.UsedFallback);
            Assert.False(string.IsNullOrWhiteSpace(result.Data.FallbackReason));
            Assert.False(string.IsNullOrWhiteSpace(result.Data.InsightText));
        }, aiTimeout: TimeSpan.FromMilliseconds(150));

        // 5. Empty response
        var emptyClient = FakeAiTextGenerationClient.FromStaticResponse("   ");
        await RunWithEnvironmentAsync(emptyClient, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Văn học");
            var book = await CreateBookAsync(env, admin, "978-0004-0303", "Tuổi Trẻ Đáng Giá Bao Nhiêu", "Rosie Nguyễn", cat.Id, 90_000m, 10);
            await CreateOrderAsync(env, admin, (book, 1));

            var result = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(result.Succeeded);
            Assert.Equal(1, result.Data!.TotalOrders);
            Assert.Equal(90_000m, result.Data.TotalRevenue);
            Assert.Equal(RecommendationSource.LocalFallback, result.Data.Source);
            Assert.True(result.Data.UsedFallback);
            Assert.False(string.IsNullOrWhiteSpace(result.Data.FallbackReason));
            Assert.False(string.IsNullOrWhiteSpace(result.Data.InsightText));
        });
    }

    [Fact]
    public async Task GetSalesTrendSummaryAsync_TotalRevenueUsesOrderTotalAmountAfterDiscount()
    {
        await RunWithEnvironmentAsync(null, async env =>
        {
            var admin = await LoginAdminAsync(env);
            var cat = await CreateCategoryAsync(env, admin, "Kỹ năng");
            var book = await CreateBookAsync(env, admin, "978-0004-0401", "Sách Giảm Giá", "Author D", cat.Id, 100_000m, 10);

            // 2 books x 100,000 = 200,000 subtotal, 10% discount => 180,000 TotalAmount
            var orderResult = await env.PosOrderService.CreateOrderAsync(
                admin,
                new CreateSaleOrderRequest(
                    new[] { new SaleOrderItemRequest(book.Id, 2) },
                    PaymentMethod.Cash,
                    AmountPaid: 180_000m,
                    DiscountPercent: 10m));
            Assert.True(orderResult.Succeeded, orderResult.ErrorMessage);
            Assert.Equal(180_000m, orderResult.Data!.TotalAmount);

            var summaryResult = await env.AiAssistantService.GetSalesTrendSummaryAsync(admin, new SalesTrendRequest());

            Assert.True(summaryResult.Succeeded);
            Assert.NotNull(summaryResult.Data);
            Assert.Equal(1, summaryResult.Data!.TotalOrders);
            Assert.Equal(2, summaryResult.Data.TotalBooksSold);
            Assert.Equal(180_000m, summaryResult.Data.TotalRevenue);
        });
    }

    #endregion

    #region Helpers & Fake AI Client

    private static async Task RunWithEnvironmentAsync(
        IAiTextGenerationClient? aiClient,
        Func<IBookstoreAiEnvironment, Task> testBody,
        TimeSpan? aiTimeout = null)
    {
        var dbPath = CreateTempDbPath();
        try
        {
            await using var env = AiModuleFactory.CreateForSqlite(
                $"Data Source={dbPath}",
                aiClient,
                aiTimeout ?? TimeSpan.FromSeconds(2));
            await env.InitializeAsync();
            await testBody(env);
        }
        finally
        {
            DeleteTempDb(dbPath);
        }
    }

    private static string CreateTempDbPath() =>
        Path.Combine(Path.GetTempPath(), $"bookstore_pos_ai_test_{Guid.NewGuid():N}.db");

    private static void DeleteTempDb(string dbPath)
    {
        foreach (var path in new[] { dbPath, $"{dbPath}-wal", $"{dbPath}-shm", $"{dbPath}-journal" })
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

    private static async Task<AuthSession> LoginAdminAsync(IBookstoreAiEnvironment env)
    {
        var login = await env.AuthService.LoginAsync(new LoginRequest(DefaultAdminUsername, DefaultAdminPassword));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);
        return login.Session!;
    }

    private static async Task<AuthSession> CreateAndLoginCashierAsync(
        IBookstoreAiEnvironment env,
        AuthSession admin,
        string username)
    {
        const string password = "Cashier@123";
        var created = await env.StaffService.CreateStaffAsync(
            admin,
            new CreateStaffRequest(username, password, $"Thu ngân {username}", UserRole.Cashier));
        Assert.True(created.Succeeded, created.ErrorMessage);

        var login = await env.AuthService.LoginAsync(new LoginRequest(username, password));
        Assert.True(login.Succeeded, login.ErrorMessage);
        Assert.NotNull(login.Session);
        return login.Session!;
    }

    private static async Task<CategoryDto> CreateCategoryAsync(
        IBookstoreAiEnvironment env,
        AuthSession admin,
        string name)
    {
        var result = await env.CategoryService.CreateCategoryAsync(admin, new CreateCategoryRequest(name));
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private static async Task<BookDto> CreateBookAsync(
        IBookstoreAiEnvironment env,
        AuthSession admin,
        string isbn,
        string title,
        string author,
        int categoryId,
        decimal unitPrice,
        int initialStock)
    {
        var result = await env.BookService.CreateBookAsync(
            admin,
            new CreateBookRequest(isbn, title, author, categoryId, unitPrice, initialStock));
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private static async Task<SaleOrderDto> CreateOrderAsync(
        IBookstoreAiEnvironment env,
        AuthSession actor,
        params (BookDto Book, int Quantity)[] lines)
    {
        var items = lines.Select(l => new SaleOrderItemRequest(l.Book.Id, l.Quantity)).ToList();
        var total = lines.Sum(l => l.Book.UnitPrice * l.Quantity);

        var result = await env.PosOrderService.CreateOrderAsync(
            actor,
            new CreateSaleOrderRequest(items, PaymentMethod.Cash, total));
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);
        return result.Data!;
    }

    private static int FindIndex(IReadOnlyList<RecommendedBookDto> recommendations, int bookId)
    {
        for (var i = 0; i < recommendations.Count; i++)
        {
            if (recommendations[i].BookId == bookId)
            {
                return i;
            }
        }

        return -1;
    }

    private static void AssertLocalFallbackSucceeded(
        Domain.Contracts.Common.OperationResult<BookRecommendationResponse> result,
        int expectedBookId)
    {
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.NotNull(result.Data);

        var data = result.Data!;
        Assert.Equal(RecommendationSource.LocalFallback, data.Source);
        Assert.True(data.UsedFallback);
        Assert.False(string.IsNullOrWhiteSpace(data.FallbackReason));
        Assert.False(string.IsNullOrWhiteSpace(data.Summary));
        Assert.Contains(data.Recommendations, r => r.BookId == expectedBookId);
        AssertValidLocalRecommendationInvariants(data.Recommendations, maxResults: 5);
    }

    private static void AssertValidLocalRecommendationInvariants(
        IReadOnlyList<RecommendedBookDto> recommendations,
        int maxResults)
    {
        Assert.True(recommendations.Count <= maxResults);
        Assert.Equal(recommendations.Count, recommendations.Select(r => r.BookId).Distinct().Count());
        Assert.All(recommendations, r =>
        {
            Assert.True(r.BookId > 0);
            Assert.False(string.IsNullOrWhiteSpace(r.Isbn));
            Assert.False(string.IsNullOrWhiteSpace(r.Title));
            Assert.False(string.IsNullOrWhiteSpace(r.Author));
            Assert.False(string.IsNullOrWhiteSpace(r.CategoryName));
            Assert.False(string.IsNullOrWhiteSpace(r.Reason));
            Assert.True(r.RelevanceScore >= 0d);
        });
    }

    private sealed class FakeAiTextGenerationClient : IAiTextGenerationClient
    {
        private readonly Func<string, CancellationToken, Task<string>> _handler;

        private FakeAiTextGenerationClient(
            bool isConfigured,
            Func<string, CancellationToken, Task<string>> handler)
        {
            IsConfigured = isConfigured;
            _handler = handler;
        }

        public bool IsConfigured { get; }
        public int CallCount { get; private set; }
        public string? LastPrompt { get; private set; }

        public async Task<string> GenerateContentAsync(string prompt, CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastPrompt = prompt;
            return await _handler(prompt, cancellationToken);
        }

        public static FakeAiTextGenerationClient Unconfigured() =>
            new(false, (_, _) => throw new InvalidOperationException("Unconfigured client should not be called."));

        public static FakeAiTextGenerationClient FromStaticResponse(string response) =>
            new(true, (_, _) => Task.FromResult(response));

        public static FakeAiTextGenerationClient FromDelegate(
            Func<string, CancellationToken, Task<string>> handler,
            bool isConfigured = true) =>
            new(isConfigured, handler);

        public static FakeAiTextGenerationClient Throwing(Exception exception) =>
            new(true, (_, _) => Task.FromException<string>(exception));

        public static FakeAiTextGenerationClient Delayed(TimeSpan delay, string response) =>
            new(true, async (_, ct) =>
            {
                await Task.Delay(delay, ct);
                return response;
            });
    }

    #endregion
}
