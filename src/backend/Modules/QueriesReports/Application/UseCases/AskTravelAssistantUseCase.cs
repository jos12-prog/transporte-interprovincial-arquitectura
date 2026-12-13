using System.Globalization;
using TransportPlatform.Modules.QueriesReports.Application.Contracts;
using TransportPlatform.Shared.Contracts.Modules;

namespace TransportPlatform.Modules.QueriesReports.Application.UseCases;

public sealed class AskTravelAssistantUseCase(
    ITravelAssistantGateway travelAssistantGateway,
    ITravelAssistantCityCatalog cityCatalog,
    ISearchTripsUseCase searchTripsUseCase,
    TimeProvider timeProvider)
{
    private const string UnsupportedDestination = "Por ahora solo viajes entre Ayacucho y sus provincias.";
    private const string DestinationQuestion = "¿A qué ciudad deseas viajar?";
    private const string DateQuestion = "¿Para qué fecha futura deseas viajar? Puedo buscar hasta 60 días desde hoy.";
    private const string GeneralHelpReply = "Puedo ayudarte a buscar viajes y con dudas sobre reservas, pagos y pasajes.";
    private static readonly IReadOnlyDictionary<TravelAssistantFaqTopic, string> FaqReplies = new Dictionary<TravelAssistantFaqTopic, string>
    {
        [TravelAssistantFaqTopic.ComoReservar] = "Busca tu ruta y fecha, elige el asiento, completa los datos de cada viajero y paga con tarjeta. Recibirás tu pasaje con QR.",
        [TravelAssistantFaqTopic.MetodosPago] = "Por ahora se paga con tarjeta de crédito o débito mediante Mercado Pago. En la agencia también puedes pagar en ventanilla.",
        [TravelAssistantFaqTopic.RetencionAsientos] = "Al continuar desde la selección, tus asientos quedan reservados 10 minutos para que completes los datos y el pago.",
        [TravelAssistantFaqTopic.DescargarPasaje] = "Al terminar el pago, o en Mis viajes, usa «Descargar pasajes» para obtener el PDF con el QR de cada asiento.",
        [TravelAssistantFaqTopic.CuentaRequerida] = "Puedes buscar sin cuenta. Para elegir asiento y pagar necesitas iniciar sesión o registrarte.",
        [TravelAssistantFaqTopic.DocumentosAbordar] = "Presenta el QR de tu pasaje y el documento con el que compraste (DNI u otro)."
    };
    private static readonly string[] TravelTerms = ["viaje", "viajar", "viajes", "bus", "buses", "pasaje", "pasajes", "ruta", "rutas", "asiento", "asientos", "salida", "salidas", "reservar", "reserva"];
    private static readonly TimeZoneInfo LimaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Lima");
    private static readonly string[] PassengerCities =
    [
        "Ayacucho", "Huanta", "San Miguel", "Cangallo", "Vilcas Huamán", "Puquio", "Coracora", "Huancapi", "Querobamba"
    ];

    public async Task<TravelAssistantQueryResult> ExecuteAsync(string? message, TripQueryIntent? context = null, CancellationToken cancellationToken = default)
    {
        ValidateMessage(message);
        var todayLima = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), LimaTimeZone).DateTime);
        var activeCities = await cityCatalog.GetAllowedCitiesAsync(cancellationToken);
        var allowedCities = PassengerCities
            .Where(city => activeCities.Any(active => TravelAssistantCityMatcher.Normalize(city) == TravelAssistantCityMatcher.Normalize(active)))
            .ToArray();

        var validatedContext = ValidateContext(context, allowedCities, todayLima);
        var rawIntent = await travelAssistantGateway.InterpretAsync(message!.Trim(), todayLima, allowedCities, cancellationToken);
        var newIntent = SanitizeIntent(rawIntent);
        if (newIntent.FaqTopic is { } faqTopic && newIntent.Destination is null)
            return new TravelAssistantQueryResult(FaqReplies[faqTopic], newIntent with { ClarificationQuestion = null }, Array.Empty<TripSearchResult>(), null);
        if (validatedContext is null && !LooksLikeTravelQuery(message, newIntent))
            return new TravelAssistantQueryResult(GeneralHelpReply, newIntent with { ClarificationQuestion = null }, Array.Empty<TripSearchResult>(), null);
        var hasOnlyMissingDestinationClarification = newIntent.ClarificationQuestion is null
            || string.Equals(newIntent.ClarificationQuestion.Trim(), DestinationQuestion, StringComparison.OrdinalIgnoreCase);
        var canContinueFromContext = validatedContext?.Destination is not null && HasNewCriteria(newIntent) && hasOnlyMissingDestinationClarification;
        if (!string.IsNullOrWhiteSpace(newIntent.ClarificationQuestion) && !canContinueFromContext)
            return Clarification(newIntent, newIntent.ClarificationQuestion.Trim());

        var intent = MergeIntent(newIntent, validatedContext);
        if (canContinueFromContext) intent = intent with { ClarificationQuestion = null };

        if (!string.IsNullOrWhiteSpace(intent.ClarificationQuestion))
            return Clarification(intent, intent.ClarificationQuestion.Trim());

        var originText = string.IsNullOrWhiteSpace(intent.Origin) ? "Ayacucho" : intent.Origin.Trim();
        var originResolution = TravelAssistantCityMatcher.Resolve(originText, allowedCities);
        if (originResolution.IsAmbiguous)
            return Clarification(intent, CityClarification(originResolution.Candidates));
        var origin = originResolution.City;
        if (origin is null) return Clarification(intent, DestinationQuestion);

        if (string.IsNullOrWhiteSpace(intent.Destination))
            return Clarification(intent, DestinationQuestion);
        var destinationResolution = TravelAssistantCityMatcher.Resolve(intent.Destination, allowedCities);
        if (destinationResolution.IsAmbiguous)
            return Clarification(intent, CityClarification(destinationResolution.Candidates));
        if (destinationResolution.City is not { } destination)
            return Clarification(intent, UnsupportedDestination);
        if (TravelAssistantCityMatcher.Normalize(origin) == TravelAssistantCityMatcher.Normalize(destination))
            return Clarification(intent, "El origen y el destino deben ser ciudades distintas.");

        var serviceDate = intent.Date ?? todayLima;
        if (serviceDate < todayLima || serviceDate > todayLima.AddDays(60))
            return Clarification(intent with { Date = serviceDate, Origin = origin, Destination = destination }, DateQuestion);

        var departureFrom = intent.DepartureFrom;
        var departureTo = intent.DepartureTo;
        if (departureFrom.HasValue && departureTo.HasValue && departureFrom > departureTo)
        {
            departureFrom = null;
            departureTo = null;
        }

        var normalizedIntent = intent with
        {
            Origin = origin,
            Destination = destination,
            Date = serviceDate,
            DepartureFrom = departureFrom,
            DepartureTo = departureTo,
            MaxPrice = intent.MaxPrice is > 0 ? intent.MaxPrice : null,
            ClarificationQuestion = null,
            FaqTopic = null
        };
        var request = new SearchTripsRequest(
            origin, destination, serviceDate,
            DepartureFrom: departureFrom,
            DepartureTo: departureTo,
            MaximumPrice: normalizedIntent.MaxPrice);
        var search = await searchTripsUseCase.ExecuteAsync(request, cancellationToken);
        var trips = search.Results.OrderBy(trip => trip.DepartureAtUtc).Take(5).ToArray();
        if (trips.Length > 0)
            return new TravelAssistantQueryResult(BuildReply(normalizedIntent, trips.Length), normalizedIntent, trips, null);

        for (var offset = 1; offset <= 7 && serviceDate.AddDays(offset) <= todayLima.AddDays(60); offset++)
        {
            var nextDate = serviceDate.AddDays(offset);
            var nextSearch = await searchTripsUseCase.ExecuteAsync(request with { ServiceDate = nextDate }, cancellationToken);
            var nextTrips = nextSearch.Results.OrderBy(trip => trip.DepartureAtUtc).Take(5).ToArray();
            if (nextTrips.Length == 0) continue;
            var reply = BuildNextDepartureReply(normalizedIntent, nextDate);
            return new TravelAssistantQueryResult(reply, normalizedIntent, nextTrips, null);
        }

        return new TravelAssistantQueryResult(BuildReply(normalizedIntent, 0), normalizedIntent, Array.Empty<TripSearchResult>(), null);
    }

    private TravelAssistantQueryResult Clarification(TripQueryIntent intent, string question) =>
        new(question, intent, Array.Empty<TripSearchResult>(), question);

    private static void ValidateMessage(string? message)
    {
        var length = message?.Trim().Length ?? 0;
        if (length is >= 3 and <= 300) return;
        throw new AskTravelAssistantValidationException(new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["message"] = ["El mensaje debe tener entre 3 y 300 caracteres."]
        });
    }

    private static TripQueryIntent SanitizeIntent(TripQueryIntent intent)
    {
        var from = intent.DepartureFrom;
        var to = intent.DepartureTo;
        if (from.HasValue && to.HasValue && from > to)
        {
            from = null;
            to = null;
        }

        return intent with
        {
            Origin = CleanOptional(intent.Origin),
            Destination = CleanOptional(intent.Destination),
            DepartureFrom = from,
            DepartureTo = to,
            MaxPrice = intent.MaxPrice is > 0 ? intent.MaxPrice : null,
            ClarificationQuestion = CleanOptional(intent.ClarificationQuestion)
        };
    }

    private static string? CleanOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool HasNewCriteria(TripQueryIntent intent) =>
        intent.Origin is not null || intent.Destination is not null || intent.Date.HasValue || intent.DepartureFrom.HasValue || intent.DepartureTo.HasValue || intent.MaxPrice.HasValue;

    private static bool LooksLikeTravelQuery(string message, TripQueryIntent intent)
    {
        if (HasNewCriteria(intent)) return true;
        var normalized = TravelAssistantCityMatcher.Normalize(message);
        return TravelTerms.Any(term => normalized.Contains(term, StringComparison.Ordinal));
    }

    private static TripQueryIntent? ValidateContext(TripQueryIntent? context, IReadOnlyCollection<string> allowedCities, DateOnly today)
    {
        if (context is null) return null;
        var origin = ResolveContextCity(context.Origin, allowedCities);
        var destination = ResolveContextCity(context.Destination, allowedCities);
        var date = context.Date.HasValue && context.Date.Value >= today && context.Date.Value <= today.AddDays(60)
            ? context.Date
            : null;
        var from = context.DepartureFrom;
        var to = context.DepartureTo;
        if (from.HasValue && to.HasValue && from > to) { from = null; to = null; }
        return new TripQueryIntent(origin, destination, date, from, to, context.MaxPrice is > 0 ? context.MaxPrice : null, null);
    }

    private static string? ResolveContextCity(string? value, IReadOnlyCollection<string> allowedCities)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return TravelAssistantCityMatcher.Resolve(value, allowedCities).City;
    }

    private static TripQueryIntent MergeIntent(TripQueryIntent current, TripQueryIntent? context) => context is null ? current : current with
    {
        Origin = current.Origin ?? context.Origin,
        Destination = current.Destination ?? context.Destination,
        Date = current.Date ?? context.Date,
        DepartureFrom = current.DepartureFrom ?? context.DepartureFrom,
        DepartureTo = current.DepartureTo ?? context.DepartureTo,
        MaxPrice = current.MaxPrice ?? context.MaxPrice,
        ClarificationQuestion = current.ClarificationQuestion
    };

    private static string CityClarification(IReadOnlyList<string> candidates) => candidates.Count switch
    {
        0 => DestinationQuestion,
        1 => $"¿Quisiste decir {candidates[0]}?",
        _ => $"¿Qué ciudad quisiste decir: {string.Join(" o ", candidates)}?"
    };

    private static string BuildReply(TripQueryIntent intent, int count)
    {
        var date = FormatDate(intent.Date!.Value);
        var timePhrase = BuildTimePhrase(intent.DepartureFrom, intent.DepartureTo);
        var pricePhrase = intent.MaxPrice.HasValue
            ? $" con un máximo de S/ {intent.MaxPrice.Value.ToString("0.00", CultureInfo.InvariantCulture)}"
            : string.Empty;
        return count > 0
            ? $"Encontré {count} viajes de {intent.Origin} a {intent.Destination} para el {date}{timePhrase}{pricePhrase}."
            : $"No hay viajes de {intent.Origin} a {intent.Destination} el {date}{timePhrase}. Prueba otra fecha.";
    }

    private static string BuildNextDepartureReply(TripQueryIntent intent, DateOnly nextDate) =>
        $"No hay viajes de {intent.Origin} a {intent.Destination} el {FormatDate(intent.Date!.Value)}. La próxima salida es el {FormatDate(nextDate)}.";

    private static string FormatDate(DateOnly date)
    {
        var culture = CultureInfo.GetCultureInfo("es-PE");
        return date.ToDateTime(new TimeOnly(12, 0)).ToString("ddd d MMM", culture)
            .Replace(".", string.Empty, StringComparison.Ordinal).ToLower(culture);
    }

    private static string BuildTimePhrase(TimeOnly? from, TimeOnly? to)
    {
        if (from == new TimeOnly(5, 0) && to == new TimeOnly(11, 59)) return " por la mañana";
        if (from == new TimeOnly(12, 0) && to == new TimeOnly(17, 59)) return " por la tarde";
        if (from == new TimeOnly(18, 0) && to == new TimeOnly(23, 59)) return " por la noche";
        if (from.HasValue && to.HasValue) return $" entre {from:HH\\:mm} y {to:HH\\:mm}";
        if (from.HasValue) return $" desde las {from:HH\\:mm}";
        if (to.HasValue) return $" hasta las {to:HH\\:mm}";
        return string.Empty;
    }
}
