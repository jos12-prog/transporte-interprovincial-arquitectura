# Patrones de Diseño

## 1. Propósito

Este documento identifica los patrones de diseño aplicados en RutaAndina y dónde están en el código (`src/backend`). Su objetivo es mantener el código organizado, reducir el acoplamiento y facilitar las pruebas, respetando el monolito modular y Clean Architecture.

Solo se aplicó un patrón donde resolvía una necesidad concreta.

## 2. Patrones aplicados

| Código | Patrón | Dónde está en el código |
|---|---|---|
| PD01 | Repository | `IReservationRepository` (Application) / `EfReservationRepository` (Infrastructure); `EfAgencyCatalogRepository` en TransportScheduling. |
| PD02 | Dependency Injection | `InfrastructureRegistration` de cada módulo y `Host/Program.cs`. |
| PD03 | Strategy (selección por configuración) | `IPaymentGateway`, `INotificationGateway` e `ITravelAssistantGateway` con implementación real o `Fake…`, elegida al arrancar con `PAYMENTS_PROVIDER`, `WHATSAPP_PROVIDER` y `ASSISTANT_PROVIDER`. |
| PD04 | Adapter | `MercadoPagoPaymentAdapter`, `WhatsAppNotificationAdapter`, `ClaudeTravelAssistantGateway`. |
| PD05 | Factory Method | `Reservation.CreateDigitalHold(...)` y `Reservation.CreateCounterConfirmed(...)`. |
| PD06 | Transactional Outbox | `OutboxMessage`, `OutboxDispatchWorker`, `RabbitMqOutboxEventPublisher`. |

## 3. Aplicación de los patrones

### 3.1. PD01 — Repository

**Objetivo:** separar la lógica del negocio del acceso a datos.

`CreateReservationHoldUseCase` usa `IReservationRepository` para leer los asientos del viaje y guardar la retención. `EfReservationRepository` implementa el contrato con EF Core y concentra el SQL de bloqueo (`SELECT … FOR UPDATE ORDER BY id`, `FOR UPDATE SKIP LOCKED` en la expiración).

**Beneficio:** los casos de uso se prueban con dobles en memoria y el detalle de PostgreSQL queda en Infrastructure.

### 3.2. PD02 — Dependency Injection

**Objetivo:** entregar las dependencias mediante contratos.

Cada módulo registra sus implementaciones en su `InfrastructureRegistration`; `Program.cs` los compone. Controladores y endpoints reciben casos de uso, y estos reciben interfaces.

**Beneficio:** bajo acoplamiento y pruebas unitarias sin infraestructura (343 pruebas unitarias en verde).

### 3.3. PD03 — Strategy (selección por configuración)

**Objetivo:** cambiar el comportamiento de un proveedor externo sin tocar el caso de uso.

Cada contrato externo tiene una implementación real y una falsa (`FakePaymentGateway`, `FakeNotificationGateway`, `FakeTravelAssistantGateway`). La variable de entorno decide cuál se registra; en producción la API se niega a arrancar con los proveedores falsos de pago y WhatsApp.

```csharp
// PaymentGatewayRegistration.cs (SalesPayments.Infrastructure), resumido
if (string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase))
{
    if (string.Equals(environment, "Production", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Payments:Provider=Fake is not allowed in Production.");
    services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<FakePaymentGateway>());
    return services;
}
services.AddHttpClient<IPaymentGateway, MercadoPagoPaymentAdapter>(/* ... */);
```

**Beneficio:** CI, pruebas E2E y desarrollo corren sin credenciales reales; producción usa Mercado Pago, WhatsApp y Claude.

### 3.4. PD04 — Adapter

**Objetivo:** aislar las diferencias técnicas de cada servicio externo.

`MercadoPagoPaymentAdapter` traduce `CreateChargeAsync`, `GetOrderAsync`, `SearchOrderAsync` y `RefundAsync` a la API de órdenes de Mercado Pago; `WhatsAppNotificationAdapter` arma la plantilla `pasaje_confirmado` de la Graph API; `ClaudeTravelAssistantGateway` convierte la frase del pasajero en una intención (`TripQueryIntent`).

**Beneficio:** cambiar de proveedor solo exige un adaptador nuevo. Se comprobó en el proyecto: la pasarela pasó de Culqi a Mercado Pago sin tocar los casos de uso de reservas.

### 3.5. PD05 — Factory Method

**Objetivo:** crear entidades siempre en un estado inicial válido.

`Reservation.CreateDigitalHold` exige pasajero y token de retención y fija `Held` con vencimiento a 10 minutos; `Reservation.CreateCounterConfirmed` crea la reserva de ventanilla ya `Confirmed`. El constructor es privado.

**Beneficio:** no se puede crear una reserva digital sin vencimiento ni una de ventanilla retenida.

### 3.6. PD06 — Transactional Outbox

**Objetivo:** publicar eventos solo si la transacción de negocio se guardó.

La venta escribe un `OutboxMessage` en la misma transacción. `OutboxDispatchWorker` lo publica en RabbitMQ con confirmación del publicador y lo marca como procesado; si RabbitMQ no está disponible, reintenta.

**Beneficio:** no hay WhatsApp de una venta que no existe, ni venta sin aviso por caída del broker.

## 4. Reglas de aplicación

- **RP01:** usar un patrón solo cuando resuelva una necesidad identificada.
- **RP02:** mantener las interfaces de persistencia y servicios externos en Application, sin depender de implementaciones concretas.
- **RP03:** no poner reglas de negocio en controladores ni adaptadores.
- **RP04:** conectar implementaciones con inyección de dependencias.
- **RP05:** la asignación de asientos se protege con bloqueo de filas e índice único parcial; ningún patrón sustituye esos controles.
- **RP06:** evitar abstracciones sin uso.

Las políticas de cancelación y reprogramación con penalidades quedaron fuera del alcance entregado; por eso no existe una interfaz de política de cancelación.

## 5. Relación con los drivers arquitectónicos

| Driver | Contribución |
|---|---|
| DA02 / DA03 — Concurrencia y consistencia | Factory Method y Repository con bloqueo concentran las reglas de reserva por `TripSeat`. |
| DA04 — Seguridad multiempresa | Los contratos reciben el contexto de usuario y agencia ya autorizado. |
| DA06 / DA11 — Rendimiento y caché | `ITripSearchCache` permite cambiar la caché sin tocar `SearchTripsUseCase`. |
| DA05 — Escalabilidad | Outbox y workers con `SKIP LOCKED` funcionan igual con 1 o 3 réplicas. |
| DA09 — Pagos con Adapter | `IPaymentGateway` desacopla ventas y pagos de Mercado Pago. |
| DA10 — Notificaciones asíncronas | Outbox + `INotificationGateway` desacoplan el envío de WhatsApp. |
| DA14 — Mantenibilidad | Interfaces, implementaciones falsas y pruebas de arquitectura (NetArchTest). |

## 6. Conclusión

Repository, Dependency Injection, Strategy por configuración, Adapter, Factory Method y Transactional Outbox están implementados y cubiertos por pruebas. Se concentran donde aportan más: reservas, pagos, notificaciones y el asistente de viajes. El diagrama de clases está en el [Nivel 4 del modelo C4](../../04-modelo-c4/Nivel4-DiagramadeCodigo.md).
