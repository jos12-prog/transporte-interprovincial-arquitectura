using TransportPlatform.Modules.SalesPayments.Application.Contracts;
using TransportPlatform.Modules.SalesPayments.Domain.Entities;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.SalesPayments.Application.UseCases;

public sealed class CreateCounterSaleUseCase(
    ICounterSaleTransactionCoordinator transactionCoordinator,
    ICounterSaleTripReader tripReader,
    IReservationsCounterSalesApi reservationsApi,
    TimeProvider timeProvider)
{
    public async Task<CounterSaleResult> ExecuteAsync(
        Guid agencyId,
        CounterSaleActor actor,
        CreateCounterSaleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);
        if (agencyId == Guid.Empty || actor.UserId == Guid.Empty || actor.CompanyId == Guid.Empty ||
            !actor.AgencyIds.Contains(agencyId) || actor.Role is not ("agent" or "agency_admin"))
        {
            throw new CounterSaleConflictException("The user is not allowed to sell for this agency.");
        }

        if (request.ClientRequestId == Guid.Empty)
        {
            throw new CounterSaleValidationException("clientRequestId must be a non-empty GUID.");
        }

        var existing = await transactionCoordinator.FindExistingAsync(agencyId, request.ClientRequestId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        ValidateSeatAndPassengerInputs(request);

        var trip = await tripReader.GetTripAsync(request.TripId, cancellationToken);
        if (trip is null)
        {
            throw new CounterSaleNotFoundException("The trip was not found.");
        }

        if (trip.CompanyId != actor.CompanyId || trip.AgencyId != agencyId)
        {
            throw new CounterSaleConflictException("The trip does not belong to the selected agency.");
        }

        if (!trip.IsScheduled || trip.DepartureAtUtc <= timeProvider.GetUtcNow())
        {
            throw new CounterSaleConflictException("A cancelled or departed trip cannot be sold.");
        }

        if (!string.Equals(trip.Currency, "PEN", StringComparison.Ordinal) || trip.Price <= 0)
        {
            throw new CounterSaleConflictException("The trip does not have a valid PEN price snapshot.");
        }

        var total = trip.Price * request.TripSeatIds.Count;
        try
        {
            Payment.ValidateForSale(request.PaymentMethod, total, request.AmountReceived, request.OperationCode);
        }
        catch (ArgumentException exception)
        {
            throw new CounterSaleValidationException(exception.Message);
        }

        var passengers = request.Passengers.Select(ValidatePassenger).ToArray();

        var normalizedRequest = request with
        {
            Passengers = passengers.Select(passenger => new CounterSalePassengerInput(
                passenger.Dni, passenger.FirstNames, passenger.LastNames, passenger.Phone)).ToArray()
        };

        return await transactionCoordinator.CreateAsync(
            actor.CompanyId, agencyId, actor.UserId, normalizedRequest, reservationsApi, cancellationToken);
    }

    private static void ValidateSeatAndPassengerInputs(CreateCounterSaleRequest request)
    {
        if (request.TripId == Guid.Empty)
        {
            throw new CounterSaleValidationException("tripId must be a non-empty GUID.");
        }

        if (request.TripSeatIds is null || request.TripSeatIds.Count is < 1 or > 10)
        {
            throw new CounterSaleValidationException("A counter sale must contain between 1 and 10 seats.");
        }

        if (request.TripSeatIds.Any(id => id == Guid.Empty) || request.TripSeatIds.Distinct().Count() != request.TripSeatIds.Count)
        {
            throw new CounterSaleValidationException("Trip seat identifiers must be non-empty and unique.");
        }

        if (request.Passengers is null || request.Passengers.Count != request.TripSeatIds.Count || request.Passengers.Any(item => item is null))
        {
            throw new CounterSaleValidationException("Passenger details are required for every selected seat.");
        }
    }

    private static CounterSalePassengerInput ValidatePassenger(CounterSalePassengerInput passenger)
    {
        if (passenger.Dni is not null && (passenger.Dni.Length != 8 || passenger.Dni.Any(character => character is < '0' or > '9')))
        {
            throw new CounterSaleValidationException("DNI must contain exactly eight digits.");
        }

        if (string.IsNullOrWhiteSpace(passenger.FirstNames) || string.IsNullOrWhiteSpace(passenger.LastNames))
        {
            throw new CounterSaleValidationException("Passenger first names and last names are required.");
        }

        if (string.IsNullOrWhiteSpace(passenger.Phone) || passenger.Phone.Length != 9 || passenger.Phone[0] != '9' ||
            passenger.Phone.Any(character => character is < '0' or > '9'))
        {
            throw new CounterSaleValidationException("Passenger phone must contain nine digits and start with 9.");
        }

        return passenger with { FirstNames = passenger.FirstNames.Trim(), LastNames = passenger.LastNames.Trim() };
    }
}
