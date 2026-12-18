using BookstorePOS.Domain.Contracts.Pos;
using BookstorePOS.Infrastructure.Pos;

namespace BookstorePOS.Infrastructure;

public static class PosModuleFactory
{
    public static IBookstorePosEnvironment CreateForSqlite(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return new BookstorePosEnvironment(connectionString);
    }
}
