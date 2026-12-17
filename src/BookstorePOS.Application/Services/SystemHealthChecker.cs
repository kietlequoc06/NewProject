using BookstorePOS.Domain.Contracts;

namespace BookstorePOS.Application.Services;

public sealed class SystemHealthChecker : ISystemHealthChecker
{
    public SystemHealthStatus Check(string storeName)
    {
        throw new NotImplementedException("Implemented in T-000 by Dev.");
    }
}
