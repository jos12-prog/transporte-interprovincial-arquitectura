# Design

## Context

See `proposal.md` for the motivation and `specs/` for the observable contracts. Hoy `/admin-agencia` carga rutas; `MI03` expone operaciones individuales para rutas, vehículos, tarifas y viajes, y `Fare` no tiene nombre. `Route` no guarda fecha de creación, tiene índices exactos por texto y su migración actual no normaliza claves. `MI06` ya consume contratos públicos de MI03 y MI04 para la búsqueda; `MI05` contiene canales de venta y agregados de operación. El editor de modelos informa un booleano de uso, no un conteo. El frontend ya tiene `format.ts`, páginas de catálogo, páginas de plataforma, `StaffShell`, `AgencyAgentsPage` y `RowActions`; el dashboard de agencia aún no está conectado.

## Goals / Non-Goals

**Goals:**

- Mantener Clean Architecture, la propiedad de datos por módulo y las reglas de `AgencyScope` mientras se agregan lectura de dashboard y programación por lote.
- Conservar registros e historiales durante la consolidación de rutas; evitar nuevos duplicados incluso cuando el registro coincidente está inactivo.
- Hacer que tarifa, vista previa de recurrencias y actualización de precios sean verificables de manera transaccional.
- Reutilizar componentes y funciones de presentación existentes cuando sea posible.

**Non-Goals:**

- Crear un dashboard global de superadministración, reportes exportables, notificaciones nuevas o alertas predictivas.
- Cambiar las políticas de ventas, reservas, pagos, autenticación o cancelación ya especificadas.
- Añadir dependencias para gráficos, formularios o fechas; alterar `docs/`, `docs/evidencias/` o `AGENTS.md`.

## Decisions

### 1. Límites modulares del dashboard

- El endpoint será `GET /api/v1/admin/agencies/{agencyId}/dashboard` y la lectura/composición del dashboard pertenecerá a **MI06 Consultas y Reportes**. El endpoint validará rol de administrador, empresa y agencia por los mecanismos existentes de `AgencyScope`.
- MI06 pedirá a los contratos públicos de MI03 las próximas salidas y sus instantáneas; a MI04, conteos de asientos confirmados y capacidad; y a MI05, agregados de importes y pasajes por canal/fecha. MI05 agregará sus propios datos, sin exponer pasajero, DNI ni pago individual. MI03 no consultará tablas de ventas o reservas.
- La ocupación de este dashboard representa asientos confirmados sobre capacidad; los holds no se cuentan como vendidos. Los agregados cubren hoy, el mes actual y una serie diaria de 14 días. Próximas salidas muestra ocho viajes futuros y alertas operativas las salidas dentro de 48 horas que alcancen 70 %.
- Alternativa descartada: consultar desde el controlador o MI03 directamente `SalesPaymentsDbContext` y `ReservationsDbContext`; violaría la propiedad modular y haría más difícil aislar empresas/agencias.

### 2. Generación y confirmación de horarios recurrentes

- MI03 recibe `fromDate`, `toDate` (`DateOnly`), días de semana, una o más horas locales, `durationMinutes` y `dryRun`. La zona interpretativa es `America/Lima`; se convierten salida y llegada a UTC antes de persistir.
- Un generador puro de aplicación produce las combinaciones en orden cronológico y calcula llegada sumando duración. Rango inclusivo máximo: 62 días; candidatos máximos por solicitud: 300. El cliente puede enviar un rango menor; los accesos rápidos de semana/mes solo rellenan fechas y no cambian la regla.
- `dryRun=true` devuelve candidatos y omisiones con motivo, sin escribir. La confirmación vuelve a validar todo el lote: viajes pasados, ruta/vehículo/modelo inactivos, tarifa aplicable y solape de vehículo. El coordinador del Host usa la transacción compartida MI03/MI04 existente, bloquea el vehículo antes de revisar solapes y crea el viaje junto con su plano de `TripSeat`; los conflictos individuales quedan en `skipped`, sin asientos parciales. El bloqueo también debe ser compartido por la programación individual para evitar carreras entre ambos flujos.
- Tras el commit se invalida una vez el contrato existente de caché de búsqueda. No se cachean el mapa ni la vista previa.
- Alternativa descartada: persistir una plantilla de recurrencia o ejecutar un job posterior; el alcance es una operación inmediata, revisable e idempotentemente acotada.

