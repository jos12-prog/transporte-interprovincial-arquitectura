# Diseño Interno de Módulos

## 1. Propósito

Este documento describe cómo está organizado por dentro el backend de RutaAndina: un **monolito modular con Clean Architecture** en ASP.NET Core 8 y C#. Usa el módulo **Reservations (MI04)** como referencia porque concentra la regla más crítica del negocio, la de no vender dos veces el mismo asiento. Todos los nombres y fragmentos corresponden al código en `src/backend`.

## 2. Organización modular del backend

El backend tiene siete módulos funcionales (Encomiendas quedó fuera por la restricción RC14):

| Código | Módulo | Carpeta | Responsabilidad |
|---|---|---|---|
| MI01 | Identidad y Acceso | `IdentityAccess` | Registro e inicio de sesión, cuentas del personal, roles y token JWT con empresa y agencias. |
| MI02 | Empresas y Agencias | `CompaniesAgencies` | Registro, edición y activación de empresas y agencias. |
| MI03 | Transporte y Programación | `TransportScheduling` | Rutas, tarifas, modelos de vehículo con plano de asientos, vehículos, viajes y repreciado. |
| MI04 | Reservas y Pasajes | `Reservations` | Mapa de asientos, retención de 10 minutos, datos de pasajeros, expiración y pasajes. |
| MI05 | Ventas y Pagos | `SalesPayments` | Pago en línea con Mercado Pago, webhook, ventanilla, PDF de pasajes y outbox. |
| MI06 | Consultas y Reportes | `QueriesReports` | Búsqueda pública con caché, asistente de viajes y tablero de agencia. |
| MI07 | Auditoría y Notificaciones | `AuditNotifications` | Consumo de eventos y envío de WhatsApp con registro de entregas. |

Todos se ejecutan en un solo proceso (el contenedor `api`, escalado a 3 réplicas). La separación es lógica: cada módulo son cuatro proyectos .NET y su propio esquema en PostgreSQL.

## 3. Estructura interna de referencia: Reservations

### 3.1. Carpetas y archivos

```text
src/backend/
├── Host/                                   ← composición, autorización, coordinadores
├── Shared/
│   └── TransportPlatform.Shared.Contracts/ ← contratos públicos entre módulos
└── Modules/
    └── Reservations/
        ├── Domain/
        │   ├── Entities/   Reservation, ReservationSeat, TripSeat, Ticket, PassengerDetails
        │   └── Enums/      ReservationStatus, TripSeatStatus, TicketStatus,
        │                   ReservationChannel, PassengerDocumentType
        ├── Application/
        │   ├── Contracts/  IReservationRepository, ISeatAvailabilityService,
        │   │               ReservationUseCaseContracts
        │   ├── Services/   ReservationsApi, PassengerTicketGrouping,
        │   │               OnlineSaleNotificationSnapshotFactory
        │   └── UseCases/   CreateReservationHold, GetTripSeatMap,
        │                   UpdateReservationCheckout, ReleaseReservationHold,
        │                   ExpireReservationHolds
        ├── Infrastructure/
        │   ├── Persistence/ EfReservationRepository, EfSeatAvailabilityService,
        │   │                ReservationsOnlinePaymentsApi, ReservationsCounterSalesApi,
        │   │                Configurations/ (EF Core), Migrations/
        │   ├── ReservationsDbContext.cs
        │   ├── ReservationHoldExpirationWorker.cs
        │   └── InfrastructureRegistration.cs
        └── Presentation/
            └── ReservationsEndpoints.cs    ← minimal API /api/v1
```

| Elemento | Capa | Responsabilidad |
|---|---|---|
| `Reservation`, `ReservationSeat`, `TripSeat`, `Ticket` | Dominio | Estados y transiciones válidas; fábricas `CreateDigitalHold` y `CreateCounterConfirmed`. |
| `CreateReservationHoldUseCase` y demás casos de uso | Aplicación | Validar la solicitud, aplicar reglas y coordinar la persistencia. |
| `IReservationRepository`, `ISeatAvailabilityService` | Aplicación | Contratos que la infraestructura implementa. |
| `EfReservationRepository` | Infraestructura | Persistencia con EF Core y bloqueo de filas. |
| `ReservationsOnlinePaymentsApi`, `ReservationsCounterSalesApi` | Infraestructura | Implementan los contratos públicos que usan Ventas y Pagos. |
| `ReservationHoldExpirationWorker` | Infraestructura | Proceso en segundo plano que expira retenciones vencidas cada 10 s. |
| `ReservationsEndpoints` | Presentación | Endpoints HTTP, autorización por rol y traducción de excepciones a 400, 404 y 409. |

