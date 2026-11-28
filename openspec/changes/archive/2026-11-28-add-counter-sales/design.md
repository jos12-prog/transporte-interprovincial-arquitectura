# Design

## Context

Véase [proposal.md](proposal.md) para la motivación y [spec.md](specs/counter-sales/spec.md) para el contrato observable.

- MI04 ya posee `Reservation`, `ReservationSeat`, `TripSeat`, el índice parcial `UX_reservation_seats_active_trip_seat`, el mapa compartido y el bloqueo del viaje mediante `ITripReservationGuard`. Actualmente una reserva requiere token de hold y su asiento solo transiciona `Available → Held → Available`.
- MI05 tiene `SalesPaymentsDbContext` y registro de infraestructura, pero no tiene entidades, repositorios, migraciones ni casos de uso.
- Los contextos usan PostgreSQL en una base compartida y esquemas por módulo. El Host ya coordina escrituras MI03/MI04 en una transacción común con `EfTripSchedulingCoordinator` y cada módulo ofrece contratos en `Shared.Contracts`.
- `SeatLayoutView` ya implementa `mode="select"` y es usado por la selección de pasajeros.

## Goals / Non-Goals

**Goals:** Venta presencial transaccional en MI04/MI05, aislada por empresa/agencia/agente; conservar una sola fuente de disponibilidad; producir PDF imprimible en Linux; mantener PII fuera de logs, respuestas públicas y eventos de Outbox.

**Non-Goals:** Proveedor de pago externo, mensajería, cambios/cancelaciones de ventas, F4 de pasajero, cierre de caja o auditoría MI07. La falta de auditoría es una brecha conocida de `AGENTS.md` que se resolverá en `add-audit-trail`. El publicador de Outbox queda para `add-whatsapp-notifications`.

## Decisions

### 1. MI04 conserva la propiedad de reservas, asiento y pasaje

MI04 agrega `Reservation.Channel` (`Digital`/`Counter`), una fábrica para crear directamente una reserva presencial `Confirmed`, token/expiración opcionales solo para canal digital, datos de pasajero en `ReservationSeat` y `Ticket` asociado a cada `ReservationSeat`. La reserva digital conserva sus invariantes actuales. Las transiciones válidas son: digital `Held → Confirmed/Cancelled/Expired`; presencial se crea `Confirmed`; `TripSeat` presencial pasa directamente `Available → Confirmed`. No se crea ni simula un hold temporal.

Alternativa descartada: que MI05 posea datos de pasajero, inventario o tickets. Duplicaría el estado que ya gobierna MI04 y quebraría la disponibilidad común (RC07/DA07).

### 2. Coordinación de la transacción en el Host

Un `CounterSaleTransactionCoordinator` del Host seguirá el patrón de `EfTripSchedulingCoordinator`: en un mismo scope abre una transacción PostgreSQL y enrola `SalesPaymentsDbContext` y `ReservationsDbContext` en la misma conexión y `DbTransaction`. MI05 Application llama una interfaz de coordinación de su capa Application; el Host implementa esa interfaz de composición y solicita a MI04 la operación mediante su `IReservationsApi` público. Ningún módulo importa entidades, repositorios o `DbContext` del otro. Los contratos compartidos contienen solo requests/results y no referencias a EF.

Dentro de la transacción, el coordinador:

1. Resuelve idempotencia por `clientRequestId` y agencia antes de procesar asientos.
2. Bloquea/valida el viaje en MI03 con `ITripReservationGuard` y el contrato de MI03; comprueba estado `Scheduled`, agencia y `DepartureAtUtc > nowUtc`.
3. Bloquea las filas `TripSeat` solicitadas con `SELECT ... FOR UPDATE`, ordenadas por ID, y valida que pertenecen al viaje/tenant y siguen `Available`.
4. MI04 crea la reserva confirmada y `ReservationSeat` por pasajero, transiciona directamente los asientos a `Confirmed` y crea `Ticket` por asiento.
5. MI05 persiste `Sale`, `Payment` `Approved` y `CounterSaleCompleted` en Outbox; ambos contextos guardan y el Host confirma una sola vez.

Si una fila ya está `Held`/`Confirmed`, o el índice parcial `UX_reservation_seats_active_trip_seat` detecta una carrera, se revierte todo y se devuelve 409. El lock del viaje se toma antes que los asientos, igual que en los flujos existentes, para coordinar con la cancelación de MI03. Las consultas y el PDF nunca usan Redis.

Alternativas descartadas: dos transacciones locales con compensaciones (permiten estados parciales) y llamadas HTTP internas (innecesarias en el monolito y complican atomicidad). El Host es la raíz de composición existente para transacciones inter-módulo.

### 3. Esquemas y entidades

**MI04, esquema `reservations`:**

- `reservations`: `channel`; `hold_token_hash` y `expires_at_utc` opcionales para el canal Counter; estado `Confirmed` permitido desde creación.
- `reservation_seats`: estado inicial `Confirmed` para canal Counter y campos personales `dni`, `first_name`, `last_name`, `phone` (nullable); mantiene el índice parcial activo.
- `trip_seats`: mantiene estados compartidos; dominio agrega confirmación directa desde `Available`.
- `tickets`: `id`, `reservation_seat_id`, `ticket_code` único, `status` (`Issued` inicialmente), `issued_at_utc`; sin FK entre esquemas.

