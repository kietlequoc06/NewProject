using BookstorePOS.Domain.Contracts.Catalog;

namespace BookstorePOS.Infrastructure;

public static class CatalogModuleFactory
{
    public static IBookstoreCatalogEnvironment CreateForSqlite(string connectionString)
    {
        throw new NotImplementedException("Implemented in T-004 by Dev.");
    }
}
