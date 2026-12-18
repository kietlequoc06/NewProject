using BookstorePOS.Domain.Contracts.Inventory;
using BookstorePOS.Infrastructure.Inventory;

namespace BookstorePOS.Infrastructure;

public static class InventoryModuleFactory
{
    public static IBookstoreInventoryEnvironment CreateForSqlite(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return new BookstoreInventoryEnvironment(connectionString);
    }
}
