namespace TransportPlatform.Modules.TransportScheduling.Application.UseCases;

public sealed record RecurringTripCandidate(DateOnly ServiceDate, TimeOnly LocalDepartureTime,
    DateTimeOffset DepartureAtUtc, DateTimeOffset ArrivalAtUtc);

public sealed class RecurringTripCandidateGenerator
{
    private const int MaximumDays = 62;
    private const int MaximumCandidates = 300;
    private static readonly TimeZoneInfo LimaZone = ResolveLimaZone();

    public IReadOnlyList<RecurringTripCandidate> Generate(DateOnly fromDate, DateOnly toDate,
        IReadOnlyCollection<DayOfWeek> weekdays, IReadOnlyCollection<TimeOnly> departureTimes,
        int durationMinutes)
    {
        ArgumentNullException.ThrowIfNull(weekdays);
        ArgumentNullException.ThrowIfNull(departureTimes);
        if (toDate < fromDate) throw new ArgumentException("The end date must not precede the start date.", nameof(toDate));
        if (fromDate.DayNumber is var start && toDate.DayNumber - start + 1 > MaximumDays)
            throw new ArgumentOutOfRangeException(nameof(toDate), $"The range cannot exceed {MaximumDays} days.");
        if (weekdays.Count == 0 || departureTimes.Count == 0)
            throw new ArgumentException("At least one weekday and departure time are required.");
        if (durationMinutes <= 0) throw new ArgumentOutOfRangeException(nameof(durationMinutes));

        var results = new List<RecurringTripCandidate>();
        for (var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            if (!weekdays.Contains(date.DayOfWeek)) continue;
            foreach (var departureTime in departureTimes.Order())
            {
                if (results.Count >= MaximumCandidates)
                    throw new ArgumentOutOfRangeException(nameof(departureTimes), $"A batch cannot exceed {MaximumCandidates} candidates.");
                var localDeparture = date.ToDateTime(departureTime, DateTimeKind.Unspecified);
                var localArrival = localDeparture.AddMinutes(durationMinutes);
                var departureUtc = TimeZoneInfo.ConvertTimeToUtc(localDeparture, LimaZone);
                var arrivalUtc = TimeZoneInfo.ConvertTimeToUtc(localArrival, LimaZone);
                results.Add(new RecurringTripCandidate(date, departureTime,
                    new DateTimeOffset(departureUtc, TimeSpan.Zero), new DateTimeOffset(arrivalUtc, TimeSpan.Zero)));
            }
        }
        return results;
    }

    private static TimeZoneInfo ResolveLimaZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
    }
}
