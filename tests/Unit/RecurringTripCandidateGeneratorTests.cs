using TransportPlatform.Modules.TransportScheduling.Application.UseCases;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class RecurringTripCandidateGeneratorTests
{
    private readonly RecurringTripCandidateGenerator _generator = new();

    [Fact]
    public void GeneratesSelectedWeekdaysAndTimesInChronologicalOrderWithDuration()
    {
        var result = _generator.Generate(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7),
            [DayOfWeek.Monday, DayOfWeek.Wednesday], [new TimeOnly(14, 0), new TimeOnly(6, 0)], 90);

        Assert.Equal(4, result.Count);
        Assert.Equal(new DateOnly(2026, 12, 2), result[0].ServiceDate);
        Assert.Equal(new TimeOnly(6, 0), result[0].LocalDepartureTime);
        Assert.Equal(TimeSpan.Zero, result[0].DepartureAtUtc.Offset);
        Assert.Equal(TimeSpan.FromMinutes(90), result[0].ArrivalAtUtc - result[0].DepartureAtUtc);
        Assert.Equal(result.OrderBy(item => item.DepartureAtUtc), result);
    }

    [Fact]
    public void RejectsRangeLongerThanSixtyTwoDaysAndMoreThanThreeHundredCandidates()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _generator.Generate(new DateOnly(2026, 1, 1),
            new DateOnly(2026, 3, 4), [DayOfWeek.Monday], [new TimeOnly(6, 0)], 60));
        Assert.Throws<ArgumentOutOfRangeException>(() => _generator.Generate(new DateOnly(2026, 1, 1),
            new DateOnly(2026, 3, 3), Enum.GetValues<DayOfWeek>(), Enumerable.Range(0, 5)
                .Select(hour => new TimeOnly(hour, 0)).ToArray(), 60));
    }

    [Fact]
    public void RejectsMissingWeekdayOrTimeAndNonPositiveDuration()
    {
        var date = new DateOnly(2026, 12, 1);
        Assert.Throws<ArgumentException>(() => _generator.Generate(date, date, [], [new TimeOnly(6, 0)], 60));
        Assert.Throws<ArgumentException>(() => _generator.Generate(date, date, [date.DayOfWeek], [], 60));
        Assert.Throws<ArgumentOutOfRangeException>(() => _generator.Generate(date, date, [date.DayOfWeek], [new TimeOnly(6, 0)], 0));
    }
}
