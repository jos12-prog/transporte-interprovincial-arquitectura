using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

/// <summary>
/// Arma los datos del PDF de pasajes de una reserva digital propia, agrupados por pasajero
/// (una página por pasajero y un QR por asiento). Devuelve null si la reserva no existe, es ajena,
/// no tiene pasajes emitidos o la clave de pasajero no pertenece a la reserva.
/// </summary>
public sealed partial class GetReservationTicketsPdfUseCase(
    IReservationsOnlinePaymentsApi reservations,
    IDigitalTicketPdfReadRepository sales)
{
    private const int MaxNameLength = 60;

    public async Task<ReservationTicketsPdf?> ExecuteAsync(Guid passengerUserId, Guid reservationId, string? passengerKey,
        CancellationToken cancellationToken = default)
    {
        if (passengerUserId == Guid.Empty || reservationId == Guid.Empty) return null;
        var details = await reservations.GetOwnedReservationTicketsAsync(passengerUserId, reservationId, cancellationToken);
        if (details is null || details.Tickets.Count == 0) return null;
        var sale = await sales.GetSaleForTicketAsync(passengerUserId, reservationId, cancellationToken);
        if (sale is null) return null;

        var showFloor = details.Tickets.Select(ticket => ticket.Floor).Distinct().Count() > 1;
        var passengers = details.Tickets
            .GroupBy(ticket => ticket.PassengerKey, StringComparer.Ordinal)
            .Select(group =>
            {
                var tickets = group.OrderBy(ticket => ticket.SeatNumber).ThenBy(ticket => ticket.Floor).ToArray();
                var first = tickets[0];
                return new GroupedPdfPassenger(group.Key, first.FirstNames, first.LastNames, first.DocumentNumber,
                    tickets.Select(ticket => new GroupedPdfTicket(ticket.TicketCode, ticket.SeatNumber, ticket.Floor)).ToArray());
            })
            .OrderBy(passenger => passenger.Tickets[0].SeatNumber).ThenBy(passenger => passenger.Tickets[0].Floor)
            .ToArray();

        if (passengerKey is not null)
        {
            passengers = passengers.Where(passenger =>
                string.Equals(passenger.PassengerKey, passengerKey.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            if (passengers.Length == 0) return null;
        }

        var data = new GroupedDigitalSalePdfData(sale.SaleCode, details.CompanyName, details.Origin, details.Destination,
            details.VehicleName, details.VehicleModelName, details.DepartureAtUtc, details.TerminalName, showFloor, passengers);
        return new ReservationTicketsPdf(data, BuildFileName(sale.SaleCode, passengers));
    }

    /// <summary>"código.pdf", o "código-nombre.pdf" cuando el PDF contiene un solo pasajero.</summary>
    public static string BuildFileName(string code, IReadOnlyList<GroupedPdfPassenger> passengers)
    {
        if (passengers.Count != 1) return $"{code}.pdf";
        var slug = Slugify($"{passengers[0].FirstNames} {passengers[0].LastNames}");
        return slug.Length == 0 ? $"{code}.pdf" : $"{code}-{slug}.pdf";
    }

    private static string Slugify(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark) builder.Append(character);
        var slug = NonAlphanumeric().Replace(builder.ToString().ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > MaxNameLength) slug = slug[..MaxNameLength].TrimEnd('-');
        return slug;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();
}
