using BookstorePOS.Domain.Contracts;

namespace BookstorePOS.Application.Services;

public sealed class SystemHealthChecker : ISystemHealthChecker
{
    private const string ReadyMessage = "Bookstore POS ready";

    public SystemHealthStatus Check(string storeName)
    {
        if (string.IsNullOrWhiteSpace(storeName))
        {
            throw new ArgumentException("Store name cannot be null or whitespace.", nameof(storeName));
        }

        var trimmedStoreName = storeName.Trim();
        return new SystemHealthStatus(true, trimmedStoreName, ReadyMessage);
    }
}
