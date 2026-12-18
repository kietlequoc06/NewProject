using BookstorePOS.Application.Services;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Infrastructure.Ai;

namespace BookstorePOS.Infrastructure;

public static class AiModuleFactory
{
    public static IBookstoreAiEnvironment CreateForSqlite(
        string connectionString,
        IAiTextGenerationClient? aiClient = null,
        TimeSpan? aiTimeout = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Chuỗi kết nối cơ sở dữ liệu không được để trống.", nameof(connectionString));
        }

        var resolvedTimeout = aiTimeout ?? AiAssistantService.DefaultAiTimeout;
        if (resolvedTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(aiTimeout),
                "Thời gian chờ AI (aiTimeout) phải lớn hơn 0.");
        }

        return new BookstoreAiEnvironment(
            connectionString,
            aiClient,
            resolvedTimeout,
            ownsAiClient: false);
    }

    public static IBookstoreAiEnvironment CreateForSqliteFromEnvironment(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Chuỗi kết nối cơ sở dữ liệu không được để trống.", nameof(connectionString));
        }

        var settings = EnvFileLoader.ResolveGeminiSettings();
        var geminiClient = new GeminiRestAiClient(
            apiKey: settings.ApiKey,
            model: settings.Model,
            timeout: settings.Timeout);

        return new BookstoreAiEnvironment(
            connectionString,
            geminiClient,
            settings.Timeout,
            ownsAiClient: true);
    }
}
