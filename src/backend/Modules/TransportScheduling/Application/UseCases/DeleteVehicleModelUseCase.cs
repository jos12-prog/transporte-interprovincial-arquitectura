using TransportPlatform.Modules.TransportScheduling.Application.Contracts;

namespace TransportPlatform.Modules.TransportScheduling.Application.UseCases;

public sealed class DeleteVehicleModelUseCase(IVehicleModelAdministrationRepository repository)
{
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) throw new VehicleModelValidationException("Vehicle model id is required.");
        if (await repository.GetVehicleModelAsync(id, cancellationToken) is null)
            throw new VehicleModelNotFoundException("Vehicle model was not found.");
        var vehicleCount = await repository.GetVehicleCountAsync(id, cancellationToken);
        if (vehicleCount > 0)
            throw new VehicleModelConflictException($"Vehicle model is used by {vehicleCount} vehicle(s).", vehicleCount);
        await repository.DeleteVehicleModelAsync(id, cancellationToken);
    }
}
