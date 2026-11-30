# Tasks

## 1. Contratos y dominio

- [x] 1.1 Definir en Shared.Contracts el DTO aditivo `OnlineSaleNotificationSnapshot` y agregarlo como campo opcional al resultado público de confirmación MI04; verificar compilación de los consumidores actuales y que el contrato no contenga DNI, correo ni datos de tarjeta.
- [x] 1.2 Completar en MI04 la instantánea desde datos propios de la reserva y el viaje, incluyendo primer nombre, teléfono solo con consentimiento, consentimiento/fecha UTC, origen, destino, salida UTC y asientos; verificar Unit del mapeo y los casos sin consentimiento/celular.
- [x] 1.3 Incorporar en MI07 Domain los estados y reglas de `NotificationDelivery` (`Processing`, `Sent`, `Failed`, `Skipped`) sin referencias a EF Core, ASP.NET, RabbitMQ o HTTP; verificar Unit para transiciones, duplicado y datos inválidos.

## 2. Aplicación MI07

- [x] 2.1 Definir `INotificationGateway` y contratos de plantilla/resultado en MI07 Application; verificar con Architecture/compilación que Domain no referencia Infrastructure y Application depende solo de Domain e interfaces.
- [x] 2.2 Implementar el caso de uso MI07 para procesar `OnlineSaleConfirmed`, deduplicar por id de mensaje+destinatario y registrar `Skipped` por falta de consentimiento/celular; verificar Unit con gateway falso y mensajes repetidos.
- [x] 2.3 Clasificar fallos transitorios y permanentes en el contrato de aplicación y decidir ack/retry sin incluir detalles sensibles; verificar Unit para el resultado reintentable y terminal.

## 3. Infraestructura MI05 y MI07

- [x] 3.1 Implementar `WhatsAppNotificationAdapter` con HttpClient tipado, Bearer, timeout de 10 s, formato de teléfono y payload de seis parámetros según la plantilla configurada; verificar Unit con `HttpMessageHandler` falso para éxito, 400 y 429/5xx.
- [x] 3.2 Implementar `FakeNotificationGateway` para Development/CI y registro de llamadas sin datos sensibles; verificar Unit de éxito, deduplicación y que los logs enmascaren el celular.
- [x] 3.3 Fijar con Central Package Management una versión de `RabbitMQ.Client` compatible con .NET 8; verificar restore/build sin referencias de RabbitMQ desde Domain/Application.
- [x] 3.4 Implementar el publicador MI05 con exchange durable `transport.events`, routing key `EventType`, mensajes persistentes y publisher confirms; verificar Unit del ruteo y confirmación.
- [x] 3.5 Ampliar `OutboxMessage` y su configuración con contador, próximo intento, error sanitizado y estado terminal; crear migración nueva de `SalesPaymentsDbContext` sin editar migraciones anteriores y verificarla con prueba de esquema.
- [x] 3.6 Implementar selección de lotes con `FOR UPDATE SKIP LOCKED`, actualización de `ProcessedAtUtc` solo después de confirmación y backoff exponencial limitado; verificar Integration de claim concurrente y reintento.
- [x] 3.7 Crear `NotificationDelivery`/repositorio MI07 con índice único `(message_id, recipient_key)` y migración nueva de `AuditNotificationsDbContext`; verificar la migración y las restricciones en Integration con PostgreSQL Testcontainers.
- [x] 3.8 Implementar cola durable, consumidor con ack manual, reintentos limitados y dead-letter queue; verificar Integration con RabbitMQ Testcontainers para entrega, redelivery, duplicado y RabbitMQ caído.
- [x] 3.9 Añadir validación de configuración `WHATSAPP_PROVIDER`, impedir Fake en Production y validar que WhatsApp requiera configuración completa; verificar Unit/Integration de cada combinación sin secretos reales.

## 4. Host y configuración de despliegue

