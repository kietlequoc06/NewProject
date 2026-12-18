using System.Net.Http;
using System.Text;
using System.Text.Json;
using BookstorePOS.Domain.Contracts.Ai;

namespace BookstorePOS.Infrastructure.Ai;

public sealed class GeminiRestAiClient : IAiTextGenerationClient, IDisposable
{
    private const string EndpointBaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";

    private readonly string? _apiKey;
    private readonly string _model;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private int _disposed;

    public GeminiRestAiClient(
        string? apiKey,
        string? model = null,
        TimeSpan? timeout = null,
        HttpClient? httpClient = null)
    {
        _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
        _model = string.IsNullOrWhiteSpace(model) ? EnvFileLoader.DefaultGeminiModel : model.Trim();

        if (httpClient is not null)
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _httpClient = new HttpClient
            {
                Timeout = timeout.HasValue && timeout.Value > TimeSpan.Zero
                    ? timeout.Value
                    : TimeSpan.FromSeconds(EnvFileLoader.DefaultTimeoutSeconds)
            };
            _ownsHttpClient = true;
        }
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);
    public string Model => _model;

    public async Task<string> GenerateContentAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsConfigured)
        {
            throw new InvalidOperationException("Chưa cấu hình GEMINI_API_KEY cho GeminiRestAiClient.");
        }

        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new ArgumentException("Prompt không được để trống.", nameof(prompt));
        }

        var endpoint = $"{EndpointBaseUrl}/{Uri.EscapeDataString(_model)}:generateContent";
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.2
            }
        };

        var requestJson = JsonSerializer.Serialize(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("x-goog-api-key", _apiKey);

        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken)
            .ConfigureAwait(false);

        var responseBody = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Gemini REST API trả về mã lỗi HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).",
                null,
                response.StatusCode);
        }

        return ExtractTextFromGeminiResponse(responseBody);
    }

    public static string ExtractTextFromGeminiResponse(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson))
        {
            throw new InvalidOperationException("Gemini REST API trả về phản hồi rỗng.");
        }

        try
        {
            using var document = JsonDocument.Parse(responseJson);
            if (!document.RootElement.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("Phản hồi Gemini không chứa danh sách candidates.");
            }

            var textBuilder = new StringBuilder();
            foreach (var candidate in candidates.EnumerateArray())
            {
                if (!candidate.TryGetProperty("content", out var content) ||
                    content.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!content.TryGetProperty("parts", out var parts) ||
                    parts.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var textElement) &&
                        textElement.ValueKind == JsonValueKind.String)
                    {
                        var segment = textElement.GetString();
                        if (!string.IsNullOrEmpty(segment))
                        {
                            textBuilder.Append(segment);
                        }
                    }
                }

                if (textBuilder.Length > 0)
                {
                    break;
                }
            }

            var extracted = textBuilder.ToString().Trim();
            if (string.IsNullOrWhiteSpace(extracted))
            {
                throw new InvalidOperationException("Phản hồi Gemini không có nội dung văn bản hợp lệ.");
            }

            return extracted;
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Không thể phân tích JSON phản hồi từ Gemini REST API.", ex);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}
