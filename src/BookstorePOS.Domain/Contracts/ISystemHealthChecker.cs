namespace BookstorePOS.Domain.Contracts;

public interface ISystemHealthChecker
{
    SystemHealthStatus Check(string storeName);
}
