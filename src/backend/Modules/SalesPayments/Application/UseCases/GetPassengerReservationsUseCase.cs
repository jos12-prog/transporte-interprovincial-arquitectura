using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

public sealed class GetPassengerReservationsUseCase(IReservationsOnlinePaymentsApi reservations)
{
    public Task<IReadOnlyList<OnlinePassengerReservationSummary>> ExecuteAsync(Guid passengerUserId,
        CancellationToken cancellationToken = default)
    {
        if (passengerUserId == Guid.Empty)
            throw new OnlinePaymentValidationException("Se requiere una sesión de pasajero.");
        return reservations.GetPassengerReservationsAsync(passengerUserId, cancellationToken);
    }
}
