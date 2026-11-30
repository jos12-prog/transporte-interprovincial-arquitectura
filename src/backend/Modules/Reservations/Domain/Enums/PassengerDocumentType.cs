using System.Text.Json.Serialization;

namespace TransportPlatform.Modules.Reservations.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<PassengerDocumentType>))]
public enum PassengerDocumentType
{
    Dni = 0,
    Ce = 1,
    Passport = 2
}
