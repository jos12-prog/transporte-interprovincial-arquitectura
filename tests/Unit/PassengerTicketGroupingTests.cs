using TransportPlatform.Modules.Reservations.Application.Services;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class PassengerTicketGroupingTests
{
    private static PassengerGroupingSeat Seat(Guid id, int number, string? type, string? document, string first = "Ana",
        string last = "Quispe", int floor = 1) => new(id, number, floor, type, document, first, last);

    [Fact]
    public void SameDocumentWithDifferentFormatGroupsAndUsesSmallestSeatId()
    {
        var low = new Guid("00000000-0000-0000-0000-000000000001");
        var high = new Guid("ffffffff-0000-0000-0000-000000000001");
        var groups = PassengerTicketGrouping.Group([
            Seat(high, 3, "Dni", " 12 345 678 "), Seat(low, 1, "Dni", "12345678", "Otra", "Persona")]);

        var group = Assert.Single(groups);
        Assert.Equal(low.ToString("N"), group.PassengerKey);
        Assert.Equal([1, 3], group.Seats.Select(seat => seat.SeatNumber));
    }

    [Fact]
    public void DifferentDocumentsOrDocumentTypesAreSeparatedAndOrderedBySmallestSeat()
    {
        var groups = PassengerTicketGrouping.Group([
            Seat(Guid.NewGuid(), 5, "Dni", "11111111"), Seat(Guid.NewGuid(), 2, "Dni", "22222222"),
            Seat(Guid.NewGuid(), 9, "Ce", "11111111"), Seat(Guid.NewGuid(), 7, "Dni", "11111111")]);

        Assert.Equal(3, groups.Count);
        Assert.Equal([2, 5, 9], groups.Select(group => group.Seats[0].SeatNumber));
        Assert.Equal([5, 7], groups[1].Seats.Select(seat => seat.SeatNumber));
    }

    [Fact]
    public void MissingDocumentGroupsByNamesIgnoringAccentsCaseAndSpaces()
    {
        var groups = PassengerTicketGrouping.Group([
            Seat(Guid.NewGuid(), 1, null, null, "José  María", "Núñez"),
            Seat(Guid.NewGuid(), 2, null, "   ", " jose maria ", "NUNEZ"),
            Seat(Guid.NewGuid(), 3, null, "", "Luis", "Núñez")]);

        Assert.Equal(2, groups.Count);
        Assert.Equal([1, 2], groups[0].Seats.Select(seat => seat.SeatNumber));
    }

    [Fact]
    public void PassengerKeyIsStableOpaqueAndIndependentOfInputOrder()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var seats = new[] { Seat(first, 1, "Dni", "87654321", "Marta", "Huamán"), Seat(second, 2, "Dni", "87654321") };

        var forward = PassengerTicketGrouping.Group(seats).Single().PassengerKey;
        var reversed = PassengerTicketGrouping.Group(seats.Reverse()).Single().PassengerKey;

        Assert.Equal(forward, reversed);
        Assert.Equal(32, forward.Length);
        Assert.Equal(new[] { first, second }.Min().ToString("N"), forward);
        Assert.DoesNotContain("87654321", forward);
        Assert.DoesNotContain("marta", forward, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(forward, PassengerTicketGrouping.KeysBySeat(seats)[second]);
    }
}
