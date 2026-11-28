# Proposal

## Why

El personal de ventanilla todavía no puede confirmar una venta presencial usando la misma disponibilidad transaccional del canal digital. Este change habilita una venta completa y verificable —asientos, pasajeros, pago presencial y pasajes— sin sobreventa ni registros parciales.

## What Changes

- Agregar el panel de ventanilla con salidas de la agencia activa para una fecha local, disponibilidad, ocupación y resumen de ventas del usuario autenticado.
- Implementar la venta de 1 a 10 asientos disponibles, con datos de pasajero por asiento y cobro por efectivo, Yape/Plin o POS.
- Confirmar directamente desde `Available` —sin `HELD`— la reserva y sus asientos; registrar venta, pago aprobado, pasajes individuales y evento `CounterSaleCompleted` en una transacción PostgreSQL compartida.
- Proteger ventas y operaciones por agencia y agente; soportar reintentos mediante `clientRequestId` sin duplicar ventas.
- Emitir un PDF descargable de un pasaje por página con QR que codifica únicamente el código del pasaje.
- Agregar la pantalla Mis operaciones, el flujo de emisión y la navegación de ventanilla, conforme a Stitch y `design/stitch/DESIGN.md`.
- Crear migraciones de MI04 y MI05 y pruebas unitarias, de integración, API, UI y Postman para transacciones, aislamiento e idempotencia.
- Registrar `CounterSaleCompleted` en Outbox junto con la venta; el publicador y el envío de notificaciones quedan para un change posterior.

## Capabilities

### New Capabilities

- `counter-sales`: venta presencial, cobro, emisión de pasajes, panel de ventanilla y consulta de las propias operaciones del agente.

### Modified Capabilities

Ninguna. El requisito base ya establece que la venta presencial confirma directamente los asientos y registra el medio de pago; este change especifica el flujo y sus contratos completos.

## Trazabilidad

IDs indicados para este change: **HU15, HU17, HU18, HU19, HU21, HU44; RF23–RF26; EQ-02 y EQ-03**. También son pertinentes **RC02, RC03, RC04, RC07, RC08, RC09 y RC13**, y **ADR-01, ADR-02, ADR-03, ADR-05, ADR-06, ADR-07, ADR-08 y ADR-10**.

Nota de trazabilidad: la matriz actual de `docs/01-analisis-de-sistema/03-requisitos-funcionales.md` asigna HU15→RF22, HU16→RF23, HU17→RF24, HU18→RF25, HU19→RF27, HU21→RF26 y HU44→RF12/RF26. El panel de salidas y Mis operaciones corresponden además a RF22 y RF27, aunque no estén en la lista RF indicada para este change; el registro de la reserva confirmada implementa el comportamiento de RF23. Se conserva la matriz existente sin modificar `docs/`.

## Impact

- **Módulos:** MI04 Reservas y Pasajes y MI05 Ventas y Pagos. Se justifica afectar ambos porque RF24/RF25 requieren confirmar asientos, registrar el pago y emitir pasajes como una sola transacción; el diseño interno documenta que MI05 solicita la confirmación a MI04.
- **API:** `GET /api/v1/staff/agencies/{agencyId}/departures`, `POST /api/v1/staff/agencies/{agencyId}/counter-sales`, `GET /api/v1/staff/agencies/{agencyId}/counter-sales`, `GET /api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}` y `GET /api/v1/staff/agencies/{agencyId}/counter-sales/{saleId}/tickets.pdf`.
- **Persistencia:** esquemas `reservations` y `sales_payments`, migraciones por módulo, claves de idempotencia/códigos únicos e Outbox transaccional sin datos personales.
- **Frontend y pruebas:** rutas `/agente`, `/agente/venta/:tripId` y `/agente/operaciones`; xUnit, Integration/Testcontainers, Jest frontend, Jest API y Postman.

## Fuera de alcance

Anulación, cancelación o reprogramación de ventas (RF28/HU20); búsqueda/autocompletado de pasajeros por DNI (F4); envío por WhatsApp; pago Culqi; confirmación de holds digitales; comprobante SUNAT; publicador de Outbox; auditoría MI07; reportes de administración; cierre de caja.

La ausencia de auditoría en este change es una brecha conocida respecto de `AGENTS.md` y se resolverá en `add-audit-trail`. El evento Outbox sí se persiste en la transacción, pero su publicación/consumo queda para `add-whatsapp-notifications`.
