using System.Data.Common;

namespace TransportPlatform.Host;

internal static class PostgresAdvisoryLock
{
    public const long DatabaseInitializationKey = 731204091125;

    public static async Task ExecuteAsync(
        DbConnection connection,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(action);

        await connection.OpenAsync(cancellationToken);
        var lockAcquired = false;
        try
        {
            await ExecuteLockCommandAsync(connection, "pg_advisory_lock", cancellationToken);
            lockAcquired = true;
            await action(cancellationToken);
        }
        finally
        {
            try
            {
                if (lockAcquired)
                    await ExecuteLockCommandAsync(connection, "pg_advisory_unlock", CancellationToken.None);
            }
            finally
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task ExecuteLockCommandAsync(DbConnection connection, string function, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {function}(@lock_key)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "lock_key";
        parameter.Value = DatabaseInitializationKey;
        command.Parameters.Add(parameter);
        await command.ExecuteScalarAsync(cancellationToken);
    }
}