### 3. Cambios de tarifa y snapshot de viajes

- `Fare` tendrá un nombre opcional para Base y requerido para Special (máximo 60 caracteres). Una migración llena las tarifas especiales previas con un nombre histórico genérico para poder activar la restricción sin perder datos.
- La pantalla presenta una fila por ruta: origen, destino, base y fechas especiales; los especiales se agregan/eliminan dentro del drawer de esa ruta. Guardar una base desde la UI la inicia desde la fecha actual en Lima y cierra la base anterior el día previo. Los rangos especiales mantienen el control de solapamiento existente.
- Cambiar precio o vigencia recalcula el snapshot de `Trip.Price` solo para viajes `Scheduled` futuros de la ruta sin asientos `Confirmed` ni `Held`. La operación bloquea en una transacción los `TripSeat` afectados mediante el coordinador MI03/MI04, vuelve a resolver la tarifa aplicable por fecha (especial antes que base), actualiza los snapshots con resultado válido y la tarifa. Viajes vendidos o con hold no cambian. Si una fecha queda sin tarifa vigente después del cambio, se conserva el snapshot actual de ese viaje; no se crea una tarifa implícita.
- Desactivar una tarifa impide usarla en viajes nuevos; las salidas existentes conservan su snapshot. La invalidación de búsqueda ocurre tras el commit.
- Alternativa descartada: cambiar todos los viajes de la ruta o recalcular durante cada búsqueda, porque rompería el precio ya ofrecido/vendido y haría depender el resultado público de una tarifa mutable.

### 4. Normalización y consolidación segura de rutas

- El dominio normaliza los nombres visibles con espacios recortados/colapsados y capitalización de título preservando acentos. Para comparación calcula claves independientes: descompone Unicode, elimina marcas diacríticas, quita espacios y compara en mayúsculas invariantes. La BD almacena las claves normalizadas con nombres de columna explícitos y aplica un índice único parcial por empresa y claves para filas activas. La aplicación rechaza crear/editar una ruta que coincida con cualquier fila, incluso inactiva; la activación también valida que no produzca otra ruta activa equivalente.
- La migración completa primero la normalización de nombres y claves. Agrupa duplicados por empresa y clave; elige como canónica la ruta con más viajes (todos los estados) y en empate el UUID menor según el orden de PostgreSQL. Reasigna `trips.route_id` a la canónica preservando snapshots y precios; desactiva todas las tarifas de las rutas duplicadas y desactiva sus filas de ruta. No borra rutas, viajes ni tarifas. Finalmente crea el índice único parcial de rutas activas y conserva el índice no único de consulta pública.
- La consolidación DML se diseñará para que ejecutarla más de una vez no cambie el resultado. SQL crudo referenciará los nombres físicos exactos: columnas explícitas en snake_case y columnas EF por convención entre comillas con mayúsculas (por ejemplo, `"Id"`, `"RouteId"`) cuando corresponda.
- Alternativa descartada: borrar duplicados para usar un índice único total; se prioriza la instrucción de conservar datos. Un índice no parcial con duplicados históricos retenidos es imposible, por lo que se limita la unicidad física a rutas activas y la API protege también las inactivas.

### 5. Editor y eliminación de modelos de vehículo

- El DTO administrativo expondrá `vehicleCount`, derivado en una consulta agrupada, para evitar consultas N+1 y explicar el estado de uso. `DELETE /api/v1/admin/vehicle-models/{id}` bloquea el modelo y comprueba asociaciones antes de borrar; devuelve 204 solo con conteo cero y 409 ProblemDetails con conteo si está en uso. La FK de vehículos mantiene `RESTRICT`.
- El frontend reemplaza el editor angosto por un modal de hasta 1100 px: detalles a la izquierda, paleta/plano a la derecha, cuerpo desplazable y pie fijo. El lienzo inicia vacío en 3 × 4, admite plantilla o copia de otro modelo y permite modificar filas/columnas y piso. Empresas, agencias, rutas, vehículos y tarifas se desactivan; viajes se cancelan. El borrado de un duplicado de ruta durante la migración es solo consolidación de datos y no habilita borrado operativo.
- Alternativa descartada: borrar/desasociar automáticamente vehículos o reescribir sus modelos; conservaría datos de forma ambigua y violaría la inmutabilidad del plano en uso.

