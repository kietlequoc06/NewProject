using BookstorePOS.Domain.Contracts.Auth;
using BookstorePOS.Infrastructure.Auth;

namespace BookstorePOS.Infrastructure;

public static class AuthModuleFactory
{
    public static IBookstoreAuthEnvironment CreateForSqlite(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return new BookstoreAuthEnvironment(connectionString);
    }
}
