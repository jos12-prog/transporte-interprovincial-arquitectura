using Npgsql;

namespace TransportPlatform.Host;

internal static class PostgresPoolConfiguration
{
    public static string WithMaximumPoolSize(string connectionString, string? configuredPoolSize)
    {
        var maximumPoolSize = string.IsNullOrWhiteSpace(configuredPoolSize)
            ? 40
            : int.TryParse(configuredPoolSize, out var parsed) && parsed > 0
                ? parsed
                : throw new InvalidOperationException("API_DB_POOL_SIZE must be a positive integer.");
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            MaxPoolSize = maximumPoolSize
        };
        return builder.ConnectionString;
    }
}
