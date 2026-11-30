# Spec Delta

## MODIFIED Requirements

### Requirement: Confirmación atómica e idempotente de compra
Un pago aprobado SHALL confirmar la reserva y sus asientos, crear la venta digital, emitir un pasaje por asiento y persistir `OnlineSaleConfirmed` en Outbox dentro de la transacción PostgreSQL coordinada. El evento no SHALL contener documentos, correo ni datos de tarjeta; solo incluirá los datos mínimos de contacto para WhatsApp cuando el pasajero haya consentido.

#### Scenario: Pago aprobado
- **WHEN** la order está `processed` con `status_detail=accredited` para un hold válido
- **THEN** MI04 cambia reserva y asientos a `CONFIRMED`, MI05 registra venta digital, pago `APPROVED` y `OnlineSaleConfirmed`, y emite un pasaje `ISSUED` por asiento en una transacción PostgreSQL coordinada.

#### Scenario: Datos mínimos de WhatsApp con consentimiento
- **WHEN** el pago aprobado corresponde a una reserva cuyo titular aceptó el consentimiento WhatsApp y tiene celular
- **THEN** `OnlineSaleConfirmed` incluye de forma aditiva el primer nombre, celular, consentimiento y fecha UTC, origen, destino, salida, asientos y código de venta o reserva requeridos por la plantilla; no incluye DNI, correo ni datos de tarjeta.

#### Scenario: Pago aprobado sin consentimiento o sin celular
- **WHEN** el pago aprobado corresponde a una reserva sin consentimiento WhatsApp o sin celular
- **THEN** `OnlineSaleConfirmed` conserva los campos existentes y datos de viaje necesarios para el evento, omite nombre y celular para WhatsApp, y MI04/MI05 confirman la compra normalmente.

#### Scenario: Respuesta aprobada después de vencer el hold
- **WHEN** la order se aprueba después del vencimiento de la reserva
- **THEN** el sistema confirma solo si todos los asientos siguen libres; si alguno no está disponible, reembolsa la order, registra el resultado y responde HTTP 409 con mensaje comprensible.

#### Scenario: Dos intentos simultáneos para la misma reserva
- **WHEN** llegan solicitudes simultáneas de pago para el mismo hold
- **THEN** se procesa como máximo una order y no se crean pagos, ventas, confirmaciones, pasajes ni eventos Outbox duplicados.

#### Scenario: Reintento idempotente
- **WHEN** se repite el mismo `clientRequestId` para la misma reserva y pasajero
- **THEN** se devuelve el resultado ya registrado sin crear otra order ni efectos asociados.
