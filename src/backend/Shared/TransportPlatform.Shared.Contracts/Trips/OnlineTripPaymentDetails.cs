namespace TransportPlatform.Shared.Contracts.Trips;

public sealed record OnlineTripPaymentDetails(
    Guid TripId,
    Guid CompanyId,
    Guid AgencyId,
    decimal Price,
    string Currency,
    bool IsScheduled,
    string Origin = "",
    string Destination = "",
    DateTimeOffset DepartureAtUtc = default,
    DateTimeOffset ArrivalAtUtc = default,
    string VehicleName = "",
    string VehicleModelName = "");
