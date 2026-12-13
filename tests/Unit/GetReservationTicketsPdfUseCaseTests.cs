using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Application.UseCases;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Reservations;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class GetReservationTicketsPdfUseCaseTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid ReservationId = Guid.NewGuid();
    private const string KeyAna = "00000000000000000000000000000001";
    private const string KeyLuis = "00000000000000000000000000000003";

    private static OnlineReservationTicket Ticket(int seat, int floor, string code, string first, string last, string key) =>
        new(Guid.NewGuid(), seat, floor, code, "Dni", "12345678", first, last, key);

    private static GetReservationTicketsPdfUseCase Create(params OnlineReservationTicket[] tickets) =>
        new(new FakeApi(tickets.Length == 0 ? null : new OnlineReservationTicketsDetails(ReservationId, Guid.NewGuid(),
            Guid.NewGuid(), "Andes Express", "Ayacucho", "Lima", DateTimeOffset.UtcNow.AddDays(1), "Bus 1", "Modelo",
            "Terminal Huamanga", tickets)), new FakeSales());

    private static readonly OnlineReservationTicket[] Tickets =
    [
        Ticket(1, 1, "RA-T000001", "Ana María", "Núñez Quispe", KeyAna),
        Ticket(2, 1, "RA-T000002", "Luis", "Pérez", KeyLuis),
        Ticket(3, 1, "RA-T000003", "Ana María", "Núñez Quispe", KeyAna)
    ];

    [Fact]
    public async Task WithoutFilterReturnsOnePagePerPassengerAndCodeOnlyFileName()
    {
        var result = await Create(Tickets).ExecuteAsync(Owner, ReservationId, null);

        Assert.NotNull(result);
        Assert.Equal("RA-V000010.pdf", result.FileName);
        Assert.Equal(2, result.Data.Passengers.Count);
        Assert.Equal([1, 3], result.Data.Passengers[0].Tickets.Select(ticket => ticket.SeatNumber));
        Assert.False(result.Data.ShowFloor);
    }

    [Fact]
    public async Task FilterByKeyReturnsOnlyThatPassengerAndNamesTheFile()
    {
        var result = await Create(Tickets).ExecuteAsync(Owner, ReservationId, KeyAna);

        Assert.NotNull(result);
        var passenger = Assert.Single(result.Data.Passengers);
        Assert.Equal(KeyAna, passenger.PassengerKey);
        Assert.Equal("RA-V000010-ana-maria-nunez-quispe.pdf", result.FileName);
    }

    [Fact]
    public async Task UnknownKeyForeignOwnerOrUnknownReservationReturnNull()
    {
        var useCase = Create(Tickets);
        Assert.Null(await useCase.ExecuteAsync(Owner, ReservationId, "ffffffffffffffffffffffffffffffff"));
        Assert.Null(await useCase.ExecuteAsync(Guid.NewGuid(), ReservationId, null));
        Assert.Null(await useCase.ExecuteAsync(Owner, Guid.NewGuid(), null));
        Assert.Null(await useCase.ExecuteAsync(Guid.Empty, ReservationId, null));
        Assert.Null(await Create().ExecuteAsync(Owner, ReservationId, null));
    }

    [Fact]
    public async Task ShowsFloorWhenTheTripHasSeatsOnMoreThanOneFloorEvenIfFiltered()
    {
        var result = await Create(Ticket(1, 1, "RA-T000001", "Ana", "Q", KeyAna), Ticket(30, 2, "RA-T000002", "Luis", "P", KeyLuis))
            .ExecuteAsync(Owner, ReservationId, KeyAna);

        Assert.NotNull(result);
        Assert.True(result.Data.ShowFloor);
    }

    [Fact]
    public void FileNameIsAsciiLowercaseHyphenatedAndCappedAtSixtyCharacters()
    {
        var longName = new GroupedPdfPassenger("k", "José   Ñandú", new string('a', 80) + "ó!", null, []);
        var name = GetReservationTicketsPdfUseCase.BuildFileName("RA-V1", [longName]);
        Assert.StartsWith("RA-V1-jose-nandu-aaaa", name);
        Assert.Equal("RA-V1-".Length + 60 + ".pdf".Length, name.Length);
        Assert.Equal("RA-V1.pdf", GetReservationTicketsPdfUseCase.BuildFileName("RA-V1", [longName, longName]));
        Assert.Equal("RA-V1.pdf", GetReservationTicketsPdfUseCase.BuildFileName("RA-V1",
            [new GroupedPdfPassenger("k", "---", "!!", null, [])]));
    }

    private sealed class FakeSales : IDigitalTicketPdfReadRepository
    {
        public Task<DigitalTicketSaleInfo?> GetSaleForTicketAsync(Guid passengerUserId, Guid reservationId,
            CancellationToken cancellationToken = default) => Task.FromResult<DigitalTicketSaleInfo?>(
            passengerUserId == Owner && reservationId == ReservationId ? new("RA-V000010", 25m) : null);
    }

    private sealed class FakeApi(OnlineReservationTicketsDetails? details) : IReservationsOnlinePaymentsApi
    {
        public Task<OnlineReservationTicketsDetails?> GetOwnedReservationTicketsAsync(Guid passengerUserId,
            Guid reservationId, CancellationToken cancellationToken = default) => Task.FromResult(
            passengerUserId == Owner && details?.ReservationId == reservationId ? details : null);

        public Task<OnlineReservationPaymentSummary?> GetOwnedPaymentReservationAsync(Guid reservationId, Guid passengerUserId,
            CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<OnlinePassengerReservationSummary>> GetPassengerReservationsAsync(Guid passengerUserId,
            CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<OnlinePassengerTicketPdfDetails?> GetOwnedPassengerTicketPdfDetailsAsync(Guid passengerUserId,
            string ticketCode, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<ConfirmedOnlineReservation> ConfirmOwnedReservationAsync(ConfirmOnlineReservationRequest request,
            CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> ReleaseOwnedReservationAsync(ReleaseOnlineReservationRequest request,
            CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }
}
