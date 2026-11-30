# Proposal

## Why

La compra online ya confirma la venta y persiste `OnlineSaleConfirmed` en el Outbox de MI05, y el registro conserva el consentimiento opcional de WhatsApp. Falta completar la entrega asíncrona del pasaje confirmado; implementarla ahora permite demostrar el flujo de notificaciones del Sprint 3 sin acoplar WhatsApp a la transacción de compra.

## What Changes

- Añade un despachador del Outbox de MI05 a RabbitMQ con bloqueo por lotes, confirmación del publicador, reintentos con backoff y límite de intentos.
- Añade en MI07 el consumidor idempotente de `OnlineSaleConfirmed`, el registro de entregas y los estados `Sent`, `Failed` y `Skipped`.
- Añade `INotificationGateway`, `WhatsAppNotificationAdapter` y `FakeNotificationGateway`, con configuración segura, timeout, reintentos y registro sin tokens ni teléfonos completos.
- Amplía de forma compatible el payload de `OnlineSaleConfirmed` con los datos mínimos necesarios para la plantilla `pasaje_confirmado`, respetando el consentimiento registrado.
- Integra el consumidor con RabbitMQ, dead-letter queue, health check y pruebas automatizadas; documenta la prueba manual para el número de prueba de Meta.

## Capabilities

### New Capabilities

- `whatsapp-notifications`: publicación y entrega asíncrona, consentida e idempotente de notificaciones de pasaje mediante WhatsApp Cloud API.

### Modified Capabilities

- `online-payment`: amplía el evento `OnlineSaleConfirmed` de forma aditiva para transportar la información mínima de la notificación consentida, sin alterar la confirmación de compra ni exponer documentos, datos de tarjeta o información en logs.

## Impact

- Módulos MI05 Ventas y Pagos (Outbox y publicación) y MI07 Auditoría y Notificaciones (contrato, consumidor, persistencia y proveedores); Host (coordinación, workers y health); Shared.Contracts (contrato de evento entre módulos); Docker Compose y CI.
- Tablas nuevas/cambios aditivos en los esquemas `sales_payments` y `audit_notifications`; exchange y colas RabbitMQ; configuración de WhatsApp Cloud API.
- Pruebas Unit, Architecture e Integration, y `tests/README.md` para la ejecución manual con credenciales de entorno y destinatario verificado.
- Fuera de alcance: envío para ventas de ventanilla, recordatorios preventivos, plantillas distintas de `pasaje_confirmado`, administración de consentimientos, envío de mensajes de marketing, cambios en `docs/` o `AGENTS.md`, y publicación de credenciales reales.

La propuesta cubre HU15, HU17, HU18, HU19, HU21 y HU44; RF19, RF47 y RF48; RC11 y RC13; EQ-07; DA10 y DA13; ADR-10 y ADR-12.
