using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

public sealed class GetDigitalTicketPdfUseCase(
    IReservationsOnlinePaymentsApi reservations,
    IDigitalTicketPdfReadRepository sales)
{
    public async Task<DigitalSalePdfData?> ExecuteAsync(Guid passengerUserId, string ticketCode,
        CancellationToken cancellationToken = default)
    {
        if (passengerUserId == Guid.Empty || string.IsNullOrWhiteSpace(ticketCode))
            throw new OnlinePaymentValidationException("Se requiere un pasajero y código de pasaje válido.");
        var ticket = await reservations.GetOwnedPassengerTicketPdfDetailsAsync(passengerUserId, ticketCode, cancellationToken);
        if (ticket is null) return null;
        var sale = await sales.GetSaleForTicketAsync(passengerUserId, ticket.ReservationId, cancellationToken);
        if (sale is null) return null;
        return new DigitalSalePdfData(sale.SaleCode, ticket.CompanyName, ticket.Origin, ticket.Destination,
            ticket.VehicleName, ticket.VehicleModelName, ticket.DepartureAtUtc, ticket.TerminalName,
            [new DigitalTicketPdfItem(ticket.TicketCode, ticket.PassengerFirstNames, ticket.PassengerLastNames,
                ticket.DocumentNumber, ticket.SeatNumber, ticket.Floor, sale.UnitPrice)]);
    }
}