El diagrama de clases y la secuencia completa de compra están en el [Nivel 4 del modelo C4](../../04-modelo-c4/Nivel4-DiagramadeCodigo.md).

## 4. Reglas de dependencia

| Capa | Puede depender de | No debe depender de |
|---|---|---|
| Dominio | Sus propias entidades y enumeraciones. | Aplicación, infraestructura y presentación. |
| Aplicación | Dominio y `Shared.Contracts`. | EF Core, controladores y proveedores externos. |
| Infraestructura | Aplicación y dominio. | Presentación. |
| Presentación | Aplicación. | Repositorios concretos y acceso directo a PostgreSQL. |
| Host | Todos los módulos (es el punto de composición). | No aplica. |

Estas reglas no son solo una convención: las pruebas de arquitectura (`tests/Architecture`, NetArchTest) fallan el CI si una capa referencia a otra indebida.

## 5. Modelo interno de Reservations

### 5.1. Entidades

| Entidad | Información y reglas |
|---|---|
| `Reservation` | Empresa, agencia, viaje, pasajero, canal (`Digital` o `Counter`), estado y vencimiento. Agrupa de 1 a 10 `ReservationSeat`. |
| `ReservationSeat` | Asiento reservado con los datos del pasajero (`PassengerDetails`) y, al confirmarse, su `Ticket`. |
| `TripSeat` | Asiento físico de un viaje (número, fila, columna, piso) con estado `Available`, `Held` o `Confirmed`. |
| `Ticket` | Pasaje con código único y fecha de emisión. |

El módulo recibe los asientos del viaje a partir del plano del modelo de vehículo de Transporte y Programación; no administra rutas ni vehículos.

### 5.2. Casos de uso

| Caso de uso | Endpoint | Función |
|---|---|---|
| `GetTripSeatMapUseCase` | `GET /api/v1/trips/{tripId}/seats` | Mapa de asientos con su estado. |
| `CreateReservationHoldUseCase` | `POST /api/v1/reservations/holds` | Retiene de 1 a 10 asientos por 10 minutos. |
| `UpdateReservationCheckoutUseCase` | `PUT /api/v1/reservations/{id}/passengers` | Registra pasajeros, celular, correo y consentimiento de WhatsApp. |
| `ReleaseReservationHoldUseCase` | `DELETE /api/v1/reservations/holds/{id}` | El pasajero libera su retención (requiere `X-Hold-Token`). |
| `ExpireReservationHoldsUseCase` | (worker) | Expira retenciones vencidas y libera los asientos. |

La confirmación no es un caso de uso propio de este módulo: la hace Ventas y Pagos, a través de `IReservationsOnlinePaymentsApi` o `IReservationsCounterSalesApi`, dentro de la transacción de la venta.

### 5.3. Reglas de negocio

- **RIM01:** solo se reserva en un viaje `Scheduled` con salida futura (`EfTripReservationGuard`).
- **RIM02:** no se retiene un asiento que no esté `Available`.
- **RIM03:** cada `TripSeat` tiene como máximo una reserva activa `Held` o `Confirmed` (índice único parcial).
- **RIM04:** la retención dura 10 minutos y no puede expirar antes de tiempo.
- **RIM05:** una reserva digital solo se confirma con un pago aprobado y verificado.
- **RIM06:** un pago aprobado tarde confirma solo si todos los asientos siguen libres; si no, se reembolsa.
- **RIM07:** toda operación del personal respeta la empresa y agencia autorizadas.

## 6. Flujo interno: creación de una retención

