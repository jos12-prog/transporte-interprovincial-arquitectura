using TransportPlatform.Modules.Reservations.Application.Contracts;
using TransportPlatform.Modules.Reservations.Application.UseCases;
using TransportPlatform.Modules.Reservations.Domain.Entities;
using TransportPlatform.Modules.Reservations.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using TransportPlatform.Shared.Contracts.Modules;
using TransportPlatform.Shared.Contracts.Trips;
using Xunit;

namespace TransportPlatform.Unit.Tests;

public sealed class ReservationUseCaseTests
{
    [Fact]
    public async Task CreateHoldAcceptsOneAndTenSeats()
    {
        var requestOne = Request(1);
        var requestTen = Request(10);
        var repository = new FakeReservationRepository();
        var useCase = new CreateReservationHoldUseCase(repository, new FrozenTimeProvider());
        repository.Seats = SeatsFor(requestOne).Concat(SeatsFor(requestTen)).ToArray();

        var passengerId = Guid.NewGuid();
        var one = await useCase.ExecuteAsync(requestOne, passengerId);
        var ten = await useCase.ExecuteAsync(requestTen, passengerId);

        Assert.NotEmpty(one.HoldToken);
        Assert.NotEmpty(ten.HoldToken);
        Assert.Equal(2, repository.CreateCount);
        Assert.Equal(10, repository.LastCreated!.Seats.Count);
    }

    [Fact]
    public async Task CreateHoldRejectsZeroAndElevenSeatsBeforeRepositoryCall()
    {
        var repository = new FakeReservationRepository();
        var useCase = new CreateReservationHoldUseCase(repository, new FrozenTimeProvider());

        var passengerId = Guid.NewGuid();
        await Assert.ThrowsAsync<ReservationValidationException>(() => useCase.ExecuteAsync(Request(0), passengerId));
        await Assert.ThrowsAsync<ReservationValidationException>(() => useCase.ExecuteAsync(Request(11), passengerId));
        var duplicate = Guid.NewGuid();
        await Assert.ThrowsAsync<ReservationValidationException>(() => useCase.ExecuteAsync(Request([duplicate, duplicate]), passengerId));

        Assert.Equal(0, repository.CreateCount);
    }

    [Fact]
    public async Task CreateHoldRequiresAuthenticatedPassengerIdentity()
    {
        var repository = new FakeReservationRepository();
        var useCase = new CreateReservationHoldUseCase(repository, new FrozenTimeProvider());

        await Assert.ThrowsAsync<ReservationValidationException>(() => useCase.ExecuteAsync(Request(1), Guid.Empty));

        Assert.Equal(0, repository.CreateCount);
    }

    [Fact]
    public async Task CreateHoldPropagatesRepositoryConflictWithoutPartialResult()
    {
        var repository = new FakeReservationRepository { ThrowConflict = true };
        var useCase = new CreateReservationHoldUseCase(repository, new FrozenTimeProvider());
        var request = Request(2);
        repository.Seats = SeatsFor(request);

        await Assert.ThrowsAsync<ReservationConflictException>(() => useCase.ExecuteAsync(request, Guid.NewGuid()));
        Assert.Equal(1, repository.CreateCount);
    }

