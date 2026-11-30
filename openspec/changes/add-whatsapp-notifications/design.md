# Design

## Context

Consúltese `proposal.md` y las deltas `specs/whatsapp-notifications/spec.md` y `specs/online-payment/spec.md`. MI05 ya persiste `OnlineSaleConfirmed` en `sales_payments.outbox_messages` dentro de la transacción coordinada de pago, pero la fila solo tiene `id`, `event_type`, `payload`, `occurred_at_utc` y `processed_at_utc`. MI07 ya tiene proyecto y `AuditNotificationsDbContext` con esquema `audit_notifications`, pero aún no contiene casos de uso ni entidades de notificación. El contrato MI04 `IReservationsOnlinePaymentsApi` ya devuelve datos de contacto y pasajero en algunos DTO, aunque `ConfirmedOnlineReservation` solo expone identificadores de asientos y códigos; el Host coordina MI04 y MI05.

## Goals / Non-Goals

**Goals:**

- Llevar el evento confirmable desde el Outbox hasta la entrega WhatsApp con consentimiento, reintentos acotados e idempotencia persistida.
- Mantener interfaces de aplicación como frontera para RabbitMQ, PostgreSQL y WhatsApp, sin referencias de Domain a EF Core, ASP.NET o proveedores.
- Permitir Development/CI deterministas con proveedor Fake y una ejecución manual segura contra el número de prueba de Meta.

**Non-Goals:**

- Cambiar el resultado de pago, la emisión de pasajes, las pantallas de compra o el consentimiento que registra el flujo actual.
- Enviar mensajes de ventanilla, marketing, recordatorios preventivos o una plantilla distinta de `pasaje_confirmado`.
- Garantizar entrega exactly-once frente a un fallo de proceso ocurrido después de que Meta acepta el mensaje y antes de persistir el resultado local; WhatsApp Cloud API no ofrece una clave de idempotencia para este envío.

## Decisions

### 1. Contratos y dirección de dependencias

- MI07 Application define `INotificationGateway.SendTemplateAsync` y el caso de uso de procesar `OnlineSaleConfirmed`; el dominio de MI07 contiene el agregado/estado de `NotificationDelivery` sin dependencias externas. MI07 Infrastructure implementa `WhatsAppNotificationAdapter`, `FakeNotificationGateway`, persistencia y consumo RabbitMQ.
- MI05 conserva propiedad de `OutboxMessage` y su publicación. El Host registra ambos workers y los contratos públicos necesarios, sin hacer que MI05 consulte tablas MI04/MI07 ni que MI07 consulte MI04/MI05.
- Para completar el evento, ampliar de forma aditiva el resultado del contrato público `IReservationsOnlinePaymentsApi.ConfirmOwnedReservationAsync` con una instantánea opcional para notificaciones, construida dentro de MI04 desde datos propios. Incluir primer nombre, celular solo con consentimiento, consentimiento/fecha UTC, ruta, salida y números de asiento. El Host serializa esta instantánea en `OnlineSaleConfirmed` junto a los campos ya existentes. No incluir documento, email, datos de tarjeta ni nombre/teléfono sin consentimiento. Consumidores antiguos ignoran las propiedades nuevas.
- El consumidor valida la versión/campos requeridos del evento; los campos desconocidos se ignoran. Si no hay consentimiento o celular, registra `Skipped` sin llamada de red.

### 2. Publicación Outbox y RabbitMQ

