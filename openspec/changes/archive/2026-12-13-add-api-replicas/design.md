# Design

## Context

Ver `proposal.md` para el motivo y `specs/horizontal-scaling/spec.md` para los resultados observables. El Host ya llama `UseForwardedHeaders` antes de `UseRateLimiter`, pero el `ForwardLimit` está fijo en 1 y las tres políticas usan `RateLimitPartition` local. `DevelopmentDatabaseMigrator` aplica los seis esquemas y el seed sin coordinación. Redis se registra actualmente para caché mediante `AddStackExchangeRedisCache`; no hay `IConnectionMultiplexer` registrado. Compose publica directamente una sola API, y el Nginx del frontend reenvía `/api` a `api:8080`.

## Goals / Non-Goals

**Goals:** hacer que la topología Compose escale de una a tres instancias de API, mantener rate limits por IP consistentes entre procesos, evitar migraciones/seed concurrentes en Development y dejar una medición comparable para la búsqueda pública.

**Non-Goals:** modificar reglas de negocio, contratos de búsqueda o checkout, escalar PostgreSQL/Redis/RabbitMQ horizontalmente, añadir réplica de lectura, tocar documentación de `docs/` o cambiar los escenarios k6 existentes.

## Decisions

1. **Gateway Nginx dedicado con descubrimiento de DNS de Compose.** Añadir `deploy/nginx/gateway.conf` al servicio `nginx:1.27-alpine`, `resolver 127.0.0.11 valid=10s ipv6=off`, `zone api_backend 64k`, upstream `server api:8080 resolve`, `least_conn` y `keepalive 32`. API tendrá `expose: ["8080"]`, sin `ports` ni `container_name`, y `deploy.replicas: ${API_REPLICAS:-3}`. Gateway publicará `${API_PORT:-8080}:8080`; frontend enviará `/api/` a `http://gateway:8080` y esperará su healthcheck. La ruta dinámica evita fijar una sola IP del servicio cuando Compose recrea réplicas.

2. **Reintentos del proxy solo para métodos idempotentes.** Configurar `proxy_next_upstream error timeout http_502 http_503` y `proxy_next_upstream_tries 2`, sin `non_idempotent`; Nginx no reintentará POST después de enviar la petición. Usar timeouts acotados y `client_max_body_size 1m`. El gateway añade `X-Forwarded-For: $proxy_add_x_forwarded_for`; `X-Forwarded-Proto` conserva `$http_x_forwarded_proto` si existe y usa `$scheme` si no. `X-Upstream-Addr` quedará activo siempre: solo revela IP internas de la red Docker y permite revisar el balanceo sin un include generado por entorno.