**MI05, esquema `sales_payments`:**

- `sales`: `id`, `sale_code` único `RA-V` + correlativo de secuencia PostgreSQL, `company_id`, `agency_id`, `trip_id`, `agent_user_id`, `reservation_id`, `client_request_id`, total `numeric` en `PEN`, estado `Issued` y fecha UTC. Restricción única `(agency_id, client_request_id)`. Sin FK cruzada hacia MI04.
- `payments`: `sale_id`, método `Cash`/`YapePlin`/`Pos`, estado `Approved`, total, importe recibido y vuelto (efectivo), código de operación (Yape/Plin o POS), fecha UTC. El código es obligatorio de 4–30 caracteres para esos dos métodos.
- `outbox_messages`: `id`, `event_type`, `payload jsonb`, `occurred_at_utc`, `processed_at_utc` nullable. El payload no lleva DNI, nombres, apellidos ni celular; contiene identificadores de venta/viaje/tenant, código de venta, método, total y códigos de pasajes solo si son necesarios al consumidor.

**Precios y validación:** `Trip.Price` es el snapshot en PEN y se multiplica por asientos; el navegador nunca determina el importe. Nombres y apellidos son obligatorios. El celular es obligatorio y debe tener nueve dígitos empezando por 9; el DNI es opcional y, si se informa, debe tener ocho dígitos. La obligatoriedad del celular vive en el dominio, no en la columna PostgreSQL, que permanece nullable para permitir filas existentes de Development sin celular. Se valida en Application y se revalida dentro de la confirmación transaccional lo que pueda cambiar concurrentemente.

### 4. Idempotencia y códigos

El frontend genera un GUID `clientRequestId` una vez por intento lógico y lo conserva durante los reintentos. El índice único por agencia protege carreras entre reintentos; un conflicto de clave recarga y devuelve la misma venta. No se avanza a reservar asientos hasta consultar la clave. Secuencias de PostgreSQL generan `RA-V000001` y códigos individuales `RA-T000001` legibles y únicos; se aceptan huecos en correlativos por rollback. Alternativa descartada: generar códigos por conteo de ventas, vulnerable a concurrencia.

### 5. API y autorización

Los endpoints del módulo MI05 Presentation son:

| Método y ruta | Propósito |
|---|---|
| `GET /api/v1/staff/agencies/{agencyId}/departures?date=` | Salidas del día/fecha, filtro por destino en cliente y resumen del usuario actual. Fecha omitida: hoy en Lima. |
| `POST /api/v1/staff/agencies/{agencyId}/counter-sales` | Crear venta; empresa y agencia se derivan del token/ruta, no del body. |
| `GET /api/v1/staff/agencies/{agencyId}/counter-sales?date=&status=&method=` | Solo ventas del `sub` actual en esa agencia, con agregados. |
| `GET /api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}` | Detalle de una venta propia. |
| `GET /api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}/tickets.pdf` | PDF de la venta propia con `Content-Type: application/pdf`. |

Se aplican `[Authorize(Policy = "AgencyScope", Roles = "agent,agency_admin")]` (o la forma equivalente ya usada), validación del ámbito en Application y `ProblemDetails` para 400/403/404/409. Swagger documenta las respuestas y en español. Los datos de pasajeros solo se leen en endpoints staff autorizados; cuerpos y campos PII se excluyen del logging.

`GET departures` ensambla datos de viaje, destino, vehículo, nombre registrado/modelo, estado y horario desde el contrato público de MI03; obtiene disponibilidad desde `IReservationsApi`. Devuelve por salida asientos libres y ocupación `100 × ocupados/capacidad`, y un resumen del agente autenticado: total de ventas de la fecha, tickets emitidos por método y próxima salida. Si una salida ya partió aparece, pero no se habilita venta.

### 6. Generación del PDF

MI05 Infraestructura crea un servicio `ITicketPdfGenerator` que arma una página por `Ticket` con QuestPDF y un QR generado por QRCoder. El QR codifica únicamente `ticket_code`; nunca DNI o nombre. PDF: empresa, ruta y fecha/hora de Lima, número/piso, pasajero, DNI solo si fue registrado, monto/método en español, agente y agencia. QuestPDF queda con licencia Community configurada al arrancar. Las versiones van en `src/backend/Directory.Packages.props`.

QuestPDF 2026.9.x no usa fuentes del sistema; el PDF usa Lato, incluida en el paquete QuestPDF (licencia SIL OFL, soporta tildes y ñ), por lo que funciona igual en Windows, CI y la imagen aspnet:8.0 sin instalar fuentes.

### 7. UI y referencias visuales

