using System.Globalization;

namespace BookstorePOS.Infrastructure.Ai;

public sealed record GeminiClientSettings(
    string? ApiKey,
    string Model,
    TimeSpan Timeout);

public static class EnvFileLoader
{
    public const string DefaultGeminiModel = "gemini-2.5-flash";
    public const double DefaultTimeoutSeconds = 15d;
    private const int MaxParentSearchDepth = 6;

    public static IReadOnlyDictionary<string, string> ParseFile(string filePath)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return values;
        }

        foreach (var rawLine in File.ReadLines(filePath))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
            {
                line = line[7..].Trim();
            }

            var separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = line[..separatorIndex].Trim();
            if (key.Length == 0)
            {
                continue;
            }

            var value = line[(separatorIndex + 1)..].Trim();
            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
            {
                value = value[1..^1];
            }

            values[key] = value;
        }

        return values;
    }

    public static GeminiClientSettings ResolveGeminiSettings(
        string? startDirectory = null,
        Func<string, string?>? environmentReader = null)
    {
        var readEnv = environmentReader ?? Environment.GetEnvironmentVariable;
        var envFileValues = LoadNearestEnvFile(startDirectory);

        string? ResolveValue(string key)
        {
            var fromEnvironment = readEnv(key);
            if (!string.IsNullOrWhiteSpace(fromEnvironment))
            {
                return fromEnvironment.Trim();
            }

            return envFileValues.TryGetValue(key, out var fromFile) && !string.IsNullOrWhiteSpace(fromFile)
                ? fromFile.Trim()
                : null;
        }

        var apiKey = ResolveValue("GEMINI_API_KEY");
        var model = ResolveValue("GEMINI_MODEL") ?? DefaultGeminiModel;

        var timeoutSeconds = DefaultTimeoutSeconds;
        var rawTimeout = ResolveValue("AI_TIMEOUT_SECONDS");
        if (!string.IsNullOrWhiteSpace(rawTimeout) &&
            double.TryParse(rawTimeout, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedSeconds) &&
            double.IsFinite(parsedSeconds) &&
            parsedSeconds > 0d)
        {
            timeoutSeconds = parsedSeconds;
        }

        return new GeminiClientSettings(
            ApiKey: apiKey,
            Model: model,
            Timeout: TimeSpan.FromSeconds(timeoutSeconds));
    }

    private static IReadOnlyDictionary<string, string> LoadNearestEnvFile(string? startDirectory)
    {
        var searchRoots = new List<string>();
        if (!string.IsNullOrWhiteSpace(startDirectory))
        {
            searchRoots.Add(startDirectory);
        }
        else
        {
            searchRoots.Add(Directory.GetCurrentDirectory());
            if (!string.IsNullOrWhiteSpace(AppContext.BaseDirectory))
            {
                searchRoots.Add(AppContext.BaseDirectory);
            }
        }

        foreach (var root in searchRoots)
        {
            var current = new DirectoryInfo(root);
            for (var depth = 0; depth <= MaxParentSearchDepth && current is not null; depth++)
            {
                var candidatePath = Path.Combine(current.FullName, ".env");
                if (File.Exists(candidatePath))
                {
                    return ParseFile(candidatePath);
                }

                current = current.Parent;
            }
        }

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }
}