    [Fact]
    public async Task ReleaseHoldHashesTokenAndUsesControlledUtcClock()
    {
        var repository = new FakeReservationRepository { CancelResult = true };
        var clock = new FrozenTimeProvider();
        var useCase = new ReleaseReservationHoldUseCase(repository, clock);
        const string token = "opaque-hold-token";
        var now = clock.GetUtcNow();

        var passengerId = Guid.NewGuid();
        await useCase.ExecuteAsync(Guid.NewGuid(), passengerId, token);

        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))), repository.CancelTokenHash);
        Assert.Equal(now, repository.CancelNowUtc);
        Assert.Equal(passengerId, repository.CancelPassengerUserId);
    }

    [Fact]
    public async Task ReleaseHoldReturnsNotFoundForInvalidTokenOrMissingHold()
    {
        var useCase = new ReleaseReservationHoldUseCase(new FakeReservationRepository(), new FrozenTimeProvider());

        await Assert.ThrowsAsync<ReservationNotFoundException>(() => useCase.ExecuteAsync(Guid.NewGuid(), Guid.NewGuid(), "wrong-token"));
    }

    [Fact]
    public async Task ReleaseHoldReturnsNotFoundWhenRepositoryRejectsPassengerOwnership()
    {
        var repository = new FakeReservationRepository { CancelResult = false };
        var useCase = new ReleaseReservationHoldUseCase(repository, new FrozenTimeProvider());

        await Assert.ThrowsAsync<ReservationNotFoundException>(() => useCase.ExecuteAsync(Guid.NewGuid(), Guid.NewGuid(), "valid-looking-token"));
        Assert.NotNull(repository.CancelPassengerUserId);
    }

    [Fact]
    public async Task UpdateCheckoutStoresPassengerPerSeatAndContactConsent()
    {
        var passengerId = Guid.NewGuid();
        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            passengerId, "token-hash", [Guid.NewGuid(), Guid.NewGuid()], new FrozenTimeProvider().GetUtcNow());
        var repository = new FakeReservationRepository { CheckoutReservation = reservation };
        var useCase = new UpdateReservationCheckoutUseCase(repository, new FrozenTimeProvider());
        var inputs = reservation.Seats.Select((seat, index) => new ReservationPassengerInput(seat.Id,
            PassengerDocumentType.Dni, $"1234567{index}", $"Ana{index}", "Pérez")).ToArray();

        await useCase.ExecuteAsync(reservation.Id, passengerId,
            new UpdateReservationCheckoutRequest("987654321", "ana@example.test", true, inputs));

        Assert.Equal("ana@example.test", reservation.ContactEmail);
        Assert.Equal(new FrozenTimeProvider().GetUtcNow(), reservation.WhatsappConsentAtUtc);
        Assert.Equal(2, reservation.Seats.Count(seat => seat.Passenger is not null));
        Assert.Equal(1, repository.CheckoutSaveCount);
    }

    [Theory]
    [InlineData(PassengerDocumentType.Dni, "1234567", "Ana", "Pérez", "987654321", "ana@example.test", "El DNI debe tener 8 dígitos.")]
    [InlineData(PassengerDocumentType.Ce, "001 234", "Ana", "Pérez", "987654321", "ana@example.test", "El número de documento no es válido: usa hasta 32 caracteres sin espacios.")]
    [InlineData(PassengerDocumentType.Dni, "12345678", " ", "Pérez", "987654321", "ana@example.test", "Ingresa los nombres del pasajero.")]
    [InlineData(PassengerDocumentType.Dni, "12345678", "Ana", "", "987654321", "ana@example.test", "Ingresa los apellidos del pasajero.")]
    [InlineData(PassengerDocumentType.Dni, "12345678", "Ana", "Pérez", "187654321", "ana@example.test", "El celular debe tener 9 dígitos y empezar con 9.")]
    [InlineData(PassengerDocumentType.Dni, "12345678", "Ana", "Pérez", "987654321", "no-es-correo", "Ingresa un correo válido.")]
    public async Task UpdateCheckoutReturnsSpanishValidationMessagesWithoutTechnicalText(PassengerDocumentType type,
        string number, string firstNames, string lastNames, string phone, string email, string expected)
    {
        var passengerId = Guid.NewGuid();
        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            passengerId, "token-hash", [Guid.NewGuid()], new FrozenTimeProvider().GetUtcNow());
        var useCase = new UpdateReservationCheckoutUseCase(new FakeReservationRepository { CheckoutReservation = reservation }, new FrozenTimeProvider());
        var request = new UpdateReservationCheckoutRequest(phone, email, false,
            [new ReservationPassengerInput(reservation.Seats.Single().Id, type, number, firstNames, lastNames)]);

        var exception = await Assert.ThrowsAsync<ReservationValidationException>(() =>
            useCase.ExecuteAsync(reservation.Id, passengerId, request));

        Assert.Equal(expected, exception.Message);
        Assert.DoesNotContain("Parameter", exception.Message);
    }

    [Fact]
    public async Task UpdateCheckoutPrefixesPassengerPositionWhenThereAreSeveralPassengers()
    {
        var passengerId = Guid.NewGuid();
        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            passengerId, "token-hash", [Guid.NewGuid(), Guid.NewGuid()], new FrozenTimeProvider().GetUtcNow());
        var useCase = new UpdateReservationCheckoutUseCase(new FakeReservationRepository { CheckoutReservation = reservation }, new FrozenTimeProvider());
        var seats = reservation.Seats.ToArray();
        var request = new UpdateReservationCheckoutRequest("987654321", "ana@example.test", false,
        [
            new ReservationPassengerInput(seats[0].Id, PassengerDocumentType.Dni, "12345678", "Ana", "Pérez"),
            new ReservationPassengerInput(seats[1].Id, PassengerDocumentType.Dni, "1234", "Luis", "Rojas")
        ]);

        var exception = await Assert.ThrowsAsync<ReservationValidationException>(() =>
            useCase.ExecuteAsync(reservation.Id, passengerId, request));

        Assert.Equal("Pasajero 2: El DNI debe tener 8 dígitos.", exception.Message);
    }

    [Fact]
    public async Task UpdateCheckoutHidesOtherOwnersAndRejectsExpiredHold()
    {
        var passengerId = Guid.NewGuid();
        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            passengerId, "token-hash", [Guid.NewGuid()], new FrozenTimeProvider().GetUtcNow().AddMinutes(-11));
        var useCase = new UpdateReservationCheckoutUseCase(new FakeReservationRepository { CheckoutReservation = reservation }, new FrozenTimeProvider());
        var request = new UpdateReservationCheckoutRequest("987654321", "ana@example.test", false,
            [new ReservationPassengerInput(reservation.Seats.Single().Id, PassengerDocumentType.Dni, "12345678", "Ana", "Pérez")]);

        await Assert.ThrowsAsync<ReservationNotFoundException>(() => useCase.ExecuteAsync(reservation.Id, Guid.NewGuid(), request));
        await Assert.ThrowsAsync<ReservationConflictException>(() => useCase.ExecuteAsync(reservation.Id, passengerId,
            request, CancellationToken.None));
    }

    [Fact]
    public async Task PassengerFacingReservationMessagesAreInSpanishWithoutTechnicalText()
    {
        var passengerId = Guid.NewGuid();
        var hold = new CreateReservationHoldUseCase(new FakeReservationRepository(), new FrozenTimeProvider());
        var messages = new List<string>
        {
            (await Assert.ThrowsAsync<ReservationValidationException>(() => hold.ExecuteAsync(Request(0), passengerId))).Message,
            (await Assert.ThrowsAsync<ReservationValidationException>(() => hold.ExecuteAsync(Request(1), Guid.Empty))).Message,
            (await Assert.ThrowsAsync<ReservationValidationException>(() => hold.ExecuteAsync(new CreateReservationHoldRequest(Guid.Empty, [Guid.NewGuid()]), passengerId))).Message,
            (await Assert.ThrowsAsync<ReservationValidationException>(() => hold.ExecuteAsync(Request([Guid.Empty]), passengerId))).Message,
            (await Assert.ThrowsAsync<ReservationNotFoundException>(() => hold.ExecuteAsync(Request(1), passengerId))).Message
        };
        Assert.Equal("Selecciona entre 1 y 10 asientos.", messages[0]);

        var release = new ReleaseReservationHoldUseCase(new FakeReservationRepository(), new FrozenTimeProvider());
        messages.Add((await Assert.ThrowsAsync<ReservationNotFoundException>(() =>
            release.ExecuteAsync(Guid.NewGuid(), passengerId, "token"))).Message);
        Assert.Equal("La retención no existe o no te pertenece.", messages[^1]);

        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            passengerId, "token-hash", [Guid.NewGuid()], new FrozenTimeProvider().GetUtcNow().AddMinutes(-11));
        var checkout = new UpdateReservationCheckoutUseCase(new FakeReservationRepository { CheckoutReservation = reservation }, new FrozenTimeProvider());
        var checkoutRequest = new UpdateReservationCheckoutRequest("987654321", "ana@example.test", false,
            [new ReservationPassengerInput(reservation.Seats.Single().Id, PassengerDocumentType.Dni, "12345678", "Ana", "Pérez")]);
        var notFound = (await Assert.ThrowsAsync<ReservationNotFoundException>(() =>
            checkout.ExecuteAsync(reservation.Id, Guid.NewGuid(), checkoutRequest))).Message;
        var inactive = (await Assert.ThrowsAsync<ReservationConflictException>(() =>
            checkout.ExecuteAsync(reservation.Id, passengerId, checkoutRequest))).Message;
        Assert.Equal("La reserva no existe o no te pertenece.", notFound);
        Assert.Equal("La retención ya no está activa. Vuelve a elegir tus asientos.", inactive);
        messages.AddRange([notFound, inactive]);

        var map = new GetTripSeatMapUseCase(new FakeSchedulingApi(), new FakeReservationRepository());
        messages.Add((await Assert.ThrowsAsync<ReservationValidationException>(() => map.ExecuteAsync(Guid.Empty))).Message);
        messages.Add((await Assert.ThrowsAsync<ReservationNotFoundException>(() => map.ExecuteAsync(Guid.NewGuid()))).Message);
        Assert.Equal("El viaje no existe o ya no está disponible.", messages[^1]);

        Assert.All(messages, message =>
        {
            Assert.DoesNotContain("Parameter", message);
            Assert.DoesNotMatch(@"\b(was|were|not found|required|must|is no longer|hold)\b", message);
            Assert.Matches("[áéíóúñ.¿]|^[A-Z][a-z]", message);
        });
    }

    [Fact]
    public async Task ExpirationUseCaseSkipsPendingPaymentReservationsAndUsesUtcClock()
    {
        var pendingReservationId = Guid.NewGuid();
        var expiredWithoutPaymentId = Guid.NewGuid();
        var repository = new FakeReservationRepository
        {
            ExpiredIds = [pendingReservationId, expiredWithoutPaymentId]
        };
        var paymentStatuses = new FakeOnlinePaymentReservationStatusApi
            { PendingIds = new HashSet<Guid> { pendingReservationId } };
        var clock = new FrozenTimeProvider();
        var useCase = new ExpireReservationHoldsUseCase(repository, paymentStatuses, clock);

        var expiredCount = await useCase.ExecuteAsync();

        Assert.Equal(1, expiredCount);
        Assert.Equal(clock.GetUtcNow(), repository.ExpireNowUtc);
        Assert.Equal(new[] { pendingReservationId, expiredWithoutPaymentId }, paymentStatuses.QueriedIds);
        Assert.Equal(new[] { pendingReservationId }, repository.PendingReservationIdsAtExpiration);
    }

    private static CreateReservationHoldRequest Request(int count) => Request(Guid.NewGuid(), Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray());

    private static CreateReservationHoldRequest Request(IReadOnlyCollection<Guid> ids) =>
        Request(Guid.NewGuid(), ids);

    private static CreateReservationHoldRequest Request(Guid tripId, IReadOnlyCollection<Guid> ids) => new(tripId, ids);

    private static TripSeat[] SeatsFor(CreateReservationHoldRequest request) => request.TripSeatIds
        .Select((id, index) => new TripSeat(id, Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Guid.Parse("22222222-2222-2222-2222-222222222222"), request.TripId, index + 1))
        .ToArray();

    private sealed class FakeSchedulingApi : ITransportSchedulingApi
    {
        public Task<IReadOnlyList<string>> GetActiveRouteCitiesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
        public Task<OnlineTripPaymentDetails?> GetOnlineTripPaymentDetailsAsync(Guid tripId, CancellationToken cancellationToken = default) =>
            Task.FromResult<OnlineTripPaymentDetails?>(null);
        public Task<IReadOnlyList<ScheduledTripSummary>> SearchTripsAsync(TripSearchCriteria criteria, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScheduledTripSummary>>([]);
        public Task<SeatLayoutDto?> GetSeatLayoutAsync(Guid tripId, CancellationToken cancellationToken = default) =>
            Task.FromResult<SeatLayoutDto?>(null);
    }

    private sealed class FrozenTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeReservationRepository : IReservationRepository
    {
        public int CreateCount { get; private set; }
        public Reservation? LastCreated { get; private set; }
        public bool ThrowConflict { get; init; }
        public bool CancelResult { get; init; }
        public IReadOnlyList<TripSeat> Seats { get; set; } = [];
        public string? CancelTokenHash { get; private set; }
        public DateTimeOffset? CancelNowUtc { get; private set; }
        public Guid? CancelPassengerUserId { get; private set; }
        public Reservation? CheckoutReservation { get; init; }
        public int CheckoutSaveCount { get; private set; }
        public IReadOnlyList<Guid> ExpiredIds { get; init; } = [];
        public DateTimeOffset? ExpireNowUtc { get; private set; }
        public IReadOnlyCollection<Guid> PendingReservationIdsAtExpiration { get; private set; } = [];

        public Task<IReadOnlyList<TripSeat>?> GetTripSeatsAsync(Guid tripId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TripSeat>?>(Seats.Where(seat => seat.TripId == tripId).ToArray());

        public Task CreateHoldAsync(Reservation reservation, CancellationToken cancellationToken = default)
        {
            CreateCount++;
            if (ThrowConflict)
            {
                throw new ReservationConflictException("Seat already held.");
            }

            LastCreated = reservation;
            return Task.CompletedTask;
        }

        public Task<bool> CancelHoldAsync(Guid reservationId, Guid passengerUserId, string holdTokenHash, DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
        {
            CancelPassengerUserId = passengerUserId;
            CancelTokenHash = holdTokenHash;
            CancelNowUtc = nowUtc;
            return Task.FromResult(CancelResult);
        }

        public Task<Reservation?> GetOwnedReservationForCheckoutAsync(Guid reservationId, Guid passengerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(CheckoutReservation?.Id == reservationId && CheckoutReservation.PassengerUserId == passengerUserId ? CheckoutReservation : null);

        public Task SaveCheckoutChangesAsync(CancellationToken cancellationToken = default)
        {
            CheckoutSaveCount++;
            return Task.CompletedTask;
        }

        public Task<int> ExpireHoldsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
        {
            ExpireNowUtc = nowUtc;
            return Task.FromResult(ExpiredIds.Count);
        }
        public Task<int> ExpireHoldsAsync(DateTimeOffset nowUtc, IReadOnlyCollection<Guid> reservationsWithPendingPayment,
            CancellationToken cancellationToken = default)
        {
            ExpireNowUtc = nowUtc;
            PendingReservationIdsAtExpiration = reservationsWithPendingPayment;
            return Task.FromResult(ExpiredIds.Count(id => !reservationsWithPendingPayment.Contains(id)));
        }
        public Task<IReadOnlyList<Guid>> GetExpiredHoldReservationIdsAsync(DateTimeOffset nowUtc,
            CancellationToken cancellationToken = default) => Task.FromResult(ExpiredIds);
    }

    private sealed class FakeOnlinePaymentReservationStatusApi : IOnlinePaymentReservationStatusApi
    {
        public IReadOnlySet<Guid> PendingIds { get; init; } = new HashSet<Guid>();
        public IReadOnlyCollection<Guid> QueriedIds { get; private set; } = [];

        public Task<IReadOnlySet<Guid>> GetPendingReservationIdsAsync(IReadOnlyCollection<Guid> reservationIds,
            CancellationToken cancellationToken = default)
        {
            QueriedIds = reservationIds;
            return Task.FromResult<IReadOnlySet<Guid>>(PendingIds);
        }
    }
}
