using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class ReservationDomainTests
{
    [Fact]
    public void ReservationCreatesHeldSeatsAndExpiresTenMinutesAfterCreation()
    {
        var createdAt = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.FromHours(-5));
        var reservation = CreateReservation(TripSeatIds(2), createdAt);

        Assert.Equal(ReservationStatus.Held, reservation.Status);
        Assert.Equal(ReservationChannel.Digital, reservation.Channel);
        Assert.Equal(createdAt.ToUniversalTime(), reservation.CreatedAtUtc);
        Assert.Equal(createdAt.ToUniversalTime().AddMinutes(10), reservation.ExpiresAtUtc);
        Assert.NotNull(reservation.HoldTokenHash);
        Assert.All(reservation.Seats, seat => Assert.Equal(ReservationStatus.Held, seat.Status));
    }

    [Fact]
    public void CancelTransitionsReservationAndAllSeatsToCancelled()
    {
        var reservation = CreateReservation(TripSeatIds(2), DateTimeOffset.UtcNow);

        reservation.Cancel();

        Assert.Equal(ReservationStatus.Cancelled, reservation.Status);
        Assert.All(reservation.Seats, seat => Assert.Equal(ReservationStatus.Cancelled, seat.Status));
        Assert.Throws<InvalidOperationException>(reservation.Cancel);
    }

    [Fact]
    public void ExpireRequiresElapsedHoldDurationAndTransitionsAllSeats()
    {
        var reservation = CreateReservation(TripSeatIds(2), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => reservation.Expire(reservation.ExpiresAtUtc!.Value.AddTicks(-1)));
        reservation.Expire(reservation.ExpiresAtUtc!.Value);

        Assert.Equal(ReservationStatus.Expired, reservation.Status);
        Assert.All(reservation.Seats, seat => Assert.Equal(ReservationStatus.Expired, seat.Status));
        Assert.Throws<InvalidOperationException>(() => reservation.Cancel());
    }

    [Fact]
    public void ReservationRequiresOneToTenUniqueNonEmptySeatIds()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.Throws<ArgumentOutOfRangeException>(() => CreateReservation([], now));
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateReservation(TripSeatIds(11), now));
        Assert.Throws<ArgumentException>(() => CreateReservation([Guid.NewGuid(), Guid.Empty], now));

        var repeatedId = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => CreateReservation([repeatedId, repeatedId], now));
        Assert.Equal(10, CreateReservation(TripSeatIds(10), now).Seats.Count);
    }

    [Fact]
    public void CounterReservationStartsConfirmedWithoutDigitalHoldData()
    {
        var reservation = Reservation.CreateCounterConfirmed(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), TripSeatIds(2), DateTimeOffset.UtcNow);

        Assert.Equal(ReservationChannel.Counter, reservation.Channel);
        Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
        Assert.Null(reservation.HoldTokenHash);
        Assert.Null(reservation.ExpiresAtUtc);
        Assert.All(reservation.Seats, seat => Assert.Equal(ReservationStatus.Confirmed, seat.Status));
        Assert.Throws<InvalidOperationException>(reservation.Cancel);
        Assert.Throws<InvalidOperationException>(() => reservation.Expire(DateTimeOffset.UtcNow.AddDays(1)));
        Assert.Throws<InvalidOperationException>(reservation.Confirm);
    }

    [Fact]
    public void DigitalReservationCanConfirmOnceAndCannotExpireAfterConfirmation()
    {
        var reservation = CreateReservation(TripSeatIds(1), DateTimeOffset.UtcNow);

        reservation.Confirm();

        Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
        Assert.All(reservation.Seats, seat => Assert.Equal(ReservationStatus.Confirmed, seat.Status));
        Assert.Throws<InvalidOperationException>(reservation.Confirm);
        Assert.Throws<InvalidOperationException>(() => reservation.Expire(DateTimeOffset.UtcNow.AddDays(1)));
    }

    [Fact]
    public void TripSeatCanBeConfirmedDirectlyOnlyWhenAvailable()
    {
        var seat = new TripSeat(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1);

        seat.Confirm();

        Assert.Equal(TripSeatStatus.Confirmed, seat.Status);
        Assert.Throws<InvalidOperationException>(seat.Confirm);
        Assert.Throws<InvalidOperationException>(seat.Hold);

        var heldSeat = new TripSeat(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2);
        heldSeat.Hold();
        Assert.Throws<InvalidOperationException>(heldSeat.Confirm);
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("123456789")]
    [InlineData("1234A678")]
    public void PassengerDetailsRejectInvalidDni(string dni)
    {
        Assert.Throws<ArgumentException>(() => new PassengerDetails(dni, "Ana", "Pérez", "987654321"));
    }

    [Theory]
    [InlineData("812345678")]
    [InlineData("91234567")]
    [InlineData("91234567A")]
    public void PassengerDetailsRejectInvalidPhone(string phone)
    {
        Assert.Throws<ArgumentException>(() => new PassengerDetails("12345678", "Ana", "Pérez", phone));
    }

    [Fact]
    public void PassengerDetailsAllowsMissingDniButRequiresPhone()
    {
        var passenger = new PassengerDetails(null, "Ana", "Pérez", "987654321");
        Assert.Null(passenger.Dni);
        Assert.Equal("987654321", passenger.Phone);
        Assert.Throws<ArgumentException>(() => new PassengerDetails(null, "Ana", "Pérez", ""));
    }

    [Fact]
    public void ConfirmedReservationSeatCanStorePassengerAndIssueOneTicket()
    {
        var reservation = Reservation.CreateCounterConfirmed(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), TripSeatIds(1), DateTimeOffset.UtcNow);
        var seat = Assert.Single(reservation.Seats);
        var passenger = new PassengerDetails("12345678", " Ana ", " Pérez ", "987654321");

        seat.AssignPassenger(passenger);
        var ticket = seat.IssueTicket("RA-T000001", DateTimeOffset.UtcNow);

        Assert.Equal("Ana", seat.Passenger!.FirstNames);
        Assert.Equal("Pérez", seat.Passenger.LastNames);
        Assert.Same(ticket, seat.Ticket);
        Assert.Equal(TicketStatus.Issued, ticket.Status);
        Assert.Equal(seat.Id, ticket.ReservationSeatId);
        Assert.Throws<InvalidOperationException>(() => seat.IssueTicket("RA-T000001", DateTimeOffset.UtcNow));
        var secondReservation = Reservation.CreateCounterConfirmed(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), TripSeatIds(1), DateTimeOffset.UtcNow);
        var secondSeat = Assert.Single(secondReservation.Seats);
        secondSeat.AssignPassenger(passenger);
        Assert.NotEqual(ticket.Code, secondSeat.IssueTicket("RA-T000002", DateTimeOffset.UtcNow).Code);
    }

    [Fact]
    public void TicketRequiresPassengerOnConfirmedSeat()
    {
        var reservation = CreateReservation(TripSeatIds(1), DateTimeOffset.UtcNow);
        var seat = Assert.Single(reservation.Seats);

        Assert.Throws<InvalidOperationException>(() => seat.IssueTicket("RA-T000001", DateTimeOffset.UtcNow));
    }

    private static Reservation CreateReservation(IEnumerable<Guid> tripSeatIds, DateTimeOffset createdAt) =>
        Reservation.CreateDigitalHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "token-hash", tripSeatIds, createdAt);

    private static Guid[] TripSeatIds(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();
}
