using System.Data;
using System.Data.Common;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Host;

/// <summary>Uses MI03's lifecycle contract to lock and validate a trip in MI04's open transaction.</summary>
public sealed class EfTripReservationGuard(TimeProvider timeProvider) : ITripReservationGuard
{
    public async Task<bool> LockActiveTripAsync(Guid tripId, DbTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        var connection = transaction.Connection ?? throw new InvalidOperationException("The reservation transaction has no database connection.");
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT status, departure_at_utc FROM transport_scheduling.trips WHERE id = @trip_id FOR UPDATE";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "trip_id";
        parameter.Value = tripId;
        command.Parameters.Add(parameter);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return false;
        var status = reader.GetString(0);
        var departureAtUtc = reader.GetFieldValue<DateTimeOffset>(1);
        return string.Equals(status, "Scheduled", StringComparison.Ordinal) && departureAtUtc > timeProvider.GetUtcNow();
    }
}
