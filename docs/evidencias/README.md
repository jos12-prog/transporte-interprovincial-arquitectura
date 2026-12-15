# Evidencias de entrega — Sprints 2 y 3 y entrega final

> **Entrega final (13–14/12/2026):** asistente de viaje con IA, E2E con Playwright, 3 réplicas con balanceador y k6, despliegue continuo y dominio propio con CDN están en [**entrega-final.md**](entrega-final.md). URL pública: **https://rutaandina.me**.

Índice que relaciona las 8 actividades y los 5 entregables del Sprint 2 con los documentos, pruebas y resultados del repositorio. Las cifras de la columna "Resultado" se midieron el **2026-11-26**, salvo donde se indica otra fecha. El resumen de atributos de calidad (objetivo frente a lo obtenido) está en [**atributos-calidad.md**](atributos-calidad.md).

| Actividad del Sprint 2 | Evidencia / ubicación | Resultado |
|---|---|---|
| 1. Estilo arquitectónico: monolito modular | `docs/02-arquitectura-software/`, `src/backend/Modules/`, [`solid-y-patrones.md`](solid-y-patrones.md) | Módulos con contratos públicos y esquema propio en PostgreSQL. NetArchTest (`tests/Architecture/LayeringTests.cs`) verifica los límites: 2/2 en verde. |
| 2. Patrón arquitectónico: Clean Architecture | `src/backend/Modules/*/{Domain,Application,Infrastructure,Presentation}` | Capas por módulo; la regla de dependencias la comprueba NetArchTest. |
| 3. Especificaciones SDD (OpenSpec) | `openspec/specs/*`, `openspec/changes/archive/*` | 8 specs principales: `domain-baseline`, `service-health`, `trip-search`, `seat-hold-reservation`, `identity-access`, `platform-administration`, `agency-catalog-administration`, `counter-sales` (56 requisitos, 137 escenarios). 8 changes archivados, cada uno con proposal, design, tasks y criterios de aceptación (escenarios WHEN/THEN). `openspec validate --all --strict` en verde. |
| 4. Endpoints REST con OpenAPI/Swagger | `http://localhost:8080/swagger`; [captura 02](capturas/02-swagger.png), [02b](capturas/02b-swagger.png), [02c](capturas/02c-swagger.png) | 41 endpoints en 8 grupos: búsqueda, asientos y holds, autenticación, agencias del personal, administración de plataforma, catálogo de agencia y health. Los endpoints protegidos usan JWT (candado en Swagger). |
| 5. Base de datos y caché | [`bd-y-cache.md`](bd-y-cache.md); prueba con volumen alto en [`escalabilidad-bd.md`](escalabilidad-bd.md) (14/12) | EXPLAIN real con y sin índices (captura histórica del 22/11: 70 viajes, 1.120 asientos), índices B-Tree, Redis cache-aside con circuit breaker y comparación con Redis activado y desactivado. Incluye el hallazgo y la corrección del 26/11. |
| 6. SOLID y patrones de diseño | [`solid-y-patrones.md`](solid-y-patrones.md) | Ejemplos con rutas del código actual. |
| 7. Pruebas automatizadas y CI/CD | Frontend: `src/frontend/src/**/*.test.tsx`; API: `tests/api/`; backend: `tests/Unit`, `tests/Integration`; [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml) | Jest frontend **80/80** (11 suites, 2026-11-28), cobertura **83,39 % líneas**, 74,79 % sentencias, 63,65 % ramas, 67,82 % funciones; medición del 26/11: 83,11 % líneas ([04](capturas/04-cobertura-frontend.png), [04b](capturas/04b-cobertura-frontend-resumen.png)). xUnit (2026-11-28): 121 unitarias, 2 de arquitectura e Integration 20/20 de venta en ventanilla ([16](capturas/16-integration-counter-sales.png)); en la medición del 26/11: cobertura **81,3 % líneas** y 69,6 % ramas ([03](capturas/03-cobertura-backend.png), [03b](capturas/03b-pruebas-backend.png)). GitHub Actions: CI #24 de `main` en verde ([05](capturas/05-actions.png)) y `merge: add-counter-sales` en verde (2026-11-28). |
| 8. Atributos de calidad (Postman, k6, Jest) | [**atributos-calidad.md**](atributos-calidad.md), `tests/postman/`, `tests/performance/` | Newman **70** solicitudes y **104/104** aserciones (2026-11-28, [18](capturas/18-newman-counter-sales.png)); medición anterior 58/92 ([01](capturas/01-newman.png)). Jest API **14/14** ([17](capturas/17-jest-api-counter-sales.png)). k6 de 200 a 2.000 VUs: con Redis, p95 103 ms con 200 VUs, **99,86 % HIT** y **0 errores en 764.317 solicitudes** ([13](capturas/13-k6-dashboard-redis-activado.png), [14a](capturas/14a-k6-umbrales-redis-activado.png), [14b](capturas/14b-k6-resultados-redis-activado.png)); sin Redis, p95 158 ms y 0 errores ([15a](capturas/15a-k6-umbrales-redis-desactivado.png), [15b](capturas/15b-k6-resultados-redis-desactivado.png)). Concurrencia EQ-02 (22/11): 1 éxito y 49 respuestas 409 ([concurrencia-eq02.md](concurrencia-eq02.md)). |

