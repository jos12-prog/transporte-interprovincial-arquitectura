# whatsapp-notifications Specification

## Purpose

Entrega de forma asíncrona una plantilla de WhatsApp con el pasaje confirmado, respetando el consentimiento del pasajero, la privacidad de sus datos y la disponibilidad independiente de la compra.

## Requirements

### Requirement: Entrega asíncrona de pasajes confirmados
El sistema SHALL publicar en RabbitMQ los eventos `OnlineSaleConfirmed` y `CounterSaleWhatsappRequested` persistidos en Outbox y SHALL procesar las notificaciones fuera de la transacción de compra.

#### Scenario: Compra online aprobada con consentimiento y celular
- **WHEN** se confirma una compra online cuyo pasajero autorizó WhatsApp y tiene celular válido
- **THEN** el evento llega a MI07 y se envía la plantilla de utilidad `pasaje_confirmado` con nombre, origen, destino, salida en hora de Lima, asientos y código de venta o reserva; la compra confirmada no espera la respuesta de WhatsApp.

#### Scenario: Venta de ventanilla consentida
- **WHEN** se confirma una venta de ventanilla con consentimiento explícito de WhatsApp
- **THEN** MI05 persiste dentro de la transacción un evento `CounterSaleWhatsappRequested` por cada celular normalizado distinto, MI07 envía a cada uno la plantilla `pasaje_confirmado` con el primer nombre y los asientos de ese grupo, y la venta no espera la respuesta de WhatsApp.

#### Scenario: Venta de ventanilla sin consentimiento
- **WHEN** se confirma una venta de ventanilla sin el campo de consentimiento o con `whatsappConsent` igual a `false`
- **THEN** MI05 no crea eventos `CounterSaleWhatsappRequested`, MI07 no envía mensajes para esa venta y el evento `CounterSaleCompleted` conserva su contrato actual.

#### Scenario: Compra confirmada sin consentimiento o celular
- **WHEN** MI07 recibe cualquiera de los eventos admitidos sin consentimiento de WhatsApp o sin celular válido
- **THEN** registra la entrega como `Skipped`, no llama al proveedor y confirma el mensaje de RabbitMQ.

#### Scenario: WhatsApp no disponible
- **WHEN** el proveedor no responde o devuelve un fallo reintentable
- **THEN** la operación de compra permanece confirmada y la notificación se reintenta de forma limitada y asíncrona; al agotar intentos, el mensaje se conserva en dead-letter para diagnóstico.

#### Scenario: Evento con nombres de campo en PascalCase o camelCase
- **WHEN** MI07 recibe un evento válido con las propiedades de `notification` en PascalCase o camelCase
- **THEN** procesa ambos formatos de manera equivalente y envía `pasaje_confirmado` con los seis parámetros requeridos.

### Requirement: Idempotencia de entrega
El consumidor SHALL impedir que la redelivery del mismo evento genere más de una entrega registrada por identificador de mensaje y destinatario.

#### Scenario: Mensaje repetido después de una entrega registrada
- **WHEN** RabbitMQ entrega de nuevo un mensaje cuyo estado para ese destinatario ya es `Sent` o `Skipped`
- **THEN** MI07 no vuelve a llamar al gateway y confirma el mensaje.

#### Scenario: Dos consumidores reciben el mismo mensaje concurrentemente
- **WHEN** dos consumidores intentan procesar simultáneamente el mismo identificador de mensaje y destinatario
- **THEN** la restricción única de la entrega concede el procesamiento a un solo consumidor y persiste un único resultado para ese identificador y destinatario.

#### Scenario: Falla de Meta registrada
- **WHEN** Meta rechaza permanentemente el mensaje
- **THEN** MI07 registra `Failed` sin incluir el cuerpo de respuesta ni datos personales en logs y confirma o enruta el mensaje según su política de errores no reintentables.

### Requirement: Privacidad, consentimiento y secretos de WhatsApp
El sistema SHALL limitar el uso de datos personales al mensaje consentido y SHALL proteger credenciales, teléfonos y respuestas del proveedor.

#### Scenario: Publicar datos mínimos para la notificación
- **WHEN** la compra se confirma con consentimiento
- **THEN** el evento contiene únicamente el primer nombre, teléfono de contacto, consentimiento y su fecha, origen, destino, salida, asientos y código de venta o reserva requeridos para la plantilla; no contiene DNI, correo ni datos de tarjeta.

#### Scenario: No hay consentimiento
- **WHEN** la compra se confirma sin consentimiento de WhatsApp
- **THEN** el evento no contiene nombre ni teléfono del pasajero para WhatsApp y el consumidor registra `Skipped`.

#### Scenario: Registrar diagnóstico de envío
- **WHEN** se registra un intento de entrega o un error del proveedor
- **THEN** los logs no contienen token, cuerpo de respuesta de Meta ni teléfono completo y, si muestran un teléfono, lo enmascaran.

#### Scenario: Configurar el proveedor
- **WHEN** el sistema inicia en Development o CI sin configuración real de WhatsApp
- **THEN** usa `Fake`; en Production rechaza el proveedor `Fake`, y ninguna respuesta de API ni archivo versionado expone tokens.

### Requirement: Compatibilidad y recuperación del transporte
El publicador y el consumidor SHALL conservar los eventos hasta confirmación durable, aplicar reintentos limitados y exponer únicamente el estado operativo de los workers.

#### Scenario: Publicación confirmada
- **WHEN** RabbitMQ confirma la publicación del evento en `transport.events` con routing key igual a `EventType`
- **THEN** MI05 marca `ProcessedAtUtc`; antes de la confirmación el evento permanece reintentable.

#### Scenario: RabbitMQ no disponible
- **WHEN** RabbitMQ no está disponible al publicar un mensaje Outbox
- **THEN** MI05 conserva el evento sin marcarlo procesado, reintenta con backoff limitado y no altera la compra.

#### Scenario: Evento inválido o intentos agotados
- **WHEN** un mensaje no se puede procesar tras el máximo de intentos
- **THEN** RabbitMQ lo enruta a la dead-letter queue y los estados de salud muestran indisponibilidad sin incluir credenciales ni payload.
