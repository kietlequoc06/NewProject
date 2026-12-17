namespace BookstorePOS.Domain.Contracts;

public sealed record SystemHealthStatus(bool IsHealthy, string StoreName, string Message);
