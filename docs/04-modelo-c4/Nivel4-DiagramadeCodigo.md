# Modelo C4 — Nivel 4: Diagrama de Código

## 1. Propósito

Este nivel muestra las clases reales de **Reservations (MI04)** y **SalesPayments (MI05)**, los dos módulos donde se juega la regla central del negocio: **cero sobreventa** con pago en línea. Todo lo que aparece aquí existe en `src/backend/Modules`; los fragmentos de código están copiados del repositorio.

---

## 2. Diagrama de clases

![Diagrama de clases de Reservations y SalesPayments (C4, nivel 4)](../../img/c4/clases.png)

*Figura 1. Clases principales (C4, nivel 4). Fuente Mermaid: [`img/c4/clases.mmd`](../../img/c4/clases.mmd).*

## 3. Secuencia de una compra en línea

![Secuencia de compra en línea con Mercado Pago y WhatsApp](../../img/c4/secuencia.png)

*Figura 2. Desde la retención del asiento hasta el WhatsApp de confirmación. Fuente Mermaid: [`img/c4/secuencia.mmd`](../../img/c4/secuencia.mmd).*

1. El pasajero elige asientos y `CreateReservationHoldUseCase` bloquea las filas `trip_seats` (`FOR UPDATE`, en orden de id) y crea la reserva `Held` por 10 minutos.
2. Completa pasajeros y contacto (`UpdateReservationCheckout`) y paga con el Card Payment Brick, que entrega un token.
3. `StartOnlinePaymentUseCase` registra el `Payment` en `Pending` (idempotente por `clientRequestId`) y llama a `IPaymentGateway.CreateChargeAsync` con `X-Idempotency-Key`.
4. Si Mercado Pago aprueba, `OnlinePaymentApprovalCoordinator` confirma reserva y asientos, crea la venta, los pasajes y el `OutboxMessage` en **una sola transacción**.
5. El webhook firmado de Mercado Pago llega después y se reconcilia de forma idempotente (no duplica ventas).
6. `OutboxDispatchWorker` publica `OnlineSaleConfirmed` en RabbitMQ; `RabbitMqNotificationConsumer` envía la plantilla de WhatsApp. La venta de ventanilla sigue el mismo camino con el evento `CounterSaleWhatsappRequested`.

---

## 4. Clases y contratos

### MI04 — Reservations

| Tipo | Capa | Responsabilidad |
|---|---|---|
| `Reservation` | Domain | Agregado raíz. Constantes `MaximumSeatsPerHold = 10` y `HoldDuration = 10 min`. Fábricas `CreateDigitalHold` (canal digital, `Held`) y `CreateCounterConfirmed` (ventanilla, `Confirmed`). Transiciones `Confirm`, `ConfirmAfterLatePayment`, `Cancel`, `Expire(now)`. |
| `ReservationSeat` | Domain | Un asiento dentro de la reserva: `AssignPassenger`, `UpdatePassengerDuringHold`, `IssueTicket(code, issuedAt)`. |
| `TripSeat` | Domain | Asiento físico de un viaje: `Hold`, `ReleaseHold`, `ConfirmHeld`, `Confirm`. |
| `Ticket` | Domain | Pasaje emitido con código único. |
| `IReservationRepository` | Application | `GetTripSeatsAsync`, `CreateHoldAsync`, `GetOwnedReservationForCheckoutAsync`, `SaveCheckoutChangesAsync`, `CancelHoldAsync`, `GetExpiredHoldReservationIdsAsync`, `ExpireHoldsAsync`. |
| `ISeatAvailabilityService` | Application | Disponibilidad expuesta a otros módulos vía `IReservationsApi`. |
| `EfReservationRepository` | Infrastructure | Implementación EF Core con bloqueo de filas. |
| `ReservationHoldExpirationWorker` | Infrastructure | Expira retenciones vencidas con `FOR UPDATE SKIP LOCKED`, seguro con varias réplicas. |

Estados: reserva `Held`, `Confirmed`, `Cancelled`, `Expired`, `Rescheduled`; asiento de viaje `Available`, `Held`, `Confirmed`; pasaje `Issued`.

### MI05 — SalesPayments

