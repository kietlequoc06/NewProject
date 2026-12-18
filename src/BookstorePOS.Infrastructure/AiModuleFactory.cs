using BookstorePOS.Domain.Contracts.Ai;

namespace BookstorePOS.Infrastructure;

public static class AiModuleFactory
{
    public static IBookstoreAiEnvironment CreateForSqlite(
        string connectionString,
        IAiTextGenerationClient? aiClient = null,
        TimeSpan? aiTimeout = null)
    {
        throw new NotImplementedException("Implemented in T-010 by Dev.");
    }

    public static IBookstoreAiEnvironment CreateForSqliteFromEnvironment(string connectionString)
    {
        throw new NotImplementedException("Implemented in T-010 by Dev.");
    }
}