3. **Rate limiting con backplane Redis y claves explícitas.** Agregar `RedisRateLimiting.AspNetCore` versión 1.2.1 en `src/backend/Directory.Packages.props` y su referencia en Host. Registrar un singleton `IConnectionMultiplexer` con la configuración actual de Redis; reutilizarlo si ya existe en DI. Construir la partición de cada política con clave `ratelimit:<policy>:<client-ip>` y ventana fija, límites 20/30/10 por 60 segundos y `QueueLimit=0`. Reusar el multiplexer en cada fábrica del limitador. Se usará la API concreta de ventana fija expuesta por el paquete 1.2.1 (partición `RedisRateLimitPartition`/configuración Redis equivalente); no habrá fallback a un limitador local. La documentación y ejemplos publicados confirman el backplane .NET 8 y la estrategia Redis de ventana fija: [NuGet 1.2.1](https://www.nuget.org/packages/redisratelimiting.aspnetcore) y [documentación de particiones](https://github.com/cristipufu/aspnetcore-redis-rate-limiting/wiki/Custom-Rate-Limiting-Policies).

4. **Errores de Redis del limitador fallan cerrados.** El 429 y `OnRejected` siguen intactos para una denegación de cuota. Una excepción Redis al evaluar una política se traduce, en un middleware envolvente de `UseRateLimiter`, a HTTP 503 `application/problem+json` en español, sin detalles internos. No se captura como error Redis una excepción de otra parte del pipeline ni se cuenta como 429. Las claves tienen expiración del algoritmo de ventana y comparten espacio Redis con prefijo exclusivo `ratelimit:`.

5. **Forwarded headers limitados por confianza y profundidad configurable.** Conservar `KnownNetworks`/`KnownProxies` de `FORWARDED_TRUSTED_NETWORKS` y hacer `ForwardLimit = int` desde `FORWARDED_LIMIT` (fallback 1). Compose pasa `${FORWARDED_LIMIT:-3}` por la cadena Caddy → Nginx frontend → gateway; la confianza se mantiene en la subred Compose configurada y su gateway, sin confiar ciegamente en cualquier remitente. `UseForwardedHeaders` se mantiene antes de `UseRateLimiter`. Las pruebas de TestServer reutilizan el `IStartupFilter` existente para establecer `RemoteIpAddress`, que en TestServer llega nulo.

6. **Migración y seed protegidos por advisory lock de sesión.** En Development, abrir la conexión PostgreSQL del scope una sola vez, adquirir `pg_advisory_lock` con una clave bigint constante y ejecutar las migraciones y `DevelopmentDataSeeder` mientras esa sesión conserva el lock. Liberarlo en `finally` con `pg_advisory_unlock` y cerrar la conexión, aun ante fallo o cancelación. El lock será de sesión, no de transacción, porque EF ejecuta migraciones con transacciones propias. Los demás procesos esperan el lock y luego vuelven a consultar el estado de sus migraciones/seed idempotente.

7. **Pool calculado por réplica.** Añadir `API_DB_POOL_SIZE` con default 40 a `.env.example` y al connection string del API (`Maximum Pool Size`). Configurar PostgreSQL con `max_connections=200`. Tres réplicas quedan limitadas a 120 conexiones de pool, con margen para administración, health y otras herramientas. Compose mantiene volumen existente; ni benchmark ni instrucciones de uso borrarán o recrearán volúmenes.

8. **ID de instancia optativo.** Middleware Host añade `X-Instance: Environment.MachineName` cuando `EXPOSE_INSTANCE_ID=true`; sin la variable no se añade. Compose activa la opción por defecto. No se incluirá ID en logs ni en payloads de dominio.

9. **CI con estado compartido limpiado de forma acotada.** El job API fija `API_REPLICAS=3`. Cada paso que hoy reinicia API para restablecer límites se sustituye por un borrado de las claves del limitador usando el patrón `rl:*{ratelimit:*` (RedisRateLimiting 1.2.1 guarda cada partición como `rl:fw:{ratelimit:<policy>:<ip>}` y `rl:fw:{ratelimit:<policy>:<ip>}:exp`) con `redis-cli --scan` y `DEL`, seguido de la espera de `/health`; no reinicia la API ni limpia otras claves Redis. Revisar `e2e.yml` y cambiarlo solo si la nueva topología impide sus healthchecks o rutas.

10. **Benchmark equivalente para N=1 y N=3.** `replicas-search.js` usa búsqueda pública Ayacucho → Huanta para mañana, calculando fecha según UTC-5 fijo o `SEARCH_DESTINATION`, 200 VUs constantes durante 60 s y `X-Instance` para contar solicitudes por réplica. Los thresholds registran `p(95) <= 2000 ms`, `http_req_failed < 1%` y `checks > 99%`. `scaling-benchmark.ps1` ejecuta secuencialmente `docker compose up -d --build --scale api=N` para N=1 y N=3, espera gateway `/health`, exporta `replicas-N.json` y muestra req/s, p95, error y solicitudes por instancia. Resultados en `tests/performance/results/`, incluido en `.gitignore`; no toca ni reemplaza resultados del usuario fuera de esa ruta ni ejecuta `down -v`.

## Risks / Trade-offs

- **[Dependencia externa nueva]** Restore puede requerir acceso a NuGet y la API concreta puede variar. → Fijar 1.2.1 en CPM; revisar su API compilable, no sustituirla por un paquete/version no solicitado; si restore falla por red, dejar la tarea bloqueada y dar el comando exacto al usuario.
- **[Redis intermitente afecta endpoints limitados]** El modo fail-closed reduce disponibilidad mientras Redis cae. → Responder 503 temporal y conservar `/health` como señal de Redis no saludable; nunca degradar silenciosamente el control por IP.
- **[Arranque bloqueado esperando PostgreSQL]** Un advisory lock queda ocupado mientras migran/siembran. → Mantener el bloque pequeño, cancelable y liberar en `finally`; registrar errores sin secretos.
- **[ForwardLimit incorrecto]** Un número menor puede ocultar la IP real y uno mayor puede aceptar saltos no esperados. → Mantener una red confiable explícita, default seguro 1 y probar cadena de 3 saltos con un emisor no confiable.
- **[Variabilidad del benchmark]** Volumen de seed, caché caliente y recursos de Docker alteran la comparación. → Mismo perfil 200 VUs × 60 s, mismo destino/fecha, resúmenes separados y reporte de la distribución, sin inferir escalado lineal.
- **[Header interno expuesto]** `X-Upstream-Addr` revela direcciones privadas Docker. → Limitar el valor a la dirección interna del upstream; no incluye hostnames externos, tokens ni información del cliente.

## Migration Plan

1. Restaurar la dependencia fijada y construir antes de reemplazar limitadores. Si la red impide restore, detener esa parte y entregar al usuario `dotnet restore src/backend/TransportPlatform.sln -m:1 -nodeReuse:false`.
2. Desplegar Redis, PostgreSQL, API y gateway con Compose; verificar health del gateway y API antes de enviar tráfico.
3. En Development, dejar que una réplica obtenga el advisory lock; las otras esperan la aplicación de migraciones y seed. No borrar ni recrear volúmenes.
4. Activar progresivamente `API_REPLICAS=1` y `3`; observar `X-Instance`, `/health`, tasas de 429/503 y pool de PostgreSQL.
5. Para rollback, volver a una réplica con gateway conservado. Si se revierte el binario a antes del paquete, restaurar las políticas locales según la revisión anterior; las claves `ratelimit:*` pueden expirar por sí solas y no requieren limpiar toda la caché.

