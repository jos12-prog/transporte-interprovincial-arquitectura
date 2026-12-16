# Evaluación de atributos de calidad — RutaAndina 
Este documento resume cómo se evaluaron los atributos de calidad definidos en el Sprint 1 (`docs/01-analisis-de-sistema/08-escenarios-atributos-calidad.md`, escenarios EQ-01 a EQ-10) y qué se obtuvo. Todas las cifras son de ejecuciones reales en local (Windows + Docker Compose) del **2026-11-26**, salvo EQ-02, medido el 2026-11-22. Son mediciones de esta máquina, no garantías para otro hardware.

## 1. Atributos que evaluamos

| Atributo | Escenario | Qué evaluaremos | Métrica | Herramienta |
|---|---|---|---|---|
| Rendimiento | EQ-01 | Tiempo de respuesta de la búsqueda de viajes con 200 usuarios concurrentes | p95 y % de errores HTTP | k6 |
| Capacidad / escalabilidad de carga | EQ-01 (rampa), EQ-09 | Comportamiento al subir progresivamente hasta 2.000 usuarios virtuales | Solicitudes por segundo, p95 y % de errores | k6 |
| Concurrencia | EQ-02 | Varios usuarios reteniendo el mismo asiento a la vez | Retenciones exitosas por asiento (máx. 1) y respuestas 409 | k6 + PostgreSQL |
| Seguridad y aislamiento | EQ-03 | Que un usuario no opere ni vea datos de otra empresa o agencia | % de intentos no autorizados rechazados (401/403) | xUnit + Testcontainers, Postman |
| Disponibilidad | EQ-04 | Que la búsqueda siga funcionando si Redis se cae | % de errores con Redis detenido | k6 (Redis apagado) |
| Reserva temporal | EQ-05 | Retención de 10 min y liberación automática del asiento | Duración del hold y tiempo máximo de liberación | xUnit + Testcontainers |
| Caché | EQ-08 | Que las búsquedas repetidas se atiendan desde Redis | % de respuestas `X-Cache: HIT` | k6 |
| Fiabilidad | — | Respuestas correctas de los endpoints | % de solicitudes y aserciones exitosas | Postman/Newman, k6 |
| Funcionalidad | — | Flujos de la API: búsqueda, asientos, holds, login, administración, catálogo y venta en ventanilla | Casos aprobados y fallidos | Postman/Newman, Jest API |
| Seguridad básica | — | Rechazo de accesos inválidos y abuso de login | Respuestas 401, 403, 404, 409 y 429 esperadas | Postman/Newman |
| Mantenibilidad | — | Organización por capas y cobertura de pruebas | Reglas de arquitectura; cobertura de líneas, ramas, funciones | NetArchTest, xUnit + coverlet, Jest |
| Pagos, notificaciones, auditoría | EQ-06, EQ-07, EQ-10 | Consistencia de pagos, envío asíncrono y trazabilidad | Ver Sprint 1 | Sprint 3 (el pago presencial en ventanilla ya está en el Sprint 2) |

## 2. Criterios de aceptación

Los objetivos vienen de los escenarios del Sprint 1. Donde la referencia del curso es más exigente, se registra también.

| Métrica | Objetivo | Origen |
|---|---|---|
| p95 de la búsqueda con 200 VUs | ≤ 2 s (referencia del curso: < 500 ms) | EQ-01 |
| Errores HTTP en la prueba de carga | < 1 % (referencia: ≥ 95 % de solicitudes exitosas y 0 errores 5xx) | EQ-01 |
| Reservas activas por asiento | Máximo 1 en el 100 % de las pruebas | EQ-02 |
| Intentos no autorizados rechazados | 100 % | EQ-03 |
| Búsqueda con Redis caído | Sigue respondiendo sin errores | EQ-04 |
| Duración y liberación del hold | 10 min; liberación ≤ 30 s después de vencer | EQ-05 |
| HIT de caché en búsquedas repetidas | ≥ 80 % | EQ-08 |
| Casos funcionales de API (Postman) | 100 % aprobados | Curso |
| Cobertura de líneas | ≥ 80 % | Curso |

