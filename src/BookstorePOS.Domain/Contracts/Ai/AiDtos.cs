using BookstorePOS.Domain.Enums;

namespace BookstorePOS.Domain.Contracts.Ai;

public sealed record BookRecommendationRequest(
    IReadOnlyList<int>? CartBookIds = null,
    string? CustomerInterest = null,
    int MaxResults = 5,
    bool OnlyInStock = true);

public sealed record RecommendedBookDto(
    int BookId,
    string Isbn,
    string Title,
    string Author,
    string CategoryName,
    decimal UnitPrice,
    int StockQuantity,
    double RelevanceScore,
    string Reason);

public sealed record BookRecommendationResponse(
    IReadOnlyList<RecommendedBookDto> Recommendations,
    RecommendationSource Source,
    string Summary,
    bool UsedFallback,
    string? FallbackReason = null);

public sealed record SalesTrendRequest(
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    int TopCount = 5);

public sealed record TopSellingBookDto(
    int BookId,
    string Isbn,
    string Title,
    string CategoryName,
    int QuantitySold,
    decimal Revenue,
    int CurrentStock);

public sealed record SalesTrendSummaryDto(
    int TotalOrders,
    int TotalBooksSold,
    decimal TotalRevenue,
    IReadOnlyList<TopSellingBookDto> TopSellingBooks,
    string InsightText,
    RecommendationSource Source,
    bool UsedFallback,
    string? FallbackReason = null);