| Paso | Origen → Destino | Operación |
|---|---|---|
| 1 | SPA → `POST /api/v1/reservations/holds` | Envía viaje y asientos con el token JWT del pasajero. |
| 2 | Endpoint → `CreateReservationHoldUseCase` | Exige rol `passenger` y obtiene el id del usuario del token. |
| 3 | Caso de uso | Valida de 1 a 10 asientos distintos y genera el token de retención (se guarda solo su hash SHA-256). |
| 4 | Caso de uso → Dominio | `Reservation.CreateDigitalHold(...)` crea la reserva `Held` con vencimiento a 10 minutos. |
| 5 | Caso de uso → `EfReservationRepository.CreateHoldAsync` | Abre una transacción, bloquea el viaje y los asientos (`FOR UPDATE`, en orden de id). |
| 6 | Repositorio → PostgreSQL | Si todos están `Available`, los pasa a `Held` y guarda la reserva; si otro llegó antes, 409. |
| 7 | Endpoint → SPA | Devuelve id de reserva, token de retención y hora de vencimiento. |

**Condición crítica:** el bloqueo de filas evita la carrera en el caso normal, y el índice único parcial la evita aunque falle todo lo demás. Se probó con 50 usuarios simultáneos sobre el mismo asiento: 1 éxito y 49 respuestas 409 ([concurrencia-eq02.md](../../evidencias/concurrencia-eq02.md)).

## 7. Fragmentos del código

### 7.1. Dominio: fábrica de la retención (`Reservation.cs`)

```csharp
public static Reservation CreateDigitalHold(
    Guid id, Guid companyId, Guid agencyId, Guid tripId,
    Guid passengerUserId, string holdTokenHash,
    IEnumerable<Guid> tripSeatIds, DateTimeOffset createdAt)
{
    if (passengerUserId == Guid.Empty)
        throw new ArgumentException("A passenger user identifier is required.", nameof(passengerUserId));
    if (string.IsNullOrWhiteSpace(holdTokenHash))
        throw new ArgumentException("A hold token hash is required.", nameof(holdTokenHash));

    var createdAtUtc = createdAt.ToUniversalTime();
    return new Reservation(id, companyId, agencyId, tripId, passengerUserId, ReservationChannel.Digital,
        ReservationStatus.Held, holdTokenHash, createdAtUtc.Add(HoldDuration), tripSeatIds, createdAtUtc);
}
```

### 7.2. Aplicación: caso de uso (`CreateReservationHoldUseCase.cs`, resumido)

```csharp
public sealed class CreateReservationHoldUseCase(IReservationRepository repository, TimeProvider timeProvider)
{
    public async Task<ReservationHoldResult> ExecuteAsync(
        CreateReservationHoldRequest request, Guid passengerUserId, CancellationToken cancellationToken = default)
    {
        if (request.TripSeatIds is null || request.TripSeatIds.Count is < 1 or > Reservation.MaximumSeatsPerHold)
            throw new ReservationValidationException($"Selecciona entre 1 y {Reservation.MaximumSeatsPerHold} asientos.");

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var tripSeats = await repository.GetTripSeatsAsync(request.TripId, cancellationToken)
            ?? throw new ReservationNotFoundException("El viaje ya no está disponible para la venta.");
        // ... valida que los asientos existan y sean de la misma agencia ...
        var reservation = Reservation.CreateDigitalHold(Guid.NewGuid(), companyId, agencyId,
            request.TripId, passengerUserId, tokenHash, request.TripSeatIds, timeProvider.GetUtcNow());

        await repository.CreateHoldAsync(reservation, cancellationToken);
        return new ReservationHoldResult(reservation.Id, token, reservation.ExpiresAtUtc!.Value);
    }
}
```

### 7.3. Infraestructura: bloqueo en el repositorio (`EfReservationRepository.cs`, resumido)

```csharp
await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
if (tripGuard is not null && !await tripGuard.LockActiveTripAsync(reservation.TripId, transaction.GetDbTransaction(), cancellationToken))
    throw new ReservationConflictException("El viaje ya partió o no está disponible.");

var ids = reservation.Seats.Select(seat => seat.TripSeatId).Order().ToArray();
var lockedSeats = await dbContext.TripSeats
    .FromSqlInterpolated($"SELECT * FROM reservations.trip_seats WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE")
    .ToListAsync(cancellationToken);

if (lockedSeats.Any(seat => seat.Status != TripSeatStatus.Available))
    throw new ReservationConflictException("El asiento ya no está disponible. Elige otro.");

foreach (var seat in lockedSeats) seat.Hold();
await dbContext.Reservations.AddAsync(reservation, cancellationToken);
await dbContext.SaveChangesAsync(cancellationToken);
await transaction.CommitAsync(cancellationToken);
// DbUpdateException por violación del índice único → ReservationConflictException (409)
```

