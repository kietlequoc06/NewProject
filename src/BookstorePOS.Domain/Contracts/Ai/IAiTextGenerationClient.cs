namespace BookstorePOS.Domain.Contracts.Ai;

public interface IAiTextGenerationClient
{
    bool IsConfigured { get; }
    Task<string> GenerateContentAsync(string prompt, CancellationToken cancellationToken = default);
}
