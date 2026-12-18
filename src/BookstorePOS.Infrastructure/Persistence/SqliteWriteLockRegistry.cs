using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;

namespace BookstorePOS.Infrastructure.Persistence;

internal static class SqliteWriteLockRegistry
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DatabaseWriteLocks = new(StringComparer.OrdinalIgnoreCase);

    public static SemaphoreSlim GetLock(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var lockKey = ResolveLockKey(connectionString);
        return DatabaseWriteLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
    }

    private static string ResolveLockKey(string connectionString)
    {
        try
        {
            var builder = new SqliteConnectionStringBuilder(connectionString);
            if (!string.IsNullOrWhiteSpace(builder.DataSource) &&
                !string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetFullPath(builder.DataSource);
            }
        }
        catch (ArgumentException)
        {
            // Fallback to raw connection string when parsing fails.
        }

        return connectionString.Trim();
    }
}