### Entregables

| Entregable | Dónde está |
|---|---|
| Código fuente organizado según la arquitectura | `src/backend/Modules/`, `src/frontend/src/` |
| Primera versión funcional | `docker compose up --build -d`; capturas de UI 06 a 12 y 20 a 24 (ventanilla) |
| Documentación de API con OpenAPI/Swagger | `/swagger`; capturas 02, 02b y 02c |
| Pruebas con Jest y reporte de cobertura | Capturas 03, 03b, 04 y 04b; `npm --prefix src/frontend test -- --coverage` |
| Evidencias de validación de atributos de calidad | [atributos-calidad.md](atributos-calidad.md); reportes k6 en JSON y HTML (`search-load-redis-*-2026-11-26.json`, `k6-busqueda-redis-*.html`); [postman-agency-catalog.json](postman-agency-catalog.json) |

### Archivos de resultados

- **k6, 2026-11-26:** [`search-load-redis-enabled-2026-11-26.json`](search-load-redis-enabled-2026-11-26.json), [`search-load-redis-disabled-2026-11-26.json`](search-load-redis-disabled-2026-11-26.json), y los reportes con gráficos [`k6-busqueda-redis-activado.html`](k6-busqueda-redis-activado.html) y [`k6-busqueda-redis-desactivado.html`](k6-busqueda-redis-desactivado.html) (se abren en el navegador).
- **k6, 2026-11-22 (histórico):** [`search-load-redis-enabled.json`](search-load-redis-enabled.json) y [`search-load-redis-disabled.json`](search-load-redis-disabled.json).
- **Newman:** [`postman-agency-catalog.json`](postman-agency-catalog.json) (26/11), [`postman-platform-admin.json`](postman-platform-admin.json) y [`postman-sprint2.json`](postman-sprint2.json) (históricos).

### Cómo repetir la carga con k6

```powershell
docker compose up --build -d
$env:API_BASE_URL='http://localhost:8080'; $env:SEARCH_ORIGIN='Ayacucho'; $env:SEARCH_DESTINATION='Lima'
$env:K6_WEB_DASHBOARD='true'; $env:REDIS_MODE='enabled'; $env:K6_WEB_DASHBOARD_EXPORT='docs/evidencias/k6-busqueda-redis-activado.html'
1..30 | ForEach-Object { Invoke-WebRequest "http://localhost:8080/api/v1/trips/search?origin=Ayacucho&destination=Lima&date=2026-11-26" -UseBasicParsing | Out-Null }
Start-Sleep -Seconds 35
k6 run --summary-export docs/evidencias/search-load-redis-enabled-2026-11-26.json tests/performance/search-load.js
docker compose stop redis
$env:REDIS_MODE='disabled'; $env:K6_WEB_DASHBOARD_EXPORT='docs/evidencias/k6-busqueda-redis-desactivado.html'
k6 run --summary-export docs/evidencias/search-load-redis-disabled-2026-11-26.json tests/performance/search-load.js
docker compose start redis
```

