using BookstorePOS.Domain.Contracts.Inventory;

namespace BookstorePOS.Infrastructure;

public static class InventoryModuleFactory
{
    public static IBookstoreInventoryEnvironment CreateForSqlite(string connectionString)
    {
        throw new NotImplementedException("Implemented in T-008 by Dev.");
    }
}
