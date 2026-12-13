using System.Globalization;
using System.Text;

namespace TransportPlatform.Modules.Reservations.Application.Services;

/// <summary>Datos mínimos de un asiento de la reserva necesarios para agrupar pasajes por pasajero.</summary>
public sealed record PassengerGroupingSeat(
    Guid ReservationSeatId,
    int SeatNumber,
    int Floor,
    string? DocumentType,
    string? DocumentNumber,
    string FirstNames,
    string LastNames);

/// <summary>Pasajero resultante: clave pública opaca y sus asientos en orden ascendente.</summary>
public sealed record PassengerTicketGroup(string PassengerKey, IReadOnlyList<PassengerGroupingSeat> Seats);

/// <summary>
/// Regla pura de agrupamiento de pasajes por pasajero. La clave natural es tipo + número de documento normalizados;
/// sin documento, nombres + apellidos normalizados. La clave pública es el menor <c>ReservationSeatId</c> del grupo
/// (formato N), por lo que no contiene documento ni nombre.
/// </summary>
public static class PassengerTicketGrouping
{
    public static IReadOnlyList<PassengerTicketGroup> Group(IEnumerable<PassengerGroupingSeat> seats)
    {
        ArgumentNullException.ThrowIfNull(seats);
        return seats
            .GroupBy(NaturalKey, StringComparer.Ordinal)
            .Select(group =>
            {
                var ordered = group.OrderBy(seat => seat.SeatNumber).ThenBy(seat => seat.Floor)
                    .ThenBy(seat => seat.ReservationSeatId).ToArray();
                var key = group.Min(seat => seat.ReservationSeatId).ToString("N");
                return new PassengerTicketGroup(key, ordered);
            })
            .OrderBy(group => group.Seats[0].SeatNumber).ThenBy(group => group.Seats[0].Floor)
            .ThenBy(group => group.PassengerKey, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Devuelve la clave pública de cada asiento (ReservationSeatId → passengerKey).</summary>
    public static IReadOnlyDictionary<Guid, string> KeysBySeat(IEnumerable<PassengerGroupingSeat> seats) =>
        Group(seats).SelectMany(group => group.Seats.Select(seat => (seat.ReservationSeatId, group.PassengerKey)))
            .ToDictionary(item => item.ReservationSeatId, item => item.PassengerKey);

    internal static string NaturalKey(PassengerGroupingSeat seat)
    {
        var number = NormalizeDocument(seat.DocumentNumber);
        if (number.Length > 0)
            return $"DOC|{NormalizeDocument(seat.DocumentType)}|{number}";
        return $"NAME|{NormalizeName(seat.FirstNames)}|{NormalizeName(seat.LastNames)}";
    }

    private static string NormalizeDocument(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
            if (!char.IsWhiteSpace(character)) builder.Append(character);
        return builder.ToString().ToUpperInvariant();
    }

    private static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark) builder.Append(character);
        var collapsed = string.Join(' ', builder.ToString().Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return collapsed.ToUpperInvariant();
    }
}
