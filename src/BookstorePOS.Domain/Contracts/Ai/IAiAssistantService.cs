using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Domain.Contracts.Common;

namespace BookstorePOS.Domain.Contracts.Ai;

public interface IAiAssistantService
{
    Task<OperationResult<BookRecommendationResponse>> RecommendBooksAsync(
        AuthSession? actor,
        BookRecommendationRequest? request = null,
        CancellationToken cancellationToken = default);

    Task<OperationResult<SalesTrendSummaryDto>> GetSalesTrendSummaryAsync(
        AuthSession? actor,
        SalesTrendRequest? request = null,
        CancellationToken cancellationToken = default);
}
