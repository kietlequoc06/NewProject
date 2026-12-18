using System.Globalization;
using System.Text;
using BookstorePOS.Application.Abstractions;
using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;
using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Application.Services;

public sealed class AiAssistantService : IAiAssistantService
{
    public static readonly TimeSpan DefaultAiTimeout = TimeSpan.FromSeconds(15);

    private const int MinLimit = 1;
    private const int MaxLimit = 20;
    private const int MaxPromptCandidates = 60;

    private static readonly char[] KeywordSeparators = [' ', '\t', '\r', '\n', ',', ';', '|', ':'];

    private readonly IAiDataRepository _aiDataRepository;
    private readonly IAuthService _authService;
    private readonly IAiTextGenerationClient? _aiClient;
    private readonly TimeSpan _aiTimeout;

    public AiAssistantService(
        IAiDataRepository aiDataRepository,
        IAuthService authService,
        IAiTextGenerationClient? aiClient = null,
        TimeSpan? aiTimeout = null)
    {
        _aiDataRepository = aiDataRepository ?? throw new ArgumentNullException(nameof(aiDataRepository));
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _aiClient = aiClient;

        var resolvedTimeout = aiTimeout ?? DefaultAiTimeout;
        if (resolvedTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(aiTimeout),
                "Thời gian chờ AI (aiTimeout) phải lớn hơn 0.");
        }