Implementar con `StaffShell`, `SeatLayoutView`, `src/frontend/src/lib/format.ts`, `es-PE` y `America/Lima`; referencias obligatorias: [01-panel-ventanilla](../../../design/stitch/agente/01-panel-ventanilla/), [02-venta-asientos](../../../design/stitch/agente/02-venta-asientos/), [03-cobro-emision](../../../design/stitch/agente/03-cobro-emision/), [04-operaciones-del-dia](../../../design/stitch/agente/04-operaciones-del-dia/) y [DESIGN.md](../../../design/stitch/DESIGN.md).

- Extender el menú de `agent` a Ventanilla, Nueva venta y Mis operaciones; el selector superior permite usar únicamente agencias asignadas.
- Panel: salidas por destino/fecha, tabla con salida, vehículo, ocupación y libres; `Partió` sin acción; KPIs y atajos F2/F9/Esc.
- Venta: selección del mismo plano del pasajero con refresco cada diez segundos; formularios por asiento, pasos de cobro y pantalla emitida; 409 refresca mapa y toast identifica asiento.
- Emitido: abrir/imprimir PDF, Nueva venta con F2; WhatsApp deshabilitado “Disponible próximamente”. No implementar F4/autocompletado aunque aparezca en la referencia Stitch.
- Mis operaciones: fecha, filtros de estado/método, tabla de ventas propias y totales por forma de pago.
- Se conserva la filosofía de movimiento de `DESIGN.md`; la emisión puede usar su transición breve con alternativa de movimiento reducido.

**Decisión del usuario (2026-11-28):** la pantalla de venta reúne mapa de asientos y datos de cada pasajero en una sola vista. Para cada asiento seleccionado, el formulario sigue el orden Nombres, Apellidos, Celular obligatorio y DNI opcional. El cobro pasa a botones de método con iconos; la confirmación enumera pasajes y usa etiquetas en español. La interfaz muestra el teléfono con prefijo visual `+51`, sin incorporarlo al valor almacenado.

**Decisión del usuario (2026-11-28):** al vender dos o más asientos, el agente puede registrar los datos asiento por asiento o elegir `Un solo nombre para todos`. El modo titular replica los mismos datos de pasajero en la solicitud de cada asiento y mantiene el mismo contrato de API; al volver al modo individual, esos datos completan solo los campos vacíos. `GET Mis operaciones` incluye `DepartureAtUtc` para identificar el horario del viaje, separado de la hora en que se registró la venta.

El panel y Mis operaciones deben presentar importes desglosados por método, estado “Emitido”, viaje con hora y destino, acceso visible a reimpresión PDF y detalle con el método localizado. El nombre del vehículo se muestra separado del modelo solo cuando son distintos.

### 8. Tests y migración

Unit cubre invariantes de estados, validación y cálculo; Integration con Testcontainers verifica transacción real sobre las dos tablas de contexto, bloqueo, autorización, idempotencia, PDF, Outbox y cancelación del viaje. El coordinador de integración usa los contexts reales de la fábrica existente. Se agregan `SalesPaymentsDesignTimeFactory`, migraciones y registro de ambos esquemas en `DevelopmentDatabaseMigrator`; no se migran ni reasignan datos históricos.

La colección Postman reutiliza `baseUrl`, login/agency variables y añade venta, validación, 409, 403, operaciones, detalle y PDF. Jest API prueba el contrato contra HTTP real y Jest/RTL cubre panel, mapa/cobro/emitido y operaciones.

## Risks / Trade-offs

- **Una transacción comparte conexión entre dos `DbContext` →** mantener un único orden de locks, una única confirmación/rollback y probar caídas entre cada `SaveChanges`.
- **Datos personales aparecen en PDF y detalle →** restringir ambos al agente propietario y `AgencyScope`; no serializar payloads sensibles en logs/Outbox.
- **Cambios en constructores/modelos de MI04 →** fábrica separada `CreateDigitalHold`/`CreateCounterConfirmed`; pruebas garantizan que holds web mantienen su TTL y token.
- **Render PDF puede fallar en contenedor Linux por fuentes/licencia →** fijar QuestPDF/QRCoder con CPM, declarar licencia y verificar PDF en imagen base y CI.
- **La venta genera varios registros sensibles y correlativos →** restricciones únicas y transacción atómica; los huecos de secuencia tras rollback son aceptables.
- **Auditoría de operación crítica no se implementa aquí →** brecha explícita conocida para `add-audit-trail`; Outbox queda persistido aunque no haya publicador.

## Migration Plan

1. Crear migración MI04 con datos adicionales de canal, pasajero, Ticket y restricciones; preservar el comportamiento y valores digitales existentes.
2. Crear migración MI05 con ventas, pagos, secuencias, Outbox e índices/unique constraints.
3. Registrar migraciones en migrador de Development y crear los design-time factories requeridos; no se requiere backfill de ventas históricas.
4. Desplegar con migraciones aplicadas antes de activar las rutas; rollback requiere retirar la versión de API antes de revertir las migraciones. No borrar datos de ventas una vez emitidos.

## Open Questions

Sin preguntas pendientes; solo fijar versiones compatibles de QuestPDF/QRCoder en Directory.Packages.props.
