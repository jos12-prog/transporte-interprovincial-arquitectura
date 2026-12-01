# Proposal

## Why

Las ventas de ventanilla ya registran el celular obligatorio de cada pasajero, pero no ofrecen el envío asíncrono del pasaje por WhatsApp. Este cambio extiende el consentimiento del canal presencial sin hacer que una compra confirmada dependa de la disponibilidad de Meta.

## What Changes

- MI05 Ventas y Pagos acepta `whatsappConsent`, opcional y falso por defecto para clientes existentes, y crea mensajes Outbox `CounterSaleWhatsappRequested` dentro de la transacción de venta solo si hay consentimiento.
- Se genera un mensaje por celular normalizado distinto, con el mismo contrato de notificación que `OnlineSaleConfirmed` y solo los datos necesarios para la plantilla aprobada `pasaje_confirmado`.
- MI07 enlaza la cola existente a ambos tipos de evento y procesa los dos con el mismo caso de uso, preservando nombres de colas, reintentos, dead-letter e idempotencia.
- La ventanilla muestra el consentimiento marcado por defecto durante el cobro y, al finalizar, informa los celulares notificados con enmascaramiento o que no se envió ningún mensaje.
- Se agregan pruebas unitarias, de integración y Jest para agrupación, privacidad, entrega y experiencia de usuario.
- `CounterSaleCompleted` conserva exactamente su contrato actual. No se agregan migraciones.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `whatsapp-notifications`: amplía la entrega asíncrona existente para admitir ventas presenciales consentidas y mensajes agrupados por celular.
- `counter-sales`: agrega consentimiento para WhatsApp al cobro y evidencia del resultado en la interfaz de ventanilla.

## Impact

- Módulos MI05 Ventas y Pagos y MI07 Auditoría y Notificaciones; coordinación transaccional en Host; frontend React de ventanilla; pruebas Unit, Integration y Jest.
- Referencias: HU17 y HU18; RF24 y RF25; RC11; DA10; ADR-12; EQ-07. La concurrencia de venta existente sigue cubierta por EQ-02 y RF26, sin cambiar sus reglas.
- Fuera de alcance: cambios a `CounterSaleCompleted`, envío síncrono, cambios al proveedor o plantilla de WhatsApp, cambios en las colas/reintentos, envío por pasajero fuera del consentimiento de venta, auditoría nueva y publicación de evidencia en `docs/`.
