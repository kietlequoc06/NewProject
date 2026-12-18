using System.Net;
using System.Net.Http;
using System.Text;
using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Domain.Enums;
using BookstorePOS.Infrastructure;
using BookstorePOS.Infrastructure.Ai;

namespace BookstorePOS.UnitTests;

public sealed class AiInfrastructureAndParserTests
{
    [Fact]
    public void StripMarkdownCodeFences_RemovesJsonFenceCleanly()
    {
        var fenced = """
            ```json
            {"summary":"ok","recommendations":[]}
            ```
            """;

        var stripped = AiResponseParser.StripMarkdownCodeFences(fenced);
        Assert.Equal("""{"summary":"ok","recommendations":[]}""", stripped);
    }

    [Fact]
    public void TryParseRecommendationPayload_ParsesCaseInsensitiveJsonAndSkipsInvalidEntries()
    {
        var raw = """
            Here is your response:
            ```JSON
            {
              "Summary": "Gợi ý theo nhu cầu",
              "Recommendations": [
                { "BookId": 7, "Reason": "Rất phù hợp", "Score": 0.91 },
                { "BookId": "invalid", "Reason": "Bỏ qua", "Score": 0.5 },
                { "BookId": 12, "Reason": "Bổ trợ tốt" }
              ]
            }
            ```
            """;

        var ok = AiResponseParser.TryParseRecommendationPayload(raw, out var payload);

        Assert.True(ok);
        Assert.NotNull(payload);
        Assert.Equal("Gợi ý theo nhu cầu", payload!.Summary);
        Assert.Equal(2, payload.Recommendations.Count);
        Assert.Equal(7, payload.Recommendations[0].BookId);
        Assert.Equal(0.91d, payload.Recommendations[0].Score);
        Assert.Equal(12, payload.Recommendations[1].BookId);
        Assert.Equal(0.5d, payload.Recommendations[1].Score);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("plain text")]
    [InlineData("""{"summary":"missing recommendations"}""")]
    public void TryParseRecommendationPayload_ReturnsFalseForInvalidInput(string raw)
    {
        var ok = AiResponseParser.TryParseRecommendationPayload(raw, out var payload);
        Assert.False(ok);
        Assert.Null(payload);
    }

    [Theory]
    [InlineData("Doanh thu tăng mạnh cuối tuần.", "Doanh thu tăng mạnh cuối tuần.")]
    [InlineData("""{"insight":"Sách lập trình dẫn đầu."}""", "Sách lập trình dẫn đầu.")]
    [InlineData("```json\n{\"insight\": \"Cần nhập thêm Clean Code.\"}\n```", "Cần nhập thêm Clean Code.")]
    public void TryExtractSalesTrendInsight_ExtractsPlainAndJsonInsight(string raw, string expected)
    {
        var ok = AiResponseParser.TryExtractSalesTrendInsight(raw, out var insight);
        Assert.True(ok);
        Assert.Equal(expected, insight);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("""{"insight":"   "}""")]
    [InlineData("""{"other":"value"}""")]
    public void TryExtractSalesTrendInsight_ReturnsFalseForEmptyOrMissingInsight(string raw)
    {
        var ok = AiResponseParser.TryExtractSalesTrendInsight(raw, out _);
        Assert.False(ok);
    }

    [Fact]
    public void EnvFileLoader_ParseFile_HandlesCommentsQuotesAndExportPrefix()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"bookstore_env_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var envPath = Path.Combine(tempDir, ".env");

        try
        {
            File.WriteAllText(
                envPath,
                """
                # Sample config
                GEMINI_API_KEY="test-key-from-file"
                export GEMINI_MODEL='gemini-2.5-pro'
                AI_TIMEOUT_SECONDS=25
                MALFORMED_LINE_WITHOUT_EQUALS
                """);

            var parsed = EnvFileLoader.ParseFile(envPath);
            Assert.Equal("test-key-from-file", parsed["GEMINI_API_KEY"]);
            Assert.Equal("gemini-2.5-pro", parsed["GEMINI_MODEL"]);
            Assert.Equal("25", parsed["AI_TIMEOUT_SECONDS"]);

            // OS environment variable must take precedence over .env file
            var settings = EnvFileLoader.ResolveGeminiSettings(
                startDirectory: tempDir,
                environmentReader: key => key == "GEMINI_API_KEY" ? "env-override-key" : null);

            Assert.Equal("env-override-key", settings.ApiKey);
            Assert.Equal("gemini-2.5-pro", settings.Model);
            Assert.Equal(TimeSpan.FromSeconds(25), settings.Timeout);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void EnvFileLoader_ResolveGeminiSettings_FallsBackToSafeDefaultsWhenUnsetOrInvalid()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"bookstore_env_empty_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var settings = EnvFileLoader.ResolveGeminiSettings(
                startDirectory: tempDir,
                environmentReader: key => key == "AI_TIMEOUT_SECONDS" ? "-10" : null);