### 6. Componentes y presentación del personal

- Se extraerá `SidePanel` desde el patrón de drawer ya presente en `AgencyCatalogPage` y `PlatformAdminPage`. Se aplicará a formularios de rutas, vehículos, viajes, tarifas y agentes, y empresas, agencias, usuarios administrativos; el editor de modelos mantiene su modal ancho específico. Los paneles gestionarán foco, Escape, desplazamiento y footer persistente.
- `PasswordInput` será un control común para login de pasajero/personal, registro y los campos actual, nueva y confirmación del cambio de contraseña. El botón alterna visibilidad de forma accesible y mantiene valor/foco.
- `format.ts` centralizará fecha/hora Lima (`lun 01 dic · 07:00`), rangos compactos (`24–26 dic`) y dinero (`S/ 1 250.00`). Se reutilizará en dashboard, catálogo, ventanilla y operaciones; se quitarán ISO y segundos de la UI del personal.
- Los estados usan texto y punto de 8 px sin fondo de badge; acciones mantienen icono/color y tamaño compartidos; el reset de contraseña se presenta como botón icono `KeyRound`. Rutas muestran columnas separadas de origen y destino. La ayuda de RUC aclara que solo se valida el formato y no se consulta SUNAT.
- Se mantienen React, Tailwind, lucide-react y SVG propio para la gráfica. Se evita una librería de gráficos para una serie de 14 puntos y se reduce la superficie de dependencias.

## Risks / Trade-offs

- [La consolidación elige ruta por cantidad de viajes y no fecha de creación] → La entidad carece de `CreatedAtUtc`; el criterio acordado es explícito, determinista y conserva más referencias operativas; empates usan UUID menor.
- [Los nombres normalizados pueden colapsar ubicaciones históricas con distinto acento/espacio] → La migración solo agrupa dentro de la misma empresa y expone el número de rutas y viajes consolidados en pruebas Integration; nombres canónicos se mantienen en los campos de presentación.
- [El lote excede el tiempo de una petición o bloquea agenda] → Máximo 300 candidatos, vista previa sin escritura y transacción corta; índices existentes de vehículo/horario deben respaldar la detección.
- [Conflicto entre holds y actualización de precio] → Bloqueo transaccional de `TripSeat` en MI04 y revalidación antes de modificar snapshots.
- [El dashboard produce conteos inconsistentes si agrega esquemas directamente] → MI06 consume contratos agregados de MI03/MI04/MI05; pruebas verifican aislamiento entre agencias.
- [Formato monetario varía entre runtimes de ICU] → Tests Jest fijan resultados para es-PE y el helper normaliza separador de miles/espaciado sin recalcular importes.

## Migration Plan

1. Añadir en una migración nueva de `transport_scheduling` las claves de ruta normalizadas, el nombre de tarifa, su backfill y las restricciones/índices; primero normalizar/consolidar duplicados con la política elegida y después crear índices. No editar migraciones aplicadas.
2. Desplegar contratos y coordinadores MI03/MI04/MI05/MI06, endpoint de dashboard y batch, luego exponer las páginas frontend. Las rutas antiguas permanecen accesibles y los endpoints individuales no cambian.
3. Si la migración falla, EF no registra su versión y puede revertirse restaurando la copia previa o ejecutando el `Down`; no desplegar el frontend hasta que la API y el esquema se hayan actualizado. El `Down` elimina columnas/índices nuevos, pero no revierte reasignaciones, desactivaciones ni normalización de datos; se debe respaldar la BD antes de producción.

## Open Questions

Sin preguntas pendientes.
