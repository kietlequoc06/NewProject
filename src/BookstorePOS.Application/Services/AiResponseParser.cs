using System.Text.Json;

namespace BookstorePOS.Application.Services;

public sealed record ParsedAiRecommendationItem(
    int BookId,
    string? Reason,
    double Score);

public sealed record ParsedAiRecommendationPayload(
    string? Summary,
    IReadOnlyList<ParsedAiRecommendationItem> Recommendations);

public static class AiResponseParser
{
    public static string StripMarkdownCodeFences(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return string.Empty;
        }

        var trimmed = rawText.Trim();
        var fenceStart = trimmed.IndexOf("```", StringComparison.Ordinal);
        if (fenceStart < 0)
        {
            return trimmed;
        }

        var lineEnd = trimmed.IndexOf('\n', fenceStart + 3);
        if (lineEnd < 0)
        {
            return trimmed;
        }

        var fenceEnd = trimmed.IndexOf("```", lineEnd + 1, StringComparison.Ordinal);
        if (fenceEnd < 0)
        {
            return trimmed[(lineEnd + 1)..].Trim();
        }

        return trimmed[(lineEnd + 1)..fenceEnd].Trim();
    }

    public static bool TryParseRecommendationPayload(
        string? rawText,
        out ParsedAiRecommendationPayload? payload)
    {
        payload = null;
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return false;
        }

        var cleaned = StripMarkdownCodeFences(rawText);
        if (!TryParseJsonDocument(cleaned, out var document) || document is null)
        {
            return false;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!TryGetPropertyCaseInsensitive(document.RootElement, "recommendations", out var recsElement) ||
                recsElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            string? summary = null;
            if (TryGetPropertyCaseInsensitive(document.RootElement, "summary", out var summaryElement) &&
                summaryElement.ValueKind == JsonValueKind.String)
            {
                summary = summaryElement.GetString()?.Trim();
            }

            var items = new List<ParsedAiRecommendationItem>();
            foreach (var entry in recsElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!TryGetPropertyCaseInsensitive(entry, "bookId", out var bookIdElement) ||
                    !TryReadInt32(bookIdElement, out var bookId))
                {
                    continue;
                }

                string? reason = null;
                if (TryGetPropertyCaseInsensitive(entry, "reason", out var reasonElement) &&
                    reasonElement.ValueKind == JsonValueKind.String)
                {
                    reason = reasonElement.GetString();
                }

                var score = 0.5d;
                if (TryGetPropertyCaseInsensitive(entry, "score", out var scoreElement) &&
                    TryReadDouble(scoreElement, out var parsedScore) &&
                    double.IsFinite(parsedScore))
                {
                    score = parsedScore;
                }

                items.Add(new ParsedAiRecommendationItem(bookId, reason, score));
            }

            payload = new ParsedAiRecommendationPayload(summary, items);
            return true;
        }
    }

    public static bool TryExtractSalesTrendInsight(string? rawText, out string insight)
    {
        insight = string.Empty;
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return false;
        }

        var cleaned = StripMarkdownCodeFences(rawText).Trim();
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return false;
        }

        if (cleaned.StartsWith('{'))
        {
            if (TryParseJsonDocument(cleaned, out var document) && document is not null)
            {
                using (document)
                {
                    if (document.RootElement.ValueKind == JsonValueKind.Object)
                    {
                        if (TryGetPropertyCaseInsensitive(document.RootElement, "insight", out var insightElement) &&
                            insightElement.ValueKind == JsonValueKind.String)
                        {
                            var extracted = insightElement.GetString()?.Trim();
                            if (!string.IsNullOrWhiteSpace(extracted))
                            {
                                insight = extracted;
                                return true;
                            }

                            return false;
                        }

                        if (TryGetPropertyCaseInsensitive(document.RootElement, "summary", out var summaryElement) &&
                            summaryElement.ValueKind == JsonValueKind.String)
                        {
                            var extracted = summaryElement.GetString()?.Trim();
                            if (!string.IsNullOrWhiteSpace(extracted))
                            {
                                insight = extracted;
                                return true;
                            }

                            return false;
                        }

                        return false;
                    }
                }
            }
        }

        insight = cleaned;
        return true;
    }

    private static bool TryParseJsonDocument(string candidate, out JsonDocument? document)
    {
        document = null;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        try
        {
            document = JsonDocument.Parse(candidate);
            return true;
        }
        catch (JsonException)
        {
            // Fall through to try locating an embedded JSON object.
        }

        var firstBrace = candidate.IndexOf('{');
        var lastBrace = candidate.LastIndexOf('}');
        if (firstBrace >= 0 && lastBrace > firstBrace)
        {
            var slice = candidate[firstBrace..(lastBrace + 1)];
            try
            {
                document = JsonDocument.Parse(slice);
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        return false;
    }

    private static bool TryGetPropertyCaseInsensitive(
        JsonElement element,
        string propertyName,
        out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static bool TryReadInt32(JsonElement element, out int result)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out result))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String &&
            int.TryParse(element.GetString()?.Trim(), out result))
        {
            return true;
        }

        result = 0;
        return false;
    }

    private static bool TryReadDouble(JsonElement element, out double result)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out result))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String &&
            double.TryParse(
                element.GetString()?.Trim(),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out result))
        {
            return true;
        }

        result = 0d;
        return false;
    }
}
