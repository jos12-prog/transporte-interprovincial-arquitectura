# Escalabilidad de la base de datos

Este documento muestra cómo la base de datos de RutaAndina soporta más datos y más tráfico: una prueba con volumen alto, las técnicas que ya están implementadas y el camino de crecimiento. Complementa [bd-y-cache.md](bd-y-cache.md), que tiene la medición de noviembre con el volumen pequeño de la semilla.

## 1. Prueba con volumen alto (14/12/2026)

**Por qué.** La semilla de desarrollo tiene muy pocos viajes. Con ese volumen PostgreSQL lee las tablas completas en menos de 1 ms y los índices no se notan (en la medición del 22/11 el plan de búsqueda ni siquiera usó el índice). Para ver el efecto real hacía falta un volumen parecido al de varios meses de operación.

**Cómo.** El script [`scripts/db/volumen-explain.sql`](../../scripts/db/volumen-explain.sql) copia los viajes y asientos de la semilla 200 veces, un día más adelante en cada copia, dentro de un esquema temporal `volumen_prueba`. Mide con `EXPLAIN (ANALYZE, BUFFERS)` la búsqueda de viajes y el conteo de asientos libres, primero sin índices y luego con los mismos índices B-Tree que crean las migraciones. Al final borra el esquema; las tablas reales no se modifican.

| Volumen generado | Valor |
|---|---:|
| Rutas (reales) | 60 |
| Viajes | 141.400 |
| Asientos (`trip_seats`) | 1.773.600 |
| Tamaño de los datos | 240 MB |

Equivale a unos 700 viajes diarios durante 200 días. Búsqueda medida: Ayacucho → Huanta del 06/03/2027 (120 salidas ese día).

| Consulta | Sin índices | Con índices | Mejora |
|---|---|---|---:|
| Búsqueda de viajes (ruta + fecha) | `Parallel Seq Scan` en `trips`: revisa toda la tabla y descarta 140.718 filas; 3.871 bloques leídos; **19,61 ms** | `Bitmap Index Scan` en `(route_id, departure_at_utc)`: va directo a las 120 salidas del día; 341 bloques; **0,36 ms** | **55× más rápida**, 11× menos lecturas |
| Asientos libres de un viaje | `Parallel Seq Scan` en `trip_seats`: descarta 1.773.597 filas; 27.287 bloques (14.573 desde disco); **79,67 ms** | `Bitmap Index Scan` en `(trip_id, status)`: lee solo los 4 asientos libres; 4 bloques; **0,037 ms** | **2.150× más rápida** |

Entorno: PostgreSQL 16 en Docker Compose, laptop de desarrollo con Windows.

**Lectura del resultado.** Sin índices, el tiempo crece con el tamaño de la tabla: con el doble de viajes, la búsqueda tardaría el doble. Con índices, el tiempo depende solo de cuántas filas devuelve la consulta (las salidas de ese día o los asientos de ese viaje), no del total acumulado. Por eso la búsqueda y el conteo de asientos se mantienen por debajo de 1 ms aunque la base siga creciendo.

Para repetirla (PowerShell, raíz del repositorio, con `docker compose up -d`):

```powershell
docker compose cp scripts/db/volumen-explain.sql postgres:/tmp/volumen-explain.sql
docker compose exec postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -f /tmp/volumen-explain.sql'
```

## 2. Técnicas implementadas

| Técnica | Qué resuelve | Dónde está |
|---|---|---|
| Índices B-Tree compuestos | Búsqueda y conteo de asientos sin recorrer tablas completas (sección 1) | Migraciones de `TransportScheduling` y `Reservations` |
| Caché Redis (cache-aside) | El **99,86 %** de las búsquedas se responde desde Redis y no llega a PostgreSQL (k6, 200 VUs) | [bd-y-cache.md](bd-y-cache.md), `RedisTripSearchCache` |
| Pool de conexiones por réplica | Cada réplica de la API usa hasta 40 conexiones (`API_DB_POOL_SIZE`); 3 réplicas suman 120, por debajo del límite `max_connections=200` de PostgreSQL | `docker-compose.yml`, `.env.example` |
| Bloqueo de filas (`SELECT … FOR UPDATE`) | Dos usuarios no pueden retener ni vender el mismo asiento: 50 intentos simultáneos dieron 1 éxito y 49 respuestas 409 | `EfReservationRepository`, [concurrencia-eq02.md](concurrencia-eq02.md) |
| `FOR UPDATE SKIP LOCKED` | Varios procesos pueden liberar retenciones vencidas a la vez sin bloquearse ni liberar dos veces la misma | `EfReservationRepository` (vencimiento de holds) |
| Bloqueos consultivos (`pg_advisory_lock`) | Con 3 réplicas arrancando a la vez, solo una aplica las migraciones; los cambios de tarifa de una ruta se serializan | `PostgresAdvisoryLock`, `EfTripFareRepricingCoordinator` |
| Esquema por módulo | Cada módulo tiene su propio esquema (`transport_scheduling`, `reservations`, `sales_payments`, `identity_access`…) y no consulta tablas de otro módulo. Un módulo con mucha carga se puede mover a otra base sin reescribir los demás | Monolito modular, NetArchTest |
| Outbox + RabbitMQ | Las notificaciones salen de la transacción de venta; la escritura en la base no espera a WhatsApp | Módulos `SalesPayments` y `AuditNotifications` |
| Respaldo antes de cada despliegue | `pg_dump` automático en el CD, guarda los 7 últimos | `scripts/deploy/deploy-vm.sh` |

## 3. Camino de crecimiento

Pasos siguientes si el tráfico o los datos crecen más allá de una sola VM, en el orden en que convendría aplicarlos:

1. **Base administrada** (Azure Database for PostgreSQL): separa la base de la VM de la aplicación y agrega respaldos automáticos y escalado vertical sin tocar el código, porque solo cambia la cadena de conexión.
2. **Réplica de lectura:** la búsqueda y el mapa de asientos son de solo lectura y podrían ir a una réplica; las ventas y retenciones siguen en la principal.
3. **PgBouncer:** si hacen falta más réplicas de la API, un pool central de conexiones evita superar `max_connections`.
4. **Particionar `trips` y `trip_seats` por mes:** los viajes pasados casi no se consultan; con particiones, las consultas del día solo tocan la partición actual y los meses viejos se archivan.
5. **Separar módulos en bases distintas:** posible gracias al esquema por módulo, si uno (por ejemplo, reservas) concentra la carga.
