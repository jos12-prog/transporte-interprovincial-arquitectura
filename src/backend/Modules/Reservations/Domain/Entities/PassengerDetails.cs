using TransportPlatform.Modules.Reservations.Domain.Enums;

namespace TransportPlatform.Modules.Reservations.Domain.Entities;

public sealed record PassengerDetails
{
    public string? Dni { get; }
    public PassengerDocumentType? DocumentType { get; }
    public string? DocumentNumber { get; }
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
        : this(dni is null ? null : PassengerDocumentType.Dni, dni, firstNames, lastNames, phone)
    {
    }

    public PassengerDetails(PassengerDocumentType? documentType, string? documentNumber, string firstNames, string lastNames, string phone)
    {
        if (documentType.HasValue && !Enum.IsDefined(documentType.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(documentType));
        }

        if (documentType == PassengerDocumentType.Dni &&
            (documentNumber is null || documentNumber.Length != 8 || documentNumber.Any(character => character is < '0' or > '9')))
        {
            throw new ArgumentException("DNI must contain exactly eight digits.", nameof(documentNumber));
        }

        if (documentType is PassengerDocumentType.Ce or PassengerDocumentType.Passport &&
            (string.IsNullOrWhiteSpace(documentNumber) || documentNumber.Length > 32 || documentNumber.Any(char.IsWhiteSpace)))
        {
            throw new ArgumentException("Document number is invalid.", nameof(documentNumber));
        }

        if (documentType is null && !string.IsNullOrWhiteSpace(documentNumber))
        {
            throw new ArgumentException("A document type is required when a document number is provided.", nameof(documentType));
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

        DocumentType = documentType;
        DocumentNumber = documentNumber?.Trim();
        Dni = documentType == PassengerDocumentType.Dni ? DocumentNumber : null;
        FirstNames = firstNames.Trim();
        LastNames = lastNames.Trim();
        Phone = phone;
    }
}
