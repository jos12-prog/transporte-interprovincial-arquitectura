# Tasks

## 1. Rate limiting compartido en Redis

- [x] 1.1 Agregar `RedisRateLimiting.AspNetCore` 1.2.1 a `src/backend/Directory.Packages.props` y referencia CPM al Host; verificar restauración y resolución de la API de ventana fija de esa versión. Si el restore no tiene red, dejar esta tarea pendiente y entregar al usuario `dotnet restore src/backend/TransportPlatform.sln -m:1 -nodeReuse:false`.
- [x] 1.2 Registrar o reutilizar un `IConnectionMultiplexer` singleton con la configuración Redis del proyecto; verificar que Host y limitadores resuelven la misma instancia desde DI.
- [x] 1.3 Reemplazar los tres limitadores en memoria por particiones Redis de ventana fija, claves `ratelimit:<policy>:<ip>`, 20/30/10 permisos por minuto y cola cero; verificar límites y que `OnRejected`, ProblemDetails, 429 y `Retry-After` mantengan el contrato actual.
- [x] 1.4 Manejar una falla Redis del limitador como 503 `application/problem+json` en español, sin fallback local ni detalles internos; verificar con prueba de integración controlando Redis no disponible.
- [x] 1.5 Agregar pruebas Unit para las claves de partición, límites/ventanas y respuesta de rechazo, y pruebas Integration con dos Host separados y un Redis compartido que confirmen que las cuotas son comunes; ejecutar Unit y el filtro Integration correspondiente.

## 2. Migraciones y seed de Development con advisory lock

- [x] 2.1 Envolver migraciones y `DevelopmentDataSeeder` de `DevelopmentDatabaseMigrator` con `pg_advisory_lock` de sesión y desbloqueo en `finally`; verificar que la conexión permanece abierta durante todo el bloque y se libera ante éxito, error y cancelación.
- [x] 2.2 Agregar prueba Integration que inicia dos migradores concurrentemente contra la misma base nueva y verifica una inicialización serializada, seed idempotente y liberación del lock tras una excepción.

## 3. Compose, gateway y configuración de conexiones

- [x] 3.1 Acotar el pool Npgsql con `API_DB_POOL_SIZE` (default 40), configurar PostgreSQL `max_connections=200` y agregar variables/comentarios a `.env.example`; verificar el connection string efectivo y el máximo de 120 conexiones de pool para tres réplicas.
- [x] 3.2 Cambiar API a servicio escalable sin `container_name` ni `ports`, con `expose`, `deploy.replicas: ${API_REPLICAS:-3}` y healthcheck conservado; verificar `docker compose config` con una y tres réplicas.
- [x] 3.3 Crear `deploy/nginx/gateway.conf` y servicio `nginx:1.27-alpine` con resolución DNS dinámica, `least_conn`, zona, keepalive, healthcheck, límites y reintentos seguros; validar la configuración Nginx dentro de la imagen y `GET /health` a través del gateway.
- [x] 3.4 Actualizar `src/frontend/nginx.conf` para enviar `/api/` al gateway y conservar `X-Forwarded-Proto` recibido (usar `$scheme` solo si no existe); hacer que frontend dependa del gateway saludable y verificar el flujo frontend→gateway→API.
- [x] 3.5 Añadir `API_REPLICAS`, `API_DB_POOL_SIZE`, `FORWARDED_LIMIT` y `EXPOSE_INSTANCE_ID` a `.env.example` con defaults y comentarios; verificar interpolación Compose sin requerir secretos nuevos.
- [x] 3.6 Agregar `tests/performance/results/` a `.gitignore`; verificar que un archivo de resumen de prueba bajo esa ruta queda ignorado y que no se ignoran otras evidencias versionadas.

## 4. Forwarded headers e identificación de instancia

- [x] 4.1 Leer `FORWARDED_LIMIT` configurable (fallback 1; Compose default 3), preservar redes/proxies confiables y mantener `UseForwardedHeaders` antes de `UseRateLimiter`; verificar inicio con valores válidos y rechazo claro de configuración inválida.
- [x] 4.2 En el gateway, conservar el `X-Forwarded-Proto` existente o usar `$scheme` si falta, añadir `X-Forwarded-For` y `X-Upstream-Addr`; actualizar Nginx frontend para preservar también el protocolo reenviado; verificar cada cabecera con solicitudes vía Compose.
- [x] 4.3 Agregar `X-Instance: Environment.MachineName` solo cuando `EXPOSE_INSTANCE_ID=true`; pruebas Unit/Integration verifican presencia habilitada y ausencia sin configuración.
- [x] 4.4 Adaptar `TravelAssistantForwardedHeadersTests` usando el `IStartupFilter` existente: IP reenviadas distintas mantienen cuotas independientes desde proxy confiable y la IP falsificada de emisor no confiable se ignora; verificar con Integration y Redis Testcontainers.

## 5. CI con tres réplicas y limpieza de cuotas

- [x] 5.1 Configurar el job API de `.github/workflows/ci.yml` con `API_REPLICAS=3`; verificar que el workflow aplica el valor al Compose del job.
- [x] 5.2 Reemplazar cada reinicio API usado para limpiar rate limits por borrado exclusivo de claves Redis `ratelimit:*`, conservar la espera de `/health` y no borrar claves de caché u otros datos; revisar todos los pasos Restart API before.
- [x] 5.3 Revisar `.github/workflows/e2e.yml` y cambiarlo solo si la topología nueva afecta sus URLs o healthchecks; validar sintaxis YAML de ambos workflows y ejecutar CI en GitHub para confirmar los jobs existentes.

## 6. Carga k6 y benchmark 1 vs 3 réplicas

- [x] 6.1 Crear `tests/performance/replicas-search.js`: 200 VUs constantes por 60 s, búsqueda Ayacucho→Huanta para mañana en hora de Lima, destino configurable, métricas por `X-Instance` y thresholds p95 ≤ 2000 ms, errores HTTP < 1 % y checks > 99 %; validar sintaxis de k6 y salida de contadores por instancia.
- [x] 6.2 Crear `scripts/scaling-benchmark.ps1` que ejecuta N=1 y N=3 secuencialmente con `docker compose up -d --build --scale api=N`, espera `/health`, exporta `tests/performance/results/replicas-N.json` y resume req/s, p95, porcentaje de errores y solicitudes por réplica; revisar manejo de errores y confirmar que no llama `down -v` ni elimina volúmenes.
- [x] 6.3 Ejecutar el benchmark k6 con una y tres réplicas en Docker, conservar ambos JSON ignorados por Git y revisar que las instancias medidas coinciden con la distribución observada por el gateway.

## 7. Verificación integral del usuario

- [x] 7.1 Tras las verificaciones por grupo, ejecutar y registrar build, Unit, Architecture, Integration completa, Jest API, Newman, `openspec validate --all --strict`, carga k6 y E2E con tres réplicas; no marcar esta tarea hasta recibir resultados exitosos del usuario para los comandos que requieren Docker o CI.
