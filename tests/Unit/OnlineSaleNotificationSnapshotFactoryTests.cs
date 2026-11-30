using TransportPlatform.Modules.Reservations.Application.Services;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Shared.Contracts.Trips;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class OnlineSaleNotificationSnapshotFactoryTests
{
    [Fact]
    public void CreateIncludesMinimalContactAndSortedSeatsOnlyWithConsent()
    {
        var now = DateTimeOffset.Parse("2026-11-30T12:00:00Z");
        var reservation = CreateReservation(now, consent: true);
        var trip = new OnlineTripPaymentDetails(Guid.NewGuid(), reservation.CompanyId, reservation.AgencyId,
            10m, "PEN", true, "Ayacucho", "Huanta", now.AddDays(1));

        var result = OnlineSaleNotificationSnapshotFactory.Create(reservation, trip,
            [(12, "María Elena"), (3, "Otro pasajero")]);

        Assert.True(result.WhatsappConsent);
        Assert.Equal(now, result.WhatsappConsentAtUtc);
        Assert.Equal("María", result.PassengerFirstName);
        Assert.Equal("912345678", result.ContactPhone);
        Assert.Equal("Ayacucho", result.Origin);
        Assert.Equal("Huanta", result.Destination);
        Assert.Equal(new[] { 3, 12 }, result.SeatNumbers);
    }

    [Fact]
    public void CreateOmitsNameAndPhoneWithoutConsent()
    {
        var reservation = CreateReservation(DateTimeOffset.UtcNow, consent: false);
        var trip = new OnlineTripPaymentDetails(Guid.NewGuid(), reservation.CompanyId, reservation.AgencyId,
            10m, "PEN", true, "Ayacucho", "Huanta", DateTimeOffset.UtcNow.AddDays(1));

        var result = OnlineSaleNotificationSnapshotFactory.Create(reservation, trip, [(1, "Pasajero")]);

        Assert.False(result.WhatsappConsent);
        Assert.Null(result.WhatsappConsentAtUtc);
        Assert.Null(result.PassengerFirstName);
        Assert.Null(result.ContactPhone);
    }

    private static Reservation CreateReservation(DateTimeOffset now, bool consent)
    {
        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), "hold-token-hash", [Guid.NewGuid(), Guid.NewGuid()], now);
        reservation.UpdateContactDetails("912345678", "test@example.com", consent, now);
        return reservation;
    }
}