- Agregar a `sales_payments.outbox_messages` mediante migración nueva `attempt_count`, `next_attempt_at_utc`, `last_error` y `dead_lettered_at_utc` (o campos equivalentes); nunca editar migraciones aplicadas. `last_error` se limita y sanitiza, sin token, payload, teléfono ni cuerpo de Meta.
- El despachador procesa lotes pequeños dentro de transacciones cortas: selecciona mensajes pendientes y vencidos con `FOR UPDATE SKIP LOCKED`, publica en exchange durable `transport.events` con routing key `EventType`, delivery mode persistente y publisher confirms. Solo después de confirmación asigna `ProcessedAtUtc`. Si publicar/confirmar falla, actualiza contador, próximo intento con backoff exponencial acotado y error sanitizado; al alcanzar el máximo deja de competir por la fila y registra el estado terminal para operación/diagnóstico.
- La conexión usa `RABBITMQ_HOST`, `RABBITMQ_PORT`, `RABBITMQ_USER` y `RABBITMQ_PASSWORD`. Compose pasa usuario/contraseña a `api`, usando los valores locales existentes.
- MI07 declara cola durable enlazada al exchange para `OnlineSaleConfirmed`, una cola de reintento con TTL/DLX y una dead-letter queue. El consumidor usa ack manual. Reintenta excepciones transitorias de forma limitada; errores permanentes se guardan `Failed` y se enrutan/acknowledge según política para no ciclar.
- Añadir migración MI05 para seguimiento Outbox y migración MI07 para `notification_deliveries` en `audit_notifications`, con clave única `(message_id, recipient_key)`; `recipient_key` será un hash estable del E.164, no el número en claro. Guardar estado (`Processing`, `Sent`, `Failed`, `Skipped`), timestamps, intento, `meta_message_id` y error sanitizado. El teléfono no se persiste en la tabla de entregas.

### 3. Idempotencia y ventana de fallo externa

- Antes de llamar a WhatsApp, MI07 reclama de forma atómica la clave única de mensaje+destinatario; redeliveries que encuentren `Sent` o `Skipped` no repiten la llamada. Estados recuperables se actualizan de manera transaccional y los mensajes se ackean después de persistir un resultado durable.
- RabbitMQ proporciona entrega al menos una vez. Una caída justo después de la aceptación de Meta y antes de persistir `Sent` puede volver a enviar el mensaje al reintentar; se registra como limitación conocida y se prueba idempotencia para duplicados ya persistidos, sin prometer exactly-once externo.
- El gateway devuelve un resultado tipado con id de mensaje de Meta y clasifica 429/5xx/timeout como reintentables; errores 4xx no reintentables quedan `Failed`. El cuerpo de error remoto no se registra ni se incluye en respuesta pública.

### 4. WhatsApp Cloud API y plantilla