Cambia la fecha de la búsqueda por el día de la prueba. Mientras corre, el panel en vivo está en `http://localhost:5665`.

## add-agency-catalog-admin

### Qué se verificó

- MI03 y MI04 sobre una base nueva: migración de esquema, seed regional por empresa, programación y cancelación transaccional, reservas/asientos, caché y conflictos de ámbito.
- Contratos HTTP del catálogo, búsqueda y mapa: Jest API de plataforma/catálogo **9/9** (5 suites) e identidad **4/4**.
- Newman contra la API en Docker Compose: **58 requests, 92/92 assertions, 0 fallos**; reporte [postman-agency-catalog.json](postman-agency-catalog.json).
- Seed Development: **34 rutas, 238 viajes y 2.688 `trip_seats`**. Las rutas y tarifas se separan por empresa; se incluyen las provincias de Ayacucho y Ayacucho–Lima.
- Capturas de superadmin: [06 — Empresas](capturas/06-superadmin-empresas.png), [07 — Modelos](capturas/07-superadmin-modelos.png).
- Capturas de agencia: [08 — Vehículos](capturas/08-agencia-vehiculos.png), [09 — Registrar vehículo](capturas/09-agencia-registrar-vehiculo.png), [10 — Viajes](capturas/10-agencia-viajes.png), [11 — Tarifas](capturas/11-agencia-tarifas.png), [12 — Rutas](capturas/12-agencia-rutas.png).

### Comandos de verificación

Desde PowerShell en la raíz. El test Integration crea su PostgreSQL de Testcontainers; los comandos de Jest API y Newman apuntan al API de Compose.

```powershell
$env:MSBUILDDISABLENODEREUSE='1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER='0'
dotnet test tests/Integration/TransportPlatform.Integration.Tests.csproj -m:1 -nodeReuse:false

docker compose up --build -d
docker compose ps
Invoke-RestMethod http://localhost:8080/health

$env:API_BASE_URL='http://localhost:8080'
npm --prefix tests/api run test:coverage

npx newman run tests/postman/RutaAndina-Sprint2.postman_collection.json --env-var "agentPassword=$env:IDENTITY_SEED_AGENT_PASSWORD" --env-var "agencyAdminPassword=$env:IDENTITY_SEED_AGENCY_ADMIN_PASSWORD" --env-var "superAdminPassword=$env:IDENTITY_SEED_SUPER_ADMIN_PASSWORD" --reporters cli,json --reporter-json-export docs/evidencias/postman-agency-catalog.json
docker compose down
```

Si hay un volumen local de una versión anterior del esquema, recrearlo antes del arranque con `docker compose down -v`; esto elimina el volumen local de PostgreSQL. Verificación reportada: CI #22 verde en `feat/add-agency-catalog-admin` (commit `0ebadda`), Integration **17/17**, Jest API plataforma/catálogo **9/9**, Jest identidad **4/4** y Newman local **58 requests, 92/92 assertions, 0 fallos**.

### Criterios de la rúbrica relacionados

