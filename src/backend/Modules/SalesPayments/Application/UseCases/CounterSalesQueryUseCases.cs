using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Enums;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

public sealed class GetCounterDeparturesUseCase(ICounterSalesReadRepository repository, TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo LimaTimeZone = ResolveLimaTimeZone();

    public Task<(IReadOnlyList<CounterDeparture> Departures, CounterSalesSummary Summary)> ExecuteAsync(
        Guid agencyId,
        CounterSaleActor actor,
        DateOnly? date = null,
        CancellationToken cancellationToken = default)
    {
        ValidateAgencyScope(agencyId, actor);
        var localDate = date ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), LimaTimeZone).DateTime);
        return repository.GetDeparturesAsync(agencyId, actor.UserId, localDate, cancellationToken);
    }

    internal static void ValidateAgencyScope(Guid agencyId, CounterSaleActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (agencyId == Guid.Empty || actor.UserId == Guid.Empty || actor.Role is not ("agent" or "agency_admin") ||
            !actor.AgencyIds.Contains(agencyId))
        {
            throw new CounterSaleConflictException("The user is not allowed to access this agency.");
        }
    }

    internal static TimeZoneInfo ResolveLimaTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Lima");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
        }
    }
}

public sealed class GetCounterSalesUseCase(ICounterSalesReadRepository repository, TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo LimaTimeZone = GetCounterDeparturesUseCase.ResolveLimaTimeZone();

    public async Task<CounterSalesDayResult> ExecuteAsync(
        Guid agencyId,
        CounterSaleActor actor,
        DateOnly? date = null,
        string? status = null,
        PaymentMethod? method = null,
        CancellationToken cancellationToken = default)
    {
        GetCounterDeparturesUseCase.ValidateAgencyScope(agencyId, actor);
        var localDate = date ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), LimaTimeZone).DateTime);
        var rows = await repository.GetSalesAsync(new CounterSalesQuery(agencyId, actor.UserId, localDate, status, method), cancellationToken);
        var totals = rows.GroupBy(item => item.Method).ToDictionary(group => group.Key, group => group.Sum(item => item.TotalAmount));
        return new CounterSalesDayResult(localDate, rows, rows.Sum(item => item.TotalAmount), "PEN", totals,
            rows.Sum(item => item.SeatNumbers.Count));
    }
}