- Un único `HttpClient` tipado en MI07 Infrastructure hace `POST https://graph.facebook.com/{WHATSAPP_API_VERSION}/{WHATSAPP_PHONE_NUMBER_ID}/messages`, `Authorization: Bearer` desde configuración y timeout total de 10 s. Número `to` en E.164 sin `+`: `51` más el celular peruano de nueve dígitos.
- JSON: `messaging_product: "whatsapp"`, `type: "template"`, `template.name` desde configuración, `template.language.code` desde configuración y `components` con `body` y seis parámetros `text`, en orden: primer nombre, origen, destino, fecha/hora local `dd/MM/yyyy HH:mm` en `America/Lima`, asientos separados por `, `, código de reserva/venta.
- El valor por defecto de `WHATSAPP_API_VERSION` será `v27.0`, versión vigente confirmada para el diseño (2026-11-29); mantenerlo configurable para actualizarlo sin cambiar contratos. La plantilla aprobada se configura como `pasaje_confirmado`, idioma `es`. Contrato oficial de envío de templates: [Meta WhatsApp Cloud API — Send Message Template Text](https://www.postman.com/meta/whatsapp-business-platform/request/o65u5m5/send-message-template-text), que documenta `POST /{Phone-Number-ID}/messages` con `type=template`; [versionado oficial de Graph API](https://developers.facebook.com/docs/graph-api/guides/versioning?locale=en_US).
- `WHATSAPP_PROVIDER=Fake` por defecto en Development y CI. `Fake` en Production hace fallar el arranque. `WhatsApp` exige token, Phone Number ID, WABA ID y configuración válida. `.env.example` declara variables vacías para secretos; ningún secreto se añade a git, imágenes, logs o APIs. El número y el token se pasan solo al proceso API mediante variables de entorno/Compose.
- En logs se registra id de evento, estado, intento, latencia y teléfono enmascarado (por ejemplo `******123`); nunca nombre, teléfono completo, token, payload ni respuesta cruda del proveedor.

### 5. Configuración, arranque y health

- Usar Central Package Management en `src/backend/Directory.Packages.props` para la versión compatible de `RabbitMQ.Client`; implementar conexiones compartidas y reconexión con cierre ordenado en los workers.
- Ampliar `docker-compose.yml` y `.env.example` con `RABBITMQ_USER`, `RABBITMQ_PASSWORD`, `WHATSAPP_PROVIDER`, `WHATSAPP_ACCESS_TOKEN`, `WHATSAPP_PHONE_NUMBER_ID`, `WHATSAPP_BUSINESS_ACCOUNT_ID`, `WHATSAPP_API_VERSION`, `WHATSAPP_TEMPLATE_NAME` y `WHATSAPP_TEMPLATE_LANGUAGE`; solo el nombre, versión y lenguaje llevan defaults no secretos.
- En Development, migrar esquema MI07 junto con los demás contextos durante el arranque existente; en Integration se crean ambas migraciones sobre PostgreSQL Testcontainers. No añadir claves o destinatarios reales.
- Añadir health check de estado de los workers. `Healthy` requiere worker iniciado y heartbeat reciente; `Unhealthy` cuando el worker no puede conectarse o lleva tiempo detenido. El endpoint sigue mostrando componentes/estado, nunca host, usuario, payload, teléfono o token.

### 6. Riesgos y límites de datos

- [RabbitMQ o Meta indisponibles] → compra confirmada no retrocede; usar reintentos limitados, dead-letter y health del worker.
- [Entrega duplicada en la ventana Meta-DB] → deduplicar por evento/destinatario y documentar que la API externa no ofrece exactly-once para el envío.
- [PII en cola o errores] → añadir nombre/teléfono solo con consentimiento, minimizar el evento, enmascarar logs y sanitizar `LastError`; definir retención operativa de colas/filas en configuración sin convertir Outbox en historial de perfil.
- [Cambios de Graph API o plantilla] → versión configurable y prueba de contrato HTTP del JSON; el cambio usa únicamente la plantilla utility aprobada `pasaje_confirmado`.
- [Orden de CI afectado por rate limiter de login] → mantener los pasos existentes `Restart API before ...` con espera a `/health` después de suites que ejercen el límite y antes de otras suites que autentican. Cualquier búsqueda de viaje incorporada en pruebas utilizará mañana en `America/Lima`, pues las salidas partidas se excluyen.

## Migration Plan

1. Añadir campos de reintento del Outbox en migración nueva de `SalesPaymentsDbContext` y tabla/índice único de entregas en migración nueva de `AuditNotificationsDbContext`.
2. Desplegar RabbitMQ con exchange, colas durable/retry/DLX; conservar mensajes Outbox pendientes.
3. Desplegar Host con proveedor Fake por defecto en Development/CI, workers y health check; validar compra sin consentimiento y con consentimiento en Fake.
4. Para prueba manual, configurar credenciales temporales del número de prueba de Meta y un destinatario verificado fuera del repo; ejecutar el flujo y quitar/rotar credenciales al terminar.
5. Rollback: detener consumidores/publicador sin borrar tablas ni mensajes; las compras continúan confirmándose y Outbox se conserva. La migración de esquema se revierte solo si no hay datos que necesiten retención; se prefiere forward-fix.

## Open Questions

Sin preguntas pendientes. La selección/actualización de `RabbitMQ.Client` se verificará contra el target .NET 8 y se fijará en `Directory.Packages.props` durante implementación.
