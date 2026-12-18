using BookstorePOS.Domain.Contracts.Pos;

namespace BookstorePOS.Infrastructure;

public static class PosModuleFactory
{
    public static IBookstorePosEnvironment CreateForSqlite(string connectionString)
    {
        throw new NotImplementedException("Implemented in T-006 by Dev.");
    }
}
