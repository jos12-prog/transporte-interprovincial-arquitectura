-- Prueba de escalabilidad de la base de datos con volumen alto.
-- Copia los viajes y asientos de la semilla 200 veces (200 días hacia adelante)
-- en un esquema temporal "volumen_prueba", mide la búsqueda y el conteo de
-- asientos con EXPLAIN ANALYZE sin índices y con los índices de producción,
-- y al final borra el esquema. No modifica las tablas reales.
--
-- Uso (PowerShell, raíz del repo, con docker compose levantado):
--   docker compose cp scripts/db/volumen-explain.sql postgres:/tmp/volumen-explain.sql
--   docker compose exec postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -f /tmp/volumen-explain.sql'

\set ON_ERROR_STOP on
\pset pager off
\set copias 200

DROP SCHEMA IF EXISTS volumen_prueba CASCADE;
CREATE SCHEMA volumen_prueba;

-- Misma estructura que las tablas reales, sin índices (se crean después).
CREATE TABLE volumen_prueba.trips (LIKE transport_scheduling.trips INCLUDING DEFAULTS);
CREATE TABLE volumen_prueba.trip_seats (LIKE reservations.trip_seats INCLUDING DEFAULTS);

CREATE TEMP TABLE mapa AS
SELECT t.id AS old_id, g AS dias, gen_random_uuid() AS new_id
FROM transport_scheduling.trips t, generate_series(0, :copias - 1) g;

INSERT INTO volumen_prueba.trips
SELECT (jsonb_populate_record(NULL::volumen_prueba.trips,
        to_jsonb(t) || jsonb_build_object(
            'id', m.new_id,
            'departure_at_utc', t.departure_at_utc + make_interval(days => m.dias),
            'arrival_at_utc', t.arrival_at_utc + make_interval(days => m.dias)))).*
FROM transport_scheduling.trips t
JOIN mapa m ON m.old_id = t.id;

INSERT INTO volumen_prueba.trip_seats
SELECT (jsonb_populate_record(NULL::volumen_prueba.trip_seats,
        to_jsonb(s) || jsonb_build_object('id', gen_random_uuid(), 'trip_id', m.new_id))).*
FROM reservations.trip_seats s
JOIN mapa m ON m.old_id = s.trip_id;

\echo
\echo '=== Volumen generado ==='
SELECT (SELECT count(*) FROM transport_scheduling.routes) AS rutas,
       (SELECT count(*) FROM volumen_prueba.trips) AS viajes,
       (SELECT count(*) FROM volumen_prueba.trip_seats) AS asientos,
       pg_size_pretty(pg_total_relation_size('volumen_prueba.trips')
                      + pg_total_relation_size('volumen_prueba.trip_seats')) AS tamano_datos;

-- Fecha y viaje de referencia: Ayacucho -> Huanta, unos 100 días adelante.
SELECT ((t.departure_at_utc AT TIME ZONE 'America/Lima')::date)::text AS fecha,
       t.id AS viaje
FROM volumen_prueba.trips t
JOIN transport_scheduling.routes r ON r.id = t.route_id
JOIN mapa m ON m.new_id = t.id
WHERE r.origin_city ILIKE 'Ayacucho' AND r.destination_city ILIKE 'Huanta' AND m.dias = 100
ORDER BY t.departure_at_utc
LIMIT 1 \gset
\echo 'Fecha de búsqueda:' :fecha

ANALYZE volumen_prueba.trips;
ANALYZE volumen_prueba.trip_seats;

\echo
\echo '=== FASE 1: SIN ÍNDICES — búsqueda de viajes ==='
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT t.id, t.departure_at_utc, t.price, vm.name
FROM volumen_prueba.trips t
JOIN transport_scheduling.routes r ON r.id = t.route_id
JOIN transport_scheduling.vehicles v ON v.id = t.vehicle_id
JOIN transport_scheduling.vehicle_models vm ON vm.id = v.vehicle_model_id
WHERE r.origin_city ILIKE 'Ayacucho' AND r.destination_city ILIKE 'Huanta'
  AND t.status = 'Scheduled' AND r.is_active AND v.is_active AND vm.is_active
  AND t.departure_at_utc >= (:'fecha'::date)::timestamp AT TIME ZONE 'America/Lima'
  AND t.departure_at_utc <  (:'fecha'::date + 1)::timestamp AT TIME ZONE 'America/Lima'
ORDER BY t.departure_at_utc;

\echo '=== FASE 1: SIN ÍNDICES — asientos libres de un viaje ==='
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT trip_id, count(*) FROM volumen_prueba.trip_seats
WHERE trip_id = :'viaje' AND status = 'Available'
GROUP BY trip_id;

-- Los mismos índices B-Tree que crean las migraciones en producción.
CREATE INDEX ON volumen_prueba.trips (route_id, departure_at_utc);
CREATE INDEX ON volumen_prueba.trip_seats (trip_id, status);
ANALYZE volumen_prueba.trips;
ANALYZE volumen_prueba.trip_seats;

\echo
\echo '=== FASE 2: CON ÍNDICES — búsqueda de viajes ==='
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT t.id, t.departure_at_utc, t.price, vm.name
FROM volumen_prueba.trips t
JOIN transport_scheduling.routes r ON r.id = t.route_id
JOIN transport_scheduling.vehicles v ON v.id = t.vehicle_id
JOIN transport_scheduling.vehicle_models vm ON vm.id = v.vehicle_model_id
WHERE r.origin_city ILIKE 'Ayacucho' AND r.destination_city ILIKE 'Huanta'
  AND t.status = 'Scheduled' AND r.is_active AND v.is_active AND vm.is_active
  AND t.departure_at_utc >= (:'fecha'::date)::timestamp AT TIME ZONE 'America/Lima'
  AND t.departure_at_utc <  (:'fecha'::date + 1)::timestamp AT TIME ZONE 'America/Lima'
ORDER BY t.departure_at_utc;

\echo '=== FASE 2: CON ÍNDICES — asientos libres de un viaje ==='
EXPLAIN (ANALYZE, BUFFERS, COSTS OFF)
SELECT trip_id, count(*) FROM volumen_prueba.trip_seats
WHERE trip_id = :'viaje' AND status = 'Available'
GROUP BY trip_id;

DROP SCHEMA volumen_prueba CASCADE;
\echo
\echo 'Esquema volumen_prueba eliminado. Las tablas reales no se modificaron.'