        _aiTimeout = resolvedTimeout;
    }

    public async Task<OperationResult<BookRecommendationResponse>> RecommendBooksAsync(
        AuthSession? actor,
        BookRecommendationRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_authService.HasPermission(actor, UserRole.Cashier))
        {
            return OperationResult<BookRecommendationResponse>.Fail(
                "Vui lòng đăng nhập để sử dụng Trợ lý AI gợi ý sách tại quầy.");
        }

        var effectiveRequest = request ?? new BookRecommendationRequest();
        if (effectiveRequest.MaxResults < MinLimit || effectiveRequest.MaxResults > MaxLimit)
        {
            return OperationResult<BookRecommendationResponse>.Fail(
                $"Số lượng gợi ý (MaxResults) phải nằm trong khoảng từ {MinLimit} đến {MaxLimit}.");
        }

        var allBooks = await _aiDataRepository
            .GetAllBooksAsync(cancellationToken)
            .ConfigureAwait(false);

        var cartBookIds = new HashSet<int>(
            effectiveRequest.CartBookIds?.Where(id => id > 0) ?? Enumerable.Empty<int>());

        var eligibleCandidates = allBooks
            .Where(book =>
                book.IsActive &&
                !cartBookIds.Contains(book.Id) &&
                (!effectiveRequest.OnlyInStock || book.StockQuantity > 0))
            .ToList();

        if (eligibleCandidates.Count == 0)
        {
            var isAiConfigured = _aiClient is { IsConfigured: true };
            return OperationResult<BookRecommendationResponse>.Ok(
                new BookRecommendationResponse(
                    Recommendations: Array.Empty<RecommendedBookDto>(),
                    Source: isAiConfigured ? RecommendationSource.GeminiAi : RecommendationSource.LocalFallback,
                    Summary: "Hiện không còn sách hợp lệ trong kho để gợi ý thêm.",
                    UsedFallback: !isAiConfigured,
                    FallbackReason: isAiConfigured ? null : "Chưa cấu hình Gemini AI và không có sách ứng viên."));
        }

        var cartBooks = allBooks
            .Where(book => cartBookIds.Contains(book.Id))
            .ToList();

        var customerInterest = string.IsNullOrWhiteSpace(effectiveRequest.CustomerInterest)
            ? null
            : effectiveRequest.CustomerInterest.Trim();

        string fallbackReason;
        if (_aiClient is { IsConfigured: true })
        {
            var prompt = BuildRecommendationPrompt(
                cartBooks,
                customerInterest,
                eligibleCandidates,
                effectiveRequest.MaxResults);

            var aiCall = await TryInvokeAiWithTimeoutAsync(prompt, cancellationToken)
                .ConfigureAwait(false);

            if (aiCall.Succeeded)
            {
                if (AiResponseParser.TryParseRecommendationPayload(aiCall.ResponseText, out var parsed) &&
                    parsed is not null)
                {
                    var validated = ApplyAntiHallucinationGuardrail(
                        parsed.Recommendations,
                        eligibleCandidates,
                        effectiveRequest.MaxResults);

                    if (validated.Count > 0)
                    {
                        var summary = string.IsNullOrWhiteSpace(parsed.Summary)
                            ? $"Gemini AI gợi ý {validated.Count} tựa sách phù hợp từ kho hàng."
                            : parsed.Summary.Trim();

                        return OperationResult<BookRecommendationResponse>.Ok(
                            new BookRecommendationResponse(
                                Recommendations: validated,
                                Source: RecommendationSource.GeminiAi,
                                Summary: summary,
                                UsedFallback: false,
                                FallbackReason: null));
                    }

                    fallbackReason = "Phản hồi Gemini AI không chứa mã sách hợp lệ nào trong tập ứng viên kho hàng.";
                }
                else
                {
                    fallbackReason = "Phản hồi Gemini AI rỗng hoặc không đúng định dạng JSON chuẩn.";
                }
            }
            else
            {
                fallbackReason = aiCall.ErrorReason ?? "Không thể kết nối tới Gemini AI.";
            }
        }
        else
        {
            fallbackReason = _aiClient is null
                ? "Chưa cấu hình client Gemini AI (chế độ cục bộ offline)."
                : "Thiếu GEMINI_API_KEY trong môi trường (chế độ cục bộ offline).";
        }

        cancellationToken.ThrowIfCancellationRequested();

        var orders = await _aiDataRepository
            .GetSaleOrdersAsync(cancellationToken)
            .ConfigureAwait(false);

        var localRecommendations = ComputeLocalFallbackRecommendations(
            eligibleCandidates,
            cartBooks,
            cartBookIds,
            customerInterest,
            orders,
            effectiveRequest.MaxResults);

        var localSummary = BuildLocalRecommendationSummary(
            localRecommendations.Count,
            cartBooks.Count > 0,
            customerInterest);

        return OperationResult<BookRecommendationResponse>.Ok(
            new BookRecommendationResponse(
                Recommendations: localRecommendations,
                Source: RecommendationSource.LocalFallback,
                Summary: localSummary,
                UsedFallback: true,
                FallbackReason: fallbackReason));
    }

    public async Task<OperationResult<SalesTrendSummaryDto>> GetSalesTrendSummaryAsync(
        AuthSession? actor,
        SalesTrendRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_authService.HasPermission(actor, UserRole.Admin))
        {
            return OperationResult<SalesTrendSummaryDto>.Fail(
                "Chỉ Quản trị viên (Admin) mới có quyền xem phân tích xu hướng bán hàng.");
        }

        var effectiveRequest = request ?? new SalesTrendRequest();
        if (effectiveRequest.TopCount < MinLimit || effectiveRequest.TopCount > MaxLimit)
        {
            return OperationResult<SalesTrendSummaryDto>.Fail(
                $"Số lượng sách bán chạy (TopCount) phải nằm trong khoảng từ {MinLimit} đến {MaxLimit}.");
        }

        DateTime? fromUtc = effectiveRequest.FromUtc.HasValue
            ? NormalizeUtc(effectiveRequest.FromUtc.Value)
            : null;
        DateTime? toUtc = effectiveRequest.ToUtc.HasValue
            ? NormalizeUtc(effectiveRequest.ToUtc.Value)
            : null;

        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value)
        {
            return OperationResult<SalesTrendSummaryDto>.Fail(
                "Thời gian bắt đầu (FromUtc) không được lớn hơn thời gian kết thúc (ToUtc).");
        }

        var allOrders = await _aiDataRepository
            .GetSaleOrdersAsync(cancellationToken)
            .ConfigureAwait(false);
        var allBooks = await _aiDataRepository
            .GetAllBooksAsync(cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<AiSaleOrderSnapshot> filteredQuery = allOrders;
        if (fromUtc.HasValue)
        {
            var fromBound = fromUtc.Value;
            filteredQuery = filteredQuery.Where(o => NormalizeUtc(o.CreatedAtUtc) >= fromBound);
        }

        if (toUtc.HasValue)
        {
            var toBound = toUtc.Value;
            filteredQuery = filteredQuery.Where(o => NormalizeUtc(o.CreatedAtUtc) <= toBound);
        }

        var filteredOrders = filteredQuery.ToList();
        var totalOrders = filteredOrders.Count;
        var totalRevenue = filteredOrders.Sum(o => o.TotalAmount);
        var totalBooksSold = filteredOrders.SelectMany(o => o.Items).Sum(i => i.Quantity);

        var booksById = allBooks.ToDictionary(b => b.Id);
        var topSellingBooks = filteredOrders
            .SelectMany(o => o.Items)
            .GroupBy(i => i.BookId)
            .Select(group =>
            {
                var quantitySold = group.Sum(i => i.Quantity);
                var revenue = group.Sum(i => i.LineTotal);
                var sample = group.Last();
                booksById.TryGetValue(group.Key, out var liveBook);

                return new TopSellingBookDto(
                    BookId: group.Key,
                    Isbn: liveBook?.Isbn ?? sample.BookIsbnSnapshot,
                    Title: liveBook?.Title ?? sample.BookTitleSnapshot,
                    CategoryName: liveBook?.CategoryName ?? string.Empty,
                    QuantitySold: quantitySold,
                    Revenue: revenue,
                    CurrentStock: liveBook?.StockQuantity ?? 0);
            })
            .OrderByDescending(b => b.QuantitySold)
            .ThenByDescending(b => b.Revenue)
            .ThenBy(b => b.BookId)
            .Take(effectiveRequest.TopCount)
            .ToList();

        string fallbackReason;
        if (_aiClient is { IsConfigured: true })
        {
            var prompt = BuildSalesTrendPrompt(
                totalOrders,
                totalBooksSold,
                totalRevenue,
                topSellingBooks,
                fromUtc,
                toUtc);

            var aiCall = await TryInvokeAiWithTimeoutAsync(prompt, cancellationToken)
                .ConfigureAwait(false);

            if (aiCall.Succeeded)
            {
                if (AiResponseParser.TryExtractSalesTrendInsight(aiCall.ResponseText, out var aiInsight))
                {
                    return OperationResult<SalesTrendSummaryDto>.Ok(
                        new SalesTrendSummaryDto(
                            TotalOrders: totalOrders,
                            TotalBooksSold: totalBooksSold,
                            TotalRevenue: totalRevenue,
                            TopSellingBooks: topSellingBooks,
                            InsightText: aiInsight,
                            Source: RecommendationSource.GeminiAi,
                            UsedFallback: false,
                            FallbackReason: null));
                }

                fallbackReason = "Phản hồi nhận xét xu hướng từ Gemini AI rỗng hoặc không hợp lệ.";
            }
            else
            {
                fallbackReason = aiCall.ErrorReason ?? "Không thể kết nối tới Gemini AI.";
            }
        }
        else
        {
            fallbackReason = _aiClient is null
                ? "Chưa cấu hình client Gemini AI (chế độ cục bộ offline)."
                : "Thiếu GEMINI_API_KEY trong môi trường (chế độ cục bộ offline).";
        }

        cancellationToken.ThrowIfCancellationRequested();

        var localInsight = BuildLocalSalesTrendInsight(
            totalOrders,
            totalBooksSold,
            totalRevenue,
            topSellingBooks);

        return OperationResult<SalesTrendSummaryDto>.Ok(
            new SalesTrendSummaryDto(
                TotalOrders: totalOrders,
                TotalBooksSold: totalBooksSold,
                TotalRevenue: totalRevenue,
                TopSellingBooks: topSellingBooks,
                InsightText: localInsight,
                Source: RecommendationSource.LocalFallback,
                UsedFallback: true,
                FallbackReason: fallbackReason));
    }

    private async Task<(bool Succeeded, string? ResponseText, string? ErrorReason)> TryInvokeAiWithTimeoutAsync(
        string prompt,
        CancellationToken callerCancellationToken)
    {
        callerCancellationToken.ThrowIfCancellationRequested();

        using var timeoutCts = new CancellationTokenSource(_aiTimeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            callerCancellationToken,
            timeoutCts.Token);

        try
        {
            var response = await _aiClient!
                .GenerateContentAsync(prompt, linkedCts.Token)
                .ConfigureAwait(false);

            return (true, response, null);
        }
        catch (OperationCanceledException) when (callerCancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return (false, null, $"Hết thời gian chờ phản hồi Gemini AI ({_aiTimeout.TotalSeconds:0.##}s).");
        }
        catch (TimeoutException ex)
        {
            return (false, null, $"Gemini AI hết thời gian phản hồi: {ex.Message}");
        }
        catch (Exception ex)
        {
            return (false, null, $"Lỗi khi gọi Gemini AI: {ex.Message}");
        }
    }

    private static IReadOnlyList<RecommendedBookDto> ApplyAntiHallucinationGuardrail(
        IReadOnlyList<ParsedAiRecommendationItem> rawRecommendations,
        IReadOnlyList<AiBookSnapshot> eligibleCandidates,
        int maxResults)
    {
        var eligibleById = eligibleCandidates.ToDictionary(b => b.Id);
        var seenBookIds = new HashSet<int>();
        var validated = new List<RecommendedBookDto>(Math.Min(maxResults, rawRecommendations.Count));

        foreach (var item in rawRecommendations)
        {
            if (validated.Count >= maxResults)
            {
                break;
            }

            if (!eligibleById.TryGetValue(item.BookId, out var book))
            {
                continue;
            }

            if (!seenBookIds.Add(book.Id))
            {
                continue;
            }

            var reason = string.IsNullOrWhiteSpace(item.Reason)
                ? $"Sách phù hợp với nhu cầu tại quầy (thể loại {book.CategoryName})."
                : item.Reason.Trim();

            var score = double.IsFinite(item.Score) && item.Score >= 0d
                ? Math.Round(item.Score, 4)
                : 0.5d;

            validated.Add(new RecommendedBookDto(
                BookId: book.Id,
                Isbn: book.Isbn,
                Title: book.Title,
                Author: book.Author,
                CategoryName: book.CategoryName,
                UnitPrice: book.UnitPrice,
                StockQuantity: book.StockQuantity,
                RelevanceScore: score,
                Reason: reason));
        }

        return validated;
    }

    private static IReadOnlyList<RecommendedBookDto> ComputeLocalFallbackRecommendations(
        IReadOnlyList<AiBookSnapshot> eligibleCandidates,
        IReadOnlyList<AiBookSnapshot> cartBooks,
        HashSet<int> cartBookIds,
        string? customerInterest,
        IReadOnlyList<AiSaleOrderSnapshot> orders,
        int maxResults)
    {
        var coOccurrenceCounts = new Dictionary<int, int>();
        var totalSoldByBookId = new Dictionary<int, int>();

        foreach (var order in orders)
        {
            var distinctBookIdsInOrder = new HashSet<int>();
            foreach (var item in order.Items)
            {
                distinctBookIdsInOrder.Add(item.BookId);
                totalSoldByBookId[item.BookId] = totalSoldByBookId.TryGetValue(item.BookId, out var existingQty)
                    ? existingQty + item.Quantity
                    : item.Quantity;
            }

            if (cartBookIds.Count > 0 && distinctBookIdsInOrder.Overlaps(cartBookIds))
            {
                foreach (var bookId in distinctBookIdsInOrder)
                {
                    if (cartBookIds.Contains(bookId))
                    {
                        continue;
                    }

                    coOccurrenceCounts[bookId] = coOccurrenceCounts.TryGetValue(bookId, out var existingCount)
                        ? existingCount + 1
                        : 1;
                }
            }
        }

        var cartCategoryIds = new HashSet<int>(cartBooks.Select(b => b.CategoryId));
        var cartAuthors = new HashSet<string>(
            cartBooks.Select(b => b.Author.Trim()).Where(a => a.Length > 0),
            StringComparer.OrdinalIgnoreCase);

        var interestTokens = ExtractInterestTokens(customerInterest);

        var scored = new List<(AiBookSnapshot Book, double Score, int TotalSold, string Reason)>(eligibleCandidates.Count);
        foreach (var candidate in eligibleCandidates)
        {
            double score = 0d;
            var reasonParts = new List<string>();

            // Signal 1: Historical Co-occurrence in SaleOrders
            if (coOccurrenceCounts.TryGetValue(candidate.Id, out var coCount) && coCount > 0)
            {
                score += coCount * 50.0d;
                reasonParts.Add($"Thường mua kèm với sách trong giỏ ({coCount} hóa đơn)");
            }

            // Signal 2: Same Category or Same Author as books in cart
            if (cartCategoryIds.Contains(candidate.CategoryId))
            {
                score += 25.0d;
                reasonParts.Add($"Cùng thể loại '{candidate.CategoryName}' với sách trong giỏ");
            }

            if (!string.IsNullOrWhiteSpace(candidate.Author) &&
                cartAuthors.Contains(candidate.Author.Trim()))
            {
                score += 25.0d;
                reasonParts.Add($"Cùng tác giả {candidate.Author}");
            }

            // Signal 3: Case-insensitive CustomerInterest match on Title, CategoryName, Author
            if (!string.IsNullOrWhiteSpace(customerInterest))
            {
                var interestScore = ComputeInterestScore(candidate, customerInterest, interestTokens, out var matchLabel);
                if (interestScore > 0d)
                {
                    score += interestScore;
                    reasonParts.Add(matchLabel);
                }
            }

            // Signal 4: Sales Popularity (Bestseller)
            totalSoldByBookId.TryGetValue(candidate.Id, out var totalSold);
            if (totalSold > 0)
            {
                score += 5.0d + Math.Log2(1.0d + totalSold) * 3.0d;
                if (reasonParts.Count == 0)
                {
                    reasonParts.Add($"Sách bán chạy tại cửa hàng (đã bán {totalSold} cuốn)");
                }
            }

            var reason = reasonParts.Count > 0
                ? string.Join("; ", reasonParts) + "."
                : $"Sách đang sẵn hàng thuộc thể loại '{candidate.CategoryName}', phù hợp giới thiệu thêm.";

            scored.Add((candidate, Math.Round(score, 2), totalSold, reason));
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.TotalSold)
            .ThenByDescending(x => x.Book.StockQuantity)
            .ThenBy(x => x.Book.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Book.Id)
            .Take(maxResults)
            .Select(x => new RecommendedBookDto(
                BookId: x.Book.Id,
                Isbn: x.Book.Isbn,
                Title: x.Book.Title,
                Author: x.Book.Author,
                CategoryName: x.Book.CategoryName,
                UnitPrice: x.Book.UnitPrice,
                StockQuantity: x.Book.StockQuantity,
                RelevanceScore: x.Score,
                Reason: x.Reason))
            .ToList();
    }

    private static IReadOnlyList<string> ExtractInterestTokens(string? customerInterest)
    {
        if (string.IsNullOrWhiteSpace(customerInterest))
        {
            return Array.Empty<string>();
        }

        return customerInterest
            .Split(KeywordSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static double ComputeInterestScore(
        AiBookSnapshot candidate,
        string fullPhrase,
        IReadOnlyList<string> tokens,
        out string matchLabel)
    {
        double score = 0d;
        var matchedFields = new List<string>();

        if (candidate.Title.Contains(fullPhrase, StringComparison.OrdinalIgnoreCase))
        {
            score += 45.0d;
            matchedFields.Add("tên sách");
        }

        if (candidate.CategoryName.Contains(fullPhrase, StringComparison.OrdinalIgnoreCase))
        {
            score += 40.0d;
            matchedFields.Add("thể loại");
        }

        if (candidate.Author.Contains(fullPhrase, StringComparison.OrdinalIgnoreCase))
        {
            score += 45.0d;
            matchedFields.Add("tác giả");
        }

        foreach (var token in tokens)
        {
            if (candidate.Title.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 10.0d;
                if (!matchedFields.Contains("tên sách"))
                {
                    matchedFields.Add("tên sách");
                }
            }

            if (candidate.CategoryName.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 8.0d;
                if (!matchedFields.Contains("thể loại"))
                {
                    matchedFields.Add("thể loại");
                }
            }

            if (candidate.Author.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                score += 10.0d;
                if (!matchedFields.Contains("tác giả"))
                {
                    matchedFields.Add("tác giả");
                }
            }
        }

        matchLabel = matchedFields.Count > 0
            ? $"Khớp nhu cầu khách '{fullPhrase}' theo {string.Join(", ", matchedFields)}"
            : string.Empty;

        return score;
    }

    private static string BuildRecommendationPrompt(
        IReadOnlyList<AiBookSnapshot> cartBooks,
        string? customerInterest,
        IReadOnlyList<AiBookSnapshot> eligibleCandidates,
        int maxResults)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Bạn là Trợ lý AI bán hàng tại quầy nhà sách BookstorePOS.");
        sb.AppendLine("NHIỆM VỤ: Chọn tối đa " + maxResults + " cuốn sách phù hợp nhất TỪ DANH SÁCH ỨNG VIÊN bên dưới.");
        sb.AppendLine("QUY TẮC BẮT BUỘC: CHỈ dùng bookId có trong danh sách ứng viên, KHÔNG bịa sách ngoài kho, KHÔNG lặp bookId.");
        sb.AppendLine();

        if (cartBooks.Count > 0)
        {
            sb.AppendLine("Sách hiện đang trong giỏ hàng:");
            foreach (var b in cartBooks)
            {
                sb.AppendLine($"- [bookId={b.Id}] {b.Title} | Tác giả: {b.Author} | Thể loại: {b.CategoryName}");
            }
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(customerInterest))
        {
            sb.AppendLine($"Nhu cầu khách hàng: {customerInterest}");
            sb.AppendLine();
        }

        sb.AppendLine("Danh sách sách ứng viên hợp lệ trong kho:");
        foreach (var candidate in eligibleCandidates.Take(MaxPromptCandidates))
        {
            sb.AppendLine(
                $"- bookId={candidate.Id} | Title={candidate.Title} | Author={candidate.Author} | Category={candidate.CategoryName} | Price={candidate.UnitPrice:0} | Stock={candidate.StockQuantity}");
        }

        sb.AppendLine();
        sb.AppendLine("Trả về DUY NHẤT JSON theo đúng định dạng sau (không giải thích thêm):");
        sb.AppendLine("{ \"summary\": \"Tóm tắt ngắn tiếng Việt\", \"recommendations\": [ { \"bookId\": 1, \"reason\": \"Lý do ngắn gọn tiếng Việt\", \"score\": 0.95 } ] }");

        return sb.ToString();
    }

    private static string BuildSalesTrendPrompt(
        int totalOrders,
        int totalBooksSold,
        decimal totalRevenue,
        IReadOnlyList<TopSellingBookDto> topSellingBooks,
        DateTime? fromUtc,
        DateTime? toUtc)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Bạn là chuyên gia phân tích kinh doanh cho nhà sách BookstorePOS.");
        sb.AppendLine("Dựa CHÍNH XÁC trên số liệu thực tế sau (KHÔNG bịa số liệu mới), viết nhận xét ngắn gọn 2-4 câu bằng tiếng Việt về xu hướng bán hàng và gợi ý nhập kho:");
        if (fromUtc.HasValue || toUtc.HasValue)
        {
            sb.AppendLine($"- Khoảng thời gian (UTC): {(fromUtc?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "Tất cả")} -> {(toUtc?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "Hiện tại")}");
        }

        sb.AppendLine($"- Tổng số hóa đơn: {totalOrders}");
        sb.AppendLine($"- Tổng số sách đã bán: {totalBooksSold}");
        sb.AppendLine($"- Tổng doanh thu: {totalRevenue:N0} VND");

        if (topSellingBooks.Count > 0)
        {
            sb.AppendLine("- Top sách bán chạy:");
            foreach (var b in topSellingBooks)
            {
                sb.AppendLine($"  * {b.Title} ({b.CategoryName}): bán {b.QuantitySold} cuốn, doanh thu {b.Revenue:N0} VND, tồn hiện tại {b.CurrentStock}");
            }
        }

        sb.AppendLine("Trả về JSON: { \"insight\": \"Nội dung nhận xét tiếng Việt\" }");
        return sb.ToString();
    }

    private static string BuildLocalRecommendationSummary(
        int recommendationCount,
        bool hasCart,
        string? customerInterest)
    {
        if (recommendationCount == 0)
        {
            return "Không có sách phù hợp để gợi ý ở chế độ cục bộ.";
        }

        if (hasCart && !string.IsNullOrWhiteSpace(customerInterest))
        {
            return $"Đề xuất {recommendationCount} tựa sách (Fallback nội bộ) dựa trên giỏ hàng, lịch sử mua kèm và nhu cầu '{customerInterest}'.";
        }

        if (hasCart)
        {
            return $"Đề xuất {recommendationCount} tựa sách (Fallback nội bộ) dựa trên lịch sử mua kèm, cùng thể loại và cùng tác giả với giỏ hàng.";
        }

        if (!string.IsNullOrWhiteSpace(customerInterest))
        {
            return $"Đề xuất {recommendationCount} tựa sách (Fallback nội bộ) khớp với nhu cầu '{customerInterest}'.";
        }

        return $"Đề xuất {recommendationCount} tựa sách bán chạy và sẵn hàng (Fallback nội bộ).";
    }

    private static string BuildLocalSalesTrendInsight(
        int totalOrders,
        int totalBooksSold,
        decimal totalRevenue,
        IReadOnlyList<TopSellingBookDto> topSellingBooks)
    {
        if (totalOrders == 0)
        {
            return "Chưa phát sinh hóa đơn bán hàng nào trong khoảng thời gian đã chọn. Dữ liệu xu hướng sẽ tự động cập nhật khi có giao dịch tại quầy POS.";
        }

        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        var avgOrder = Math.Round(totalRevenue / totalOrders, 0, MidpointRounding.AwayFromZero);
        var sb = new StringBuilder();
        sb.Append(
            $"Trong giai đoạn thống kê, cửa hàng ghi nhận {totalOrders} hóa đơn với tổng {totalBooksSold} cuốn sách bán ra, đạt doanh thu {totalRevenue.ToString("#,##0", viCulture)} ₫ (trung bình {avgOrder.ToString("#,##0", viCulture)} ₫/hóa đơn).");

        if (topSellingBooks.Count > 0)
        {
            var leader = topSellingBooks[0];
            sb.Append(
                $" Tựa sách dẫn đầu là \"{leader.Title}\" ({leader.CategoryName}) với {leader.QuantitySold} cuốn ({leader.Revenue.ToString("#,##0", viCulture)} ₫, tồn hiện tại: {leader.CurrentStock}).");

            var lowStockLeaders = topSellingBooks.Where(b => b.CurrentStock <= 5).ToList();
            if (lowStockLeaders.Count > 0)
            {
                var names = string.Join(", ", lowStockLeaders.Take(3).Select(b => $"\"{b.Title}\" (còn {b.CurrentStock})"));
                sb.Append($" Lưu ý ưu tiên nhập thêm kho cho các đầu sách bán chạy sắp hết hàng: {names}.");
            }
        }

        return sb.ToString();
    }

    private static DateTime NormalizeUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value;
}