- [x] 4.1 Registrar contratos, repositorios, gateways, workers y conexiones en el composition root respetando los límites MI05/MI07; verificar `dotnet build` y Architecture.
- [x] 4.2 Coordinar en Host el snapshot opcional de MI04 con la escritura de `OnlineSaleConfirmed` en MI05, conservando la transacción de compra y los campos previos; verificar Integration de aprobación con consentimiento y sin consentimiento.
- [x] 4.3 Añadir health check del despachador/consumidor basado en ejecución y heartbeat reciente, sin filtrar host, token ni payload; verificar `GET /health` en Integration.
- [x] 4.4 Configurar en `docker-compose.yml` las variables RabbitMQ USER/PASSWORD para la API y las variables WHATSAPP_PROVIDER, token, phone number ID, business account ID, API version, template y language; actualizar `.env.example` con valores secretos vacíos y verificar que no contiene credenciales reales.
- [x] 4.5 Configurar en CI Fake por defecto y mantener los pasos `Restart API before ...` con espera a `/health` antes de suites que inician sesión después de la prueba de límite; verificar el orden del workflow y que ninguna búsqueda nueva use viajes de hoy.

## 5. Pruebas y guía de operación

- [x] 5.1 Agregar pruebas Unit del armado de los seis parámetros (incluye fecha `America/Lima`, asientos y código), conversión E.164, enmascarado de teléfono, timeout, HTTP 400 y HTTP 429/5xx; verificar la suite Unit.
- [x] 5.2 Agregar Integration con PostgreSQL y RabbitMQ Testcontainers para compra aprobada → Outbox → cola → Fake `Sent` una vez, falta de consentimiento/celular → `Skipped`, mensaje duplicado sin segundo envío, y RabbitMQ caído → reintento; verificar todos los escenarios con Docker.
- [x] 5.3 Agregar prueba Integration para que dos workers reclamen el mismo mensaje sin crear dos entregas registradas y verificar índices, estado y ack durable; documentar la limitación de la ventana Meta-DB.
- [x] 5.4 Ejecutar Architecture/NetArchTest y verificar explícitamente la regla de dependencias MI07 y la ausencia de referencias de Domain/Application a RabbitMQ, EF Core y HttpClient.
- [x] 5.5 Crear `tests/README.md` con la prueba manual: levantar Compose, configurar el número de prueba de Meta y un destinatario verificado por variables de entorno, seleccionar WhatsApp solo localmente, confirmar compra con consentimiento, comprobar el mensaje y retirar las credenciales; verificar que el procedimiento no imprime ni guarda secretos.
- [x] 5.6 Agregar/ajustar Jest API y colección Postman solo para los contratos HTTP existentes afectados (por ejemplo health y flujo de compra), sin exponer token, número ni un endpoint diagnóstico nuevo; verificar Jest API y Newman contra la API real. La entrega Fake se valida en Integration.

## 6. Verificación final

- [x] 6.1 Ejecutar `dotnet build src/backend/TransportPlatform.sln --no-restore -m:1 -nodeReuse:false` y corregir errores; registrar resultado.
- [x] 6.2 Ejecutar pruebas Unit y Architecture con `--no-restore`, además de Integration completa con Testcontainers; registrar cantidades y resultados. Resultado (2026-11-30): Unit 193/193, Architecture 2/2, Integration 36/36 (credenciales RabbitMQ de prueba alineadas en `WhatsAppOutboxPipelineTests` y `HealthEndpointTests`).
- [x] 6.3 Ejecutar Jest API y Newman contra Compose, verificando health y el flujo de compra sin alterar el límite de login; registrar resultados. Resultado (2026-11-30): `/health` healthy con `notification_workers`, Jest API 17/17 (`--runInBand`), Newman 126/126 assertions, 87 requests.
- [x] 6.4 Ejecutar `openspec validate add-whatsapp-notifications --strict` y `openspec validate --all --strict`; registrar ambos resultados.
