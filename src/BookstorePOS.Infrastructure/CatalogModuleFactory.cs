using BookstorePOS.Domain.Contracts.Catalog;
using BookstorePOS.Infrastructure.Catalog;

namespace BookstorePOS.Infrastructure;

public static class CatalogModuleFactory
{
    public static IBookstoreCatalogEnvironment CreateForSqlite(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return new BookstoreCatalogEnvironment(connectionString);
    }
}
