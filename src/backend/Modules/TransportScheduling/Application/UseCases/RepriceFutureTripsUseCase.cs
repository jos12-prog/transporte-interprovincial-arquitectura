using TransportPlatform.Modules.TransportScheduling.Application.Contracts;

namespace TransportPlatform.Modules.TransportScheduling.Application.UseCases;

public sealed class RepriceFutureTripsUseCase(ITripFareRepricingCoordinator coordinator)
{
    public Task<int> ExecuteAsync(Guid companyId, Guid routeId, CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty || routeId == Guid.Empty)
            throw new ArgumentException("Company and route identifiers are required.");
        return coordinator.RepriceFutureTripsAsync(companyId, routeId, cancellationToken);
    }
}