### 7.4. Presentación: endpoint (`ReservationsEndpoints.cs`, resumido)

```csharp
group.MapPost("/reservations/holds", async (CreateReservationHoldRequest request,
        CreateReservationHoldUseCase useCase, HttpContext httpContext, CancellationToken cancellationToken) =>
    {
        try
        {
            var userId = GetUserId(httpContext.User);
            return (IResult)Results.Ok(await useCase.ExecuteAsync(request, userId, cancellationToken));
        }
        catch (ReservationValidationException e) { return Problem(400, "Solicitud inválida", e.Message); }
        catch (ReservationNotFoundException e)   { return Problem(404, "Asientos no encontrados", e.Message); }
        catch (ReservationConflictException e)   { return Problem(409, "Asiento no disponible", e.Message); }
    })
    .RequireAuthorization(policy => policy.RequireRole("passenger"));
```

## 8. Comunicación entre módulos

Los módulos se comunican en memoria mediante contratos de `Shared.Contracts`, sin llamadas HTTP entre ellos, y de forma asíncrona mediante el outbox y RabbitMQ.

| Módulo origen | Módulo destino | Contrato u operación |
|---|---|---|
| Identidad y Acceso | Empresas y Agencias | `ICompaniesAgenciesApi`: agencia existente, activa y de la empresa del usuario. |
| Reservas y Pasajes | Transporte y Programación | `ITransportSchedulingApi` y `EfTripReservationGuard`: viaje vigente y su plano. |
| Ventas y Pagos | Reservas y Pasajes | `IReservationsOnlinePaymentsApi`, `IReservationsCounterSalesApi`: confirmar reservas y asientos dentro de la transacción de la venta. |
| Ventas y Pagos | Auditoría y Notificaciones | Eventos `OnlineSaleConfirmed` y `CounterSaleWhatsappRequested` (outbox → RabbitMQ). |
| Consultas y Reportes | Transporte y Programación, Reservas y Pasajes | Viajes y disponibilidad para la búsqueda y el tablero. |

## 9. Criterios de validación del diseño

| Criterio | Cómo se verifica |
|---|---|
| El dominio no importa infraestructura. | Pruebas de arquitectura (NetArchTest), 2/2 en verde. |
| Los endpoints no contienen reglas de negocio. | Revisión de código; solo traducen excepciones a códigos HTTP. |
| Los casos de uso dependen de interfaces. | 343 pruebas unitarias con dobles de prueba. |
| Las reservas no se sobrevenden bajo concurrencia. | k6 con 50 usuarios simultáneos (EQ-02) y pruebas de integración con Testcontainers. |
| Los pagos duplicados no duplican confirmaciones. | Pruebas de webhook repetido e idempotencia (EQ-06). |
| El acceso respeta empresa y agencia. | Pruebas de autorización 401/403/404 (EQ-03). |

## 10. Relación con los drivers arquitectónicos

| Driver | Aplicación en el diseño |
|---|---|
| DA01 — Concurrencia de usuarios | Réplicas sin estado; workers con `FOR UPDATE SKIP LOCKED`. |
| DA02 — Prevención de sobreventa | Bloqueo de `TripSeat` e índice único parcial. |
| DA03 — Consistencia de reservas, pagos y pasajes | Coordinadores del Host con una sola transacción; outbox. |
| DA04 — Aislamiento multiempresa/agencia | `company_id` y `agency_id` en las entidades; política por agencia. |
| DA05 — Escalabilidad | 3 réplicas detrás de nginx `least_conn` (EQ-09). |
| DA06 — Rendimiento bajo demanda | Índices compuestos y caché de búsqueda en Redis. |

## 11. Conclusión

El backend sigue la misma estructura en los siete módulos, y Reservations muestra cómo se protege la regla crítica del negocio en cada capa: el dominio valida estados, el caso de uso valida la solicitud, el repositorio bloquea filas y la base de datos garantiza la unicidad. La separación por capas permitió cambiar de pasarela (Culqi a Mercado Pago), agregar WhatsApp y escalar a tres réplicas sin tocar las reglas de reserva.
