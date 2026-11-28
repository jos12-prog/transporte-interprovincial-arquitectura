namespace TransportPlatform.Modules.Reservations.Domain.Entities;

public sealed record PassengerDetails
{
    public string? Dni { get; }
    public string FirstNames { get; }
    public string LastNames { get; }
    public string Phone { get; }

    // EF Core usa este constructor sin parámetros (el de menos parámetros) al leer la BD.
    // Así las ventas registradas antes de que el celular fuera obligatorio se pueden leer;
    // las reglas de negocio se validan solo al crear datos nuevos con el constructor público.
    private PassengerDetails()
    {
        FirstNames = string.Empty;
        LastNames = string.Empty;
        Phone = string.Empty;
    }

    public PassengerDetails(string? dni, string firstNames, string lastNames, string phone)
    {
        if (dni is not null && (dni.Length != 8 || dni.Any(character => character is < '0' or > '9')))
        {
            throw new ArgumentException("DNI must contain exactly eight digits.", nameof(dni));
        }

        if (string.IsNullOrWhiteSpace(firstNames))
        {
            throw new ArgumentException("Passenger first names are required.", nameof(firstNames));
        }

        if (string.IsNullOrWhiteSpace(lastNames))
        {
            throw new ArgumentException("Passenger last names are required.", nameof(lastNames));
        }

        if (string.IsNullOrWhiteSpace(phone) || phone.Length != 9 || phone[0] != '9' || phone.Any(character => character is < '0' or > '9'))
        {
            throw new ArgumentException("Passenger phone must contain nine digits and start with 9.", nameof(phone));
        }

        Dni = dni;
        FirstNames = firstNames.Trim();
        LastNames = lastNames.Trim();
        Phone = phone;
    }
}