            Assert.Null(settings.ApiKey);
            Assert.Equal(EnvFileLoader.DefaultGeminiModel, settings.Model);
            Assert.Equal(TimeSpan.FromSeconds(EnvFileLoader.DefaultTimeoutSeconds), settings.Timeout);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task GeminiRestAiClient_WhenUnconfigured_ThrowsInvalidOperationException()
    {
        using var client = new GeminiRestAiClient(apiKey: "   ");
        Assert.False(client.IsConfigured);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GenerateContentAsync("hello"));
    }

    [Fact]
    public async Task GeminiRestAiClient_SendsApiKeyViaHeaderAndParsesMultiPartResponse()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;

        var handler = new StubHttpMessageHandler(async (request, ct) =>
        {
            capturedRequest = request;
            capturedBody = await request.Content!.ReadAsStringAsync(ct);

            const string geminiJson = """
                {
                  "candidates": [
                    {
                      "content": {
                        "parts": [
                          { "text": "{\"summary\": \"OK\", " },
                          { "text": "\"recommendations\": []}" }
                        ]
                      }
                    }
                  ]
                }
                """;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(geminiJson, Encoding.UTF8, "application/json")
            };
        });

        using var httpClient = new HttpClient(handler);
        using var client = new GeminiRestAiClient(
            apiKey: "secret-test-key",
            model: "gemini-2.5-flash",
            httpClient: httpClient);

        Assert.True(client.IsConfigured);

        var text = await client.GenerateContentAsync("Gợi ý sách lập trình");

        Assert.Equal("""{"summary": "OK", "recommendations": []}""", text);
        Assert.NotNull(capturedRequest);
        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent",
            capturedRequest!.RequestUri!.ToString());
        Assert.DoesNotContain("secret-test-key", capturedRequest.RequestUri.ToString());
        Assert.True(capturedRequest.Headers.TryGetValues("x-goog-api-key", out var headerValues));
        Assert.Equal("secret-test-key", Assert.Single(headerValues));

        Assert.NotNull(capturedBody);
        using var bodyDoc = System.Text.Json.JsonDocument.Parse(capturedBody!);
        var sentText = bodyDoc.RootElement
            .GetProperty("contents")[0]
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();
        Assert.Equal("Gợi ý sách lập trình", sentText);
    }

    [Fact]
    public async Task GeminiRestAiClient_OnHttpError_ThrowsHttpRequestExceptionWithoutLeakingApiKey()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                ReasonPhrase = "Too Many Requests",
                Content = new StringContent("{\"error\":{\"message\":\"quota exceeded\"}}", Encoding.UTF8, "application/json")
            }));

        using var httpClient = new HttpClient(handler);
        using var client = new GeminiRestAiClient(
            apiKey: "super-secret-key-12345",
            model: "gemini-2.5-flash",
            httpClient: httpClient);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GenerateContentAsync("test prompt"));

        Assert.Contains("429", ex.Message);
        Assert.DoesNotContain("super-secret-key-12345", ex.Message);
    }

    [Fact]
    public void GeminiRestAiClient_ExtractTextFromGeminiResponse_ThrowsOnMalformedOrEmptyCandidates()
    {
        Assert.Throws<InvalidOperationException>(() =>
            GeminiRestAiClient.ExtractTextFromGeminiResponse("not-json"));
        Assert.Throws<InvalidOperationException>(() =>
            GeminiRestAiClient.ExtractTextFromGeminiResponse("""{"candidates":[]}"""));
    }

    [Fact]
    public async Task AiModuleFactory_CreateForSqliteFromEnvironment_InitializesAndWorksOfflineGracefully()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"bookstore_ai_env_unit_{Guid.NewGuid():N}.db");
        try
        {
            await using var env = AiModuleFactory.CreateForSqliteFromEnvironment($"Data Source={dbPath}");
            await env.InitializeAsync();

            var login = await env.AuthService.LoginAsync(new LoginRequest("admin", "Admin@123"));
            Assert.True(login.Succeeded);

            var category = await env.CategoryService.CreateCategoryAsync(
                login.Session,
                new CreateCategoryRequest("Công nghệ"));
            Assert.True(category.Succeeded);

            var book = await env.BookService.CreateBookAsync(
                login.Session,
                new CreateBookRequest("978-9999-0001", "Clean Code", "Robert C. Martin", category.Data!.Id, 200_000m, 5));
            Assert.True(book.Succeeded);

            var rec = await env.AiAssistantService.RecommendBooksAsync(
                login.Session,
                new BookRecommendationRequest(CustomerInterest: "Clean Code"));

            Assert.True(rec.Succeeded);
            Assert.NotNull(rec.Data);
            Assert.Single(rec.Data!.Recommendations);
            Assert.Equal(book.Data!.Id, rec.Data.Recommendations[0].BookId);
        }
        finally
        {
            foreach (var file in new[] { dbPath, $"{dbPath}-wal", $"{dbPath}-shm", $"{dbPath}-journal" })
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _handler(request, cancellationToken);
    }
}