## 3. Herramientas

- **k6** (`tests/performance/`): `search-load.js` corre 45 s con 200 VUs (tramo de aceptación con umbrales) y luego sube hasta 2.000 VUs (tramo exploratorio). `seat-hold-concurrency.js` lanza 50 VUs contra el mismo asiento. Se exporta el resumen JSON y un reporte HTML con gráficos (`K6_WEB_DASHBOARD`).
- **Postman / Newman** (`tests/postman/`): 70 solicitudes y 104 aserciones (2026-11-28) con aserciones de estado, cuerpo y cabeceras, incluidos los casos de error.
- **Jest**: pruebas del frontend (React Testing Library) y pruebas de caja negra contra la API real (`tests/api/`).
- **xUnit + Testcontainers** (`tests/Unit`, `tests/Integration`): reglas de negocio y pruebas contra PostgreSQL y Redis reales en contenedores. **NetArchTest** (`tests/Architecture`) comprueba las capas.
- **GitHub Actions** (`.github/workflows/ci.yml`): ejecuta backend, frontend, API con Newman y k6, y `openspec validate` en cada push.

## 4. Resultados: objetivo frente a lo obtenido

| Escenario / métrica | Objetivo | Obtenido | Estado | Evidencia |
|---|---|---|---|---|
| **EQ-01** p95 con 200 VUs (Redis activo) | ≤ 2 s | **103,49 ms**; 149.502 solicitudes | ✅ Cumple (también < 500 ms) | [14a](capturas/14a-k6-umbrales-redis-activado.png), [JSON](search-load-redis-enabled-2026-11-26.json), [HTML](k6-busqueda-redis-activado.html) |
| **EQ-01** errores HTTP con 200 VUs | < 1 % | **0 %** | ✅ Cumple | [14a](capturas/14a-k6-umbrales-redis-activado.png) |
| **Capacidad** rampa hasta 2.000 VUs (Redis activo) | Sin umbral (exploratorio) | **764.317** solicitudes, **5.271 req/s**, p95 **337 ms**, **0 %** de errores | ✅ Sin errores; p95 < 500 ms | [13](capturas/13-k6-dashboard-redis-activado.png), [14b](capturas/14b-k6-resultados-redis-activado.png) |
| **Capacidad** 2.000 VUs sostenidos 2 min, 3 réplicas (15/12) | p95 < 500 ms, < 1 % errores | **168.189** solicitudes, **723,36 req/s**, p95 **13,14 ms**, **0 %** de errores (pausa de 1 a 3 s entre búsquedas) | ✅ Cumple | [final-08](capturas/final-08-k6-carga-2000-usuarios.png), [HTML](k6-carga-2000-usuarios.html), `tests/performance/carga-2000-usuarios.js` |
| **EQ-08** HIT de caché (200 VUs) | ≥ 80 % | **99,86 %** (149.302 de 149.502) | ✅ Cumple | [14a](capturas/14a-k6-umbrales-redis-activado.png), [bd-y-cache.md](bd-y-cache.md) |
| **EQ-04** búsqueda con Redis detenido, 200 VUs | Sigue respondiendo | p95 **157,57 ms**, **0 %** de errores, 100 % MISS (va a PostgreSQL) | ✅ Cumple | [15a](capturas/15a-k6-umbrales-redis-desactivado.png), [JSON](search-load-redis-disabled-2026-11-26.json), [HTML](k6-busqueda-redis-desactivado.html) |
| **EQ-04** Redis detenido, rampa hasta 2.000 VUs | Sin umbral | 230.050 solicitudes, **1.586 req/s**, p95 **1,28 s**, **0 %** de errores | ⚠️ Sin errores, pero p95 > 500 ms | [15b](capturas/15b-k6-resultados-redis-desactivado.png) |
| **EQ-04** disponibilidad mensual 99,5 % | 99,5 % | Desplegado desde el 30/11 con reinicio automático de contenedores, 3 réplicas y rollback automático en el CD; sin monitoreo externo de uptime | ⏳ Parcial: falta medir con un monitor externo | [despliegue-produccion.md](../02-arquitectura-software/despliegue-produccion.md) |
| **EQ-02** mismo asiento, 50 VUs simultáneos | Máx. 1 reserva activa | **1** HTTP 200 y **49** HTTP 409; 0 respuestas inesperadas; 51/51 checks. Venta en ventanilla (2026-11-28): dos ventas paralelas del mismo asiento → una sola confirmada; asiento retenido o vendido → 409 (Integration 20/20) | ✅ Cumple | [concurrencia-eq02.md](concurrencia-eq02.md), [JSON](concurrencia-eq02-summary.json) |
| **EQ-03** aislamiento entre empresas y agencias | 100 % rechazados | 100 % de los casos probados rechazados; en ventanilla (2026-11-28): sin token → 401, `super_admin` o agencia ajena → 403, venta o PDF de otro agente → 404 | ✅ Cumple en los casos probados | `CounterSalesApiAuthorizationTests` ([16](capturas/16-integration-counter-sales.png), [17](capturas/17-jest-api-counter-sales.png)), `AgencyAdminCanScheduleWithFareAndCancelWhileAgentIsForbidden`, `SaveRouteRejectsUnauthorizedAgencyScope`, `CatalogQueriesValidateScopeBeforeReturningCompanyAndAgencyData`; [03b](capturas/03b-pruebas-backend.png) |
| **EQ-05** hold de 10 min y liberación automática | 10 min; ≤ 30 s | Hold de **10 min**; el worker revisa cada **10 s**; liberación verificada, también con dos workers a la vez | ✅ Cumple | `ReservationCreatesHeldSeatsAndExpiresTenMinutesAfterCreation`, `ExpirationWorkerReleasesExpiredSeat`, `ConcurrentExpirationWorkersExpireAndReleaseEachHoldOnce` |
| **EQ-09** duplicar instancias del backend | Mantener EQ-01 | 200 VUs, 60 s, 1 CPU por réplica (13/12): **1 réplica** 237,71 req/s y p95 1.281,95 ms; **3 réplicas** 2.479,47 req/s y p95 **140,11 ms**; 0 % de errores en ambos; reparto 33,7 / 33,7 / 32,2 % | ✅ Cumple | [entrega-final.md](entrega-final.md#3-escalabilidad-horizontal-réplicas-balanceador-y-k6) |
| **Fiabilidad / funcionalidad** Postman | 100 % aprobados | **70/70** solicitudes, **104/104** aserciones, 0 fallas (2026-11-28); medición anterior 58/92 | ✅ Cumple | [18](capturas/18-newman-counter-sales.png), [JSON](postman-counter-sales.json), [01](capturas/01-newman.png) |
| **Seguridad básica** casos de error | Respuesta esperada | 401 sin sesión y con login incorrecto, 409 por vehículo ocupado y 429 tras superar el límite de intentos por IP | ✅ Cumple | [01](capturas/01-newman.png) |
| **Mantenibilidad** cobertura del backend | ≥ 80 % líneas | **81,3 %** líneas (5.021/6.169), **69,6 %** ramas, medido el 26/11 con 85 unitarias, 2 de arquitectura y 17 de integración. Al 2026-11-28 pasan 121 unitarias, 2 de arquitectura e Integration 20/20 de ventanilla; el CI publica el reporte de cobertura actualizado como artefacto `backend-coverage` | ✅ Líneas; ramas por debajo | [03](capturas/03-cobertura-backend.png), [03b](capturas/03b-pruebas-backend.png) |
| **Mantenibilidad** cobertura del frontend | ≥ 80 % líneas | **83,39 %** líneas (909/1.090), 74,79 % sentencias, 63,65 % ramas, 67,82 % funciones; **80/80** pruebas en 11 suites (2026-11-28). Medición anterior (26/11): 83,11 % líneas con 72/72 | ✅ Líneas; ramas por debajo | [04](capturas/04-cobertura-frontend.png), [04b](capturas/04b-cobertura-frontend-resumen.png) |
| **Integración continua** | Pipeline en verde | CI #24 de `main` en verde; el #21 falló y se corrigió en el #22. En add-counter-sales el #27 falló (variable de Newman y prueba sensible al tiempo) y se corrigió en el #28; `merge: add-counter-sales` en verde | ✅ Cumple | [05](capturas/05-actions.png) |
| **EQ-06** pagos en línea | 100 % consistente, sin confirmaciones duplicadas | Aprobación, rechazo, error, webhook repetido y aprobación tardía con reembolso validados con `FakePaymentGateway` (integración, Jest, Newman); compra real en producción con tarjeta de prueba APRO y webhook firmado | ✅ Cumple | [README.md](README.md#add-online-payment), [entrega-final.md](entrega-final.md) |
| **EQ-07** WhatsApp asíncrono | La venta no depende de WhatsApp; ≥ 99 % procesado con reintentos | Outbox en la misma transacción; `WhatsAppOutboxPipelineTests`: entrega única, RabbitMQ caído → reintento, sin consentimiento → no se envía; reintento exponencial y cola de mensajes muertos. Plantilla `pasaje_confirmado` aprobada y activa en producción | ✅ Cumple | [WhatsAppOutboxPipelineTests](../../tests/Integration/WhatsAppOutboxPipelineTests.cs) |
| **EQ-10** auditoría | 100 % de operaciones críticas auditadas | No hay un registro de auditoría unificado; solo trazabilidad parcial (ventas, pagos, entregas y outbox con fecha y estado) | ❌ No implementado (fuera del alcance entregado) | — |

### Comparación con y sin caché (misma máquina, mismo perfil)

| Métrica | Con Redis | Sin Redis | Mejora con Redis |
|---|---:|---:|---:|
| p95 con 200 VUs | 103,49 ms | 157,57 ms | 1,5× más rápido |
| p95 de toda la prueba (hasta 2.000 VUs) | 337 ms | 1,28 s | 3,8× más rápido |
| Solicitudes por segundo | 5.271 | 1.586 | 3,3× más capacidad |
| Errores HTTP | 0 % | 0 % | — |

## 5. Hallazgo durante la validación

En la primera ejecución del 2026-11-26, k6 marcó **EQ-08 en rojo**: 52 % de HIT con 200 VUs, cuando el 22/11 había dado 99,998 %. La causa estaba en `RedisTripSearchCache`. La "generación" de caché que agregó `add-platform-admin` se leía de Redis en cada búsqueda, así que cada búsqueda hacía dos operaciones en Redis. Con 200 usuarios a la vez bastaba un timeout de 300 ms para abrir el circuit breaker 30 s, y durante ese tiempo todas las búsquedas iban a PostgreSQL.

La corrección guarda la generación en memoria 2 s, y la API vuelve a hacer una sola operación en Redis por búsqueda. Dos pruebas unitarias nuevas la cubren. Al repetir k6 se obtuvo **99,86 % de HIT, p95 de 103 ms y 0 errores hasta 2.000 VUs**. El detalle está en [bd-y-cache.md](bd-y-cache.md#hallazgo-y-corrección).

Además, el circuit breaker evitó errores: aun con la caché desactivada, el tramo de 200 VUs terminó con 0 % de fallos.

## 6. Pendiente

- **EQ-09:** resuelto el 13/12 (1 frente a 3 réplicas, ver la tabla de resultados).
- **EQ-06 y EQ-07:** implementados en el Sprint 3 (Mercado Pago y WhatsApp con Outbox y RabbitMQ); ver [README.md](README.md#add-online-payment).
- **EQ-04:** medir la disponibilidad real con un monitor externo.
- **EQ-10:** registro de auditoría unificado (no implementado en la versión entregada).
- **Cobertura de ramas** (69,6 % en backend y 64 % en frontend): subirla en los módulos de administración.

## 7. Cómo reproducir

Los comandos están en [README.md](README.md) y en `tests/performance/README.md`. Para la carga, antes de la corrida con Redis se recomienda calentar la API con unas búsquedas y esperar 35 s, para que el circuit breaker no arranque abierto.
