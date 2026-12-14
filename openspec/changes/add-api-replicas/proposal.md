# Proposal

## Why

La API y sus políticas por IP actualmente guardan estado en cada proceso, y cada instancia puede intentar ejecutar migraciones y seed al arrancar. Al escalar a varias réplicas detrás de un balanceador, los límites se multiplicarían por instancia y los arranques simultáneos competirían por la base de datos. Este cambio prepara el despliegue horizontal y una comparación reproducible de una frente a tres réplicas conforme EQ-09.

## What Changes

- Ejecutar la API en una o varias réplicas detrás de un gateway Nginx con descubrimiento de las réplicas de Compose; el frontend enviará las llamadas `/api` al gateway.
- Compartir en Redis los límites por IP existentes: login 20/min, webhook de Mercado Pago 30/min y asistente 10/min, conservando respuestas 429, `Retry-After`, prefijos de clave y procesamiento de cabeceras reenviadas desde proxies confiables.
- Serializar migraciones y seed de Development con un advisory lock PostgreSQL liberado incluso si el arranque falla.
- Acotar el pool por réplica y ajustar el límite de conexiones PostgreSQL para que tres instancias respeten la capacidad configurada.
- Añadir identificación opcional de instancia en las respuestas para medir distribución, y configuración documentada por variables de entorno sin secretos.
- Ajustar CI para usar tres réplicas y vaciar únicamente las claves `ratelimit:*` entre suites que requieren una ventana limpia.
- Añadir carga k6 de búsqueda a 200 VUs y un benchmark PowerShell reproducible para comparar una y tres réplicas. Los resultados irán a `tests/performance/results/`, ignorado por Git.

## Capabilities

### New Capabilities
- `horizontal-scaling`: ejecución balanceada de varias réplicas, límites compartidos, inicialización coordinada, configuración de conexiones y evidencia de escalabilidad.

### Modified Capabilities
- Ninguna. El change agrega la capacidad transversal de despliegue y mantiene los contratos funcionales existentes. La búsqueda de HU01/RF01 será el recorrido de referencia para medir EQ-09.

## Impact

- **Áreas/módulos:** Host como infraestructura transversal; Redis y PostgreSQL compartidos; Docker Compose, Nginx del frontend y workflow de CI. No cambia reglas de dominio de MI01–MI07 ni los contratos funcionales de búsqueda, pagos o asistente.
- **Dependencia:** `RedisRateLimiting.AspNetCore` 1.2.1 en `src/backend/Directory.Packages.props`.
- **Trazabilidad:** HU01, RF01 como carga funcional de búsqueda; RC12 y RC15; DA01, DA05, DA06 y DA14; EQ-01 y EQ-09; ADR-01, ADR-09 y ADR-14. Atiende los criterios 8 (escalabilidad del backend) y 9 (capacidad de la base de datos) de la rúbrica.
- **Fuera de alcance:** cambios a `docs/`, `docs/evidencias/` o `AGENTS.md`, capturas, nuevos secretos, cambios a scripts k6 existentes, réplicas de lectura, particionado de base de datos y alterar reglas de negocio o contratos de los endpoints.
