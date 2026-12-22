using BookstorePOS.Domain.Contracts.Ai;
using BookstorePOS.Domain.Contracts.Customers;

namespace BookstorePOS.Infrastructure;

public static class CustomerModuleFactory
{
    public static IBookstoreCustomerEnvironment CreateForSqlite(
        string connectionString,
        IAiTextGenerationClient? aiClient = null,
        TimeSpan? aiTimeout = null)
    {
        throw new NotImplementedException("Implemented in T-012 by Dev.");
    }

    public static IBookstoreCustomerEnvironment CreateForSqliteFromEnvironment(string connectionString)
    {
        throw new NotImplementedException("Implemented in T-012 by Dev.");
    }
}
