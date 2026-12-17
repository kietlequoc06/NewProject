using BookstorePOS.Domain.Contracts.Auth;

namespace BookstorePOS.Infrastructure;

public static class AuthModuleFactory
{
    public static IBookstoreAuthEnvironment CreateForSqlite(string connectionString)
    {
        throw new NotImplementedException("Implemented in T-002 by Dev.");
    }
}