| Criterio | Evidencia de este change |
|---|---|
| [1. Problema y requerimientos](../criterios-evaluacion.md#1-problema-y-requerimientos) | Catálogo funcional de rutas, tarifas, vehículos y viajes conforme a RF30–RF33, con límites de empresa/agencia. |
| [4. Desarrollo basado en SDD](../criterios-evaluacion.md#4-desarrollo-basado-en-sdd) | [Proposal, design, tasks y delta specs](../../openspec/changes/archive/2026-11-26-add-agency-catalog-admin/); archivado el 2026-11-26 con las specs sincronizadas y `openspec validate --all --strict` en verde. |
| [5. Pruebas unitarias e integración](../criterios-evaluacion.md#5-pruebas-unitarias-e-integracion) | xUnit existente y Integration/Testcontainers **17/17**, incluida la empresa externa al seed y los flujos del catálogo. |
| [6. Pruebas End to End](../criterios-evaluacion.md#6-pruebas-end-to-end) | Jest API contra la API real y Newman **58 requests, 92/92 assertions, 0 fallos**. |
| [7. Interfaz y UX](../criterios-evaluacion.md#7-interfaz-y-ux) | Capturas 06–12: empresas/modelos de superadmin y pantallas de rutas, vehículos, viajes y tarifas de agencia. |

## Administración de plataforma — criterio de rúbrica

**Criterio asociado:** implementación funcional de los catálogos de superadministración con control de acceso, validación de respuestas y verificación automatizada. La evidencia cubre empresas, agencias y modelos; la exclusión pública de registros inactivos; y los contratos HTTP con respuestas de éxito y error. Se acredita con Integration **15/15**, Jest API (**8/8** administración de plataforma y **4/4** identidad) y Newman (**77/77 assertions**, 0 fallos), junto con la colección [`RutaAndina-Sprint2.postman_collection.json`](../../tests/postman/RutaAndina-Sprint2.postman_collection.json) y el resultado [`postman-platform-admin.json`](postman-platform-admin.json).


## Newman contra Docker Compose

Ejecutar en este orden desde PowerShell, en la raíz del repositorio:

```powershell
docker compose up --build -d
docker compose ps
Invoke-RestMethod http://localhost:8080/health
npx newman run tests/postman/RutaAndina-Sprint2.postman_collection.json --reporters cli,json --reporter-json-export docs/evidencias/postman-sprint2.json
docker compose down
```

Espera a que `docker compose ps` muestre los servicios healthy y que `/health` muestre `postgresql`, `redis` y `rabbitmq` saludables antes de Newman. El test Newman queda registrado en `docs/evidencias/postman-sprint2.json`.

## add-counter-sales

### Qué se verificó

- MI04/MI05: Integration **20/20** (verificado por el usuario), incluidos venta, retención, concurrencia, idempotencia, privacidad, PDF y cancelación.
- Jest API contra la API real: **14/14** tras reconstruir Docker (2026-11-28), incluida la aserción de `departureAtUtc` en Mis operaciones. Newman: verificación reportada por el usuario de **70 requests, 104/104 aserciones y 0 fallos**, en [postman-counter-sales.json](postman-counter-sales.json).
- El PDF descargado desde el contenedor corresponde al pasaje **RA-T000013**, sin DNI registrado y con método **Efectivo**.
- Verificación local de esta iteración: build .NET sin restore **0 errores** (8 advertencias NU1900 por no alcanzar nuget.org para metadatos de vulnerabilidad); Unit **121/121**; Architecture **2/2**; build frontend correcto; Jest frontend **11 suites, 80/80**.
- La decisión de captura de pasajero permite DNI opcional y requiere nombres, apellidos y celular. QuestPDF 2026.9.x usa Lato incluido en el paquete, no fuentes del sistema.
- Evidencia para repetir/verificar: [Integration de flujo](../../tests/Integration/CounterSalesWorkflowApiTests.cs), [autorización Integration](../../tests/Integration/CounterSalesApiAuthorizationTests.cs), [Jest API](../../tests/api/src/counter-sales.test.ts), [colección Postman](../../tests/postman/RutaAndina-Sprint2.postman_collection.json) y [guía Postman/Newman](../../tests/postman/README.md).

Capturas de evidencia:

- [16 — Integration de venta](capturas/16-integration-counter-sales.png)
- [17 — Jest API](capturas/17-jest-api-counter-sales.png)
- [18 — Newman](capturas/18-newman-counter-sales.png)
- [19 — PDF del pasaje](capturas/19-pdf-pasaje.png)
- [20 — Panel de ventanilla](capturas/20-ui-panel-ventanilla.png)
- [21 — Venta y asientos](capturas/21-ui-venta-asientos.png)
- [22 — Cobro](capturas/22-ui-cobro.png)
- [23 — Pasajes emitidos](capturas/23-ui-emitido.png)
- [24 — Mis operaciones](capturas/24-ui-mis-operaciones.png)

### Comandos de verificación

Comandos usados desde PowerShell en la raíz del repositorio:

```powershell
$env:MSBUILDDISABLENODEREUSE='1'
$env:DOTNET_CLI_USE_MSBUILD_SERVER='0'
dotnet build src/backend/TransportPlatform.sln --no-restore -m:1 -nodeReuse:false
dotnet test tests/Unit/TransportPlatform.Unit.Tests.csproj --no-restore -m:1 -nodeReuse:false
dotnet test tests/Architecture/TransportPlatform.Architecture.Tests.csproj --no-restore -m:1 -nodeReuse:false
npm --prefix src/frontend run build
npm --prefix src/frontend test -- --runInBand
openspec validate --all --strict
```

Integration, Jest API, Newman y descarga del PDF se ejecutaron contra el entorno con Docker por el usuario; no se repiten en esta verificación local.

### Criterios de la rúbrica relacionados

| Criterio | Evidencia |
|---|---|
| [1. Problema y requerimientos](../criterios-evaluacion.md#1-problema-y-requerimientos) | Venta presencial, cobro y emisión de pasajes, con límites de agencia/agente. |
| [4. Desarrollo basado en SDD](../criterios-evaluacion.md#4-desarrollo-basado-en-sdd) | [Proposal, design, tasks y delta spec](../../openspec/changes/archive/2026-11-28-add-counter-sales/). |
| [5. Pruebas unitarias e integración](../criterios-evaluacion.md#5-pruebas-unitarias-e-integracion) | Unit **121/121**, Architecture **2/2**, Integration **20/20**; PDF descargado desde el contenedor. |
| [6. Pruebas End to End](../criterios-evaluacion.md#6-pruebas-end-to-end) | Jest frontend **80/80**; Jest API **14/14**; Newman **104/104 aserciones** sin fallos. |
| [7. Interfaz y UX](../criterios-evaluacion.md#7-interfaz-y-ux) | Capturas 19–24: PDF, panel de ventanilla, venta, cobro, emisión y operaciones. |

## add-online-payment

Pago online con tarjeta mediante Mercado Pago (Checkout API vía Orders API y Card Payment Brick). Culqi se descartó porque rechazó la cuenta de integración por falta de RUC (ver ADR-11).

### Estado de verificación (29/11/2026 22:16 Lima, tras la fidelidad final 9.x; Docker local con `PAYMENTS_PROVIDER=Fake`)

- Unit: **171/171**; Architecture: **2/2**.
- Integration con Testcontainers: **33/33** (compra, aprobación coordinada, rollback ante conflicto, aprobación tardía con reembolso, webhook con firma válida e inválida, migraciones y autorización del mapa y holds).
- Jest frontend: **114/114** en 19 suites, cobertura de líneas **84,66 %**.
- Jest API: **17/17** con `--runInBand` (las suites en paralelo agotan el límite de 30 logins/min por IP). Las búsquedas de prueba usan la fecha de mañana, porque las salidas de hoy que ya partieron se excluyen.
- Newman: **87 solicitudes y 126/126 aserciones** sin fallos ([postman-sprint2.json](postman-sprint2.json), con contraseñas ocultas).
- k6 EQ-02 con login passenger: 50 usuarios sobre el mismo asiento, **1 retención 200 y 49 conflictos 409**, 0 respuestas inesperadas ([concurrencia-eq02-summary.json](concurrencia-eq02-summary.json)).
- Pendiente: prueba manual con credenciales de prueba de Mercado Pago (tarjetas con titular APRO y OTHE), webhook real expuesto con un túnel y capturas.

### Artefactos y comandos

- [Change OpenSpec: proposal, design, tasks y delta specs](../../openspec/changes/archive/2026-11-29-add-online-payment/).
- [Integration de pagos, migraciones, hold y webhook](../../tests/Integration/OnlinePaymentWorkflowApiTests.cs), [aprobación coordinada](../../tests/Integration/OnlinePaymentApprovalCoordinatorTests.cs), [reconciliación del webhook de Mercado Pago](../../tests/Integration/MercadoPagoWebhookReconciliationTests.cs) y [autorización del mapa y holds](../../tests/Integration/ReservationHoldApiTests.cs).
- [Jest API de pagos digitales](../../tests/api/src/online-payment.test.ts), [colección Postman](../../tests/postman/RutaAndina-Sprint2.postman_collection.json) y [guía de Postman/Newman](../../tests/postman/README.md).
- [Prueba k6 de concurrencia con login passenger](../../tests/performance/seat-hold-concurrency.js) y [guía k6](../../tests/performance/README.md).
- [Instrucciones del modo Fake y de la prueba manual con Mercado Pago](../../tests/README.md).

Para repetir localmente, con Docker encendido y el `.env` cargado (incluye `MERCADOPAGO_WEBHOOK_SECRET`):

```powershell
docker compose up --build -d
Invoke-RestMethod http://localhost:8080/health
dotnet test tests/Integration/TransportPlatform.Integration.Tests.csproj -m:1 -nodeReuse:false
$env:API_BASE_URL='http://localhost:8080'
npm --prefix tests/api test -- --runInBand
npx newman run tests/postman/RutaAndina-Sprint2.postman_collection.json --env-var "passengerPassword=$env:POSTMAN_PASSENGER_PASSWORD" --env-var "agentPassword=$env:IDENTITY_SEED_AGENT_PASSWORD" --env-var "agencyAdminPassword=$env:IDENTITY_SEED_AGENCY_ADMIN_PASSWORD" --env-var "superAdminPassword=$env:IDENTITY_SEED_SUPER_ADMIN_PASSWORD" --env-var "mercadoPagoWebhookSecret=$env:MERCADOPAGO_WEBHOOK_SECRET" --reporters cli,json --reporter-json-export docs/evidencias/postman-sprint2.json
k6 run --summary-export docs/evidencias/concurrencia-eq02-summary.json tests/performance/seat-hold-concurrency.js
docker compose down
```

El JSON de Newman guarda los valores de `--env-var`: ocultar las contraseñas antes de cada commit.

Capturas por tomar: pantalla 07 con el Card Payment Brick, compra completa con pasajes (08), Mis viajes (09), descarga del PDF y resultados de las pruebas. Guardarlas en `docs/evidencias/capturas/` y enlazarlas aquí.

### Criterios de la rúbrica relacionados

| Criterio | Evidencia |
|---|---|
| [1. Problema y requerimientos](../criterios-evaluacion.md#1-problema-y-requerimientos) | Compra digital con cuenta passenger, confirmación y pasajes por asiento. |
| [4. Desarrollo basado en SDD](../criterios-evaluacion.md#4-desarrollo-basado-en-sdd) | [Artefactos y delta specs del change](../../openspec/changes/archive/2026-11-29-add-online-payment/). |
| [5. Pruebas unitarias e integración](../criterios-evaluacion.md#5-pruebas-unitarias-e-integracion) | Unit **171/171**, Architecture **2/2**, Integration **33/33**. |
| [6. Pruebas End to End](../criterios-evaluacion.md#6-pruebas-end-to-end) | Jest API **17/17**, Newman **126/126**, k6 EQ-02 1 éxito y 49 conflictos. |
| [7. Interfaz y UX](../criterios-evaluacion.md#7-interfaz-y-ux) | Pantallas 05–09; capturas pendientes. |

## add-whatsapp-notifications

Notificación WhatsApp al confirmarse una compra online: MI04 genera un resumen mínimo (solo con consentimiento), MI05 escribe `OnlineSaleConfirmed` en el Outbox, un worker lo publica en RabbitMQ (`transport.events`) y MI07 lo consume y envía la plantilla `pasaje_confirmado` por WhatsApp Cloud API. Tiene reintentos con cola de espera y dead-letter queue, una sola entrega por mensaje (índice único `(message_id, recipient_key)`) y el celular enmascarado en los logs.

### Estado de verificación (30/11/2026 02:37 Lima; Docker local con `WHATSAPP_PROVIDER=Fake`)

- Unit: **193/193**; Architecture: **2/2**.
- Integration con Testcontainers (PostgreSQL y RabbitMQ): **36/36**. Cubre compra → Outbox → cola → entrega Fake una sola vez, falta de consentimiento → `Skipped`, duplicado sin segundo envío, dos workers sin doble entrega y RabbitMQ caído → reintento.
- `GET /health` con `notification_workers: healthy` (heartbeat del despachador y del consumidor).
- Jest API: **17/17** con `--runInBand`. Newman: **87 solicitudes y 126/126 aserciones**.
- CI de la rama y de `main` en verde tras el merge.
- WhatsApp real: plantilla `pasaje_confirmado` (Utilidad, `es`, 6 variables) enviada a revisión de Meta. Número de prueba verificado con `hello_world` recibido. Captura del mensaje real pendiente hasta la aprobación.

### Artefactos

- [Change OpenSpec archivado](../../openspec/changes/archive/2026-11-30-add-whatsapp-notifications/) y spec [`whatsapp-notifications`](../../openspec/specs/whatsapp-notifications/).
- [Integration del pipeline Outbox → RabbitMQ → WhatsApp](../../tests/Integration/WhatsAppOutboxPipelineTests.cs) y [health](../../tests/Integration/HealthEndpointTests.cs).
- [Prueba manual con WhatsApp real](../../tests/README.md).

### Criterios de la rúbrica relacionados

| Criterio | Evidencia |
|---|---|
| [3. Arquitectura](../criterios-evaluacion.md) | Comunicación asíncrona entre módulos con Outbox y RabbitMQ (MI05 → MI07). |
| [4. Desarrollo basado en SDD](../criterios-evaluacion.md#4-desarrollo-basado-en-sdd) | Proposal, design, 30 tareas y delta spec del change archivado. |
| [5. Pruebas unitarias e integración](../criterios-evaluacion.md#5-pruebas-unitarias-e-integracion) | Unit **193/193**, Integration **36/36**. |

## Despliegue en producción (Sprint 3)

- URL pública: **https://rutaandina.westus2.cloudapp.azure.com** (HTTPS con Let's Encrypt mediante Caddy). Desde el 14/12/2026 la URL principal es **https://rutaandina.me**, con Cloudflare (ver [entrega-final.md](entrega-final.md#5-dominio-propio-y-cdn-cloudflare)).
- Proveedor: Microsoft Azure (Azure for Students), una VM Ubuntu 24.04 con el mismo `docker-compose.yml` de desarrollo y CI: `frontend`, `api`, `postgres`, `redis` y `rabbitmq`, más Caddy como proxy inverso.
- Documentación técnica (proveedor, componentes, diagrama, configuración sin secretos y procedimiento): [despliegue-produccion.md](../02-arquitectura-software/despliegue-produccion.md).
- Webhook de Mercado Pago configurado en modo prueba hacia `https://rutaandina.westus2.cloudapp.azure.com/api/v1/payments/mercadopago/webhook` (evento Order, firma HMAC verificada).
- Puertos de PostgreSQL, Redis, RabbitMQ, API y frontend enlazados solo a `127.0.0.1` en la VM; Azure solo expone 22, 80 y 443.

### Capturas (30/11/2026)

| # | Evidencia | Captura |
|---|---|---|
| 01 | Los 5 servicios healthy en la VM (`docker compose ps`) | [sprint3-01-docker-compose-ps.png](capturas/sprint3-01-docker-compose-ps.png) |
| 02 | URL pública con conexión segura (HTTPS) y su certificado | [sprint3-02-https.png](capturas/sprint3-02-https.png), [sprint3-02b-https-certificado.png](capturas/sprint3-02b-https-certificado.png) |
| 03 | Compra online aprobada con Mercado Pago (tarjeta de prueba APRO, S/ 80.00, 2 asientos) y pasajes con QR | [sprint3-03-compra-aprobada.png](capturas/sprint3-03-compra-aprobada.png), [sprint3-03b-pasajes-pdf.png](capturas/sprint3-03b-pasajes-pdf.png) |
| 04 | Mis viajes con la compra confirmada | [sprint3-04-mis-viajes.png](capturas/sprint3-04-mis-viajes.png) |
| 05 | Mensaje de WhatsApp `pasaje_confirmado` | Plantilla aprobada por Meta el 01/12; el mensaje se muestra en el video de la entrega final. |