| Tipo | Capa | Responsabilidad |
|---|---|---|
| `Payment`, `Sale`, `OutboxMessage` | Domain | Pago (`Pending`, `Approved`, `Rejected`, `Error`, `Refunded`; método `Cash`, `YapePlin`, `Pos`, `Card`), venta emitida y evento pendiente de publicar. |
| `StartOnlinePaymentUseCase` | Application | Inicia el cobro en línea, idempotente. |
| `ReconcileMercadoPagoWebhookUseCase`, `ReconcileOnlinePaymentUseCase` | Application | Reconcilian el estado consultando la orden real. |
| `RefundLateOnlinePaymentUseCase` | Application | Reembolsa si el pago llegó tarde y los asientos ya no están libres. |
| `CreateCounterSaleUseCase` | Application | Venta de ventanilla con pago presencial y emisión inmediata. |
| `IPaymentGateway` | Application | `CreateChargeAsync`, `GetOrderAsync`, `SearchOrderAsync`, `RefundAsync`. |
| `MercadoPagoPaymentAdapter`, `FakePaymentGateway` | Infrastructure | Implementaciones real y de prueba. |
| `MercadoPagoWebhookSignatureValidator` | Infrastructure | Valida la firma HMAC SHA-256 del webhook. |
| `QuestTicketPdfGenerator` | Infrastructure | Genera el PDF de los pasajes (QuestPDF). |
| `OutboxDispatchWorker`, `RabbitMqOutboxEventPublisher` | Infrastructure | Publican el outbox en RabbitMQ con confirmación del publicador. |

---

## 5. Patrones de diseño aplicados

| Código | Patrón | Dónde está en el código | Para qué |
|---|---|---|---|
| PD01 | Repository | `IReservationRepository` / `EfReservationRepository` | Aísla EF Core y el SQL de bloqueo del caso de uso. |
| PD02 | Dependency Injection | `InfrastructureRegistration` de cada módulo y `Program.cs` | Conecta contratos con implementaciones. |
| PD03 | Adapter | `IPaymentGateway` → `MercadoPagoPaymentAdapter`; `INotificationGateway` → `WhatsAppNotificationAdapter`; `ITravelAssistantGateway` → `ClaudeTravelAssistantGateway` | Traduce la API de cada proveedor al contrato del dominio. |
| PD04 | Strategy (por configuración) | Implementación real o `Fake…` elegida al arrancar con `PAYMENTS_PROVIDER`, `WHATSAPP_PROVIDER` y `ASSISTANT_PROVIDER` | Cambiar el comportamiento sin tocar el caso de uso. |
| PD05 | Factory Method | `Reservation.CreateDigitalHold(...)`, `Reservation.CreateCounterConfirmed(...)` | Solo se crean reservas en un estado válido para su canal. |
| PD06 | Transactional Outbox | `OutboxMessage` + `OutboxDispatchWorker` + `RabbitMqOutboxEventPublisher` | Garantiza que la notificación se publique si y solo si la venta se guardó. |

---

## 6. Fragmentos del dominio

Fábrica de la retención digital (`Reservation.cs`):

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

Transición de expiración, que no permite expirar antes de tiempo:

```csharp
public void Expire(DateTimeOffset now)
{
    if (Status != ReservationStatus.Held)
        throw new InvalidOperationException($"Reservation cannot expire from {Status}.");
    if (ExpiresAtUtc is null || now.ToUniversalTime() < ExpiresAtUtc.Value)
        throw new InvalidOperationException("Reservation cannot expire before its hold duration has elapsed.");
    TransitionHeldTo(ReservationStatus.Expired);
}
```

---

## 7. Concurrencia e idempotencia

* **Dos capas contra la sobreventa:** `EfReservationRepository` bloquea los `trip_seats` con `SELECT … FOR UPDATE ORDER BY id`, y `ReservationSeatConfiguration` crea un índice único sobre `trip_seat_id` con filtro `status IN ('Held', 'Confirmed')`. Si dos solicitudes llegan a la vez, una gana y la otra recibe 409. Evidencia: [concurrencia-eq02.md](../evidencias/concurrencia-eq02.md) (50 usuarios sobre el mismo asiento: 1 éxito y 49 respuestas 409).
* **Pago tardío:** si la aprobación llega cuando la retención ya expiró, `ConfirmAfterLatePayment` confirma solo si todos los asientos siguen libres; si no, `RefundLateOnlinePaymentUseCase` reembolsa.
* **Idempotencia:** `clientRequestId` en el inicio del pago, `X-Idempotency-Key` hacia Mercado Pago, identificadores del proveedor en el webhook y `MessageId` en las entregas de WhatsApp.
* **Sin llamadas externas dentro de la transacción:** la notificación se escribe en el outbox y se envía después.
