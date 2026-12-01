# Spec Delta

## ADDED Requirements

### Requirement: Dashboard operativo de agencia
La plataforma SHALL ofrecer a `agency_admin` un resumen operativo de la agencia autorizada, compuesto mediante contratos públicos entre módulos y limitado por `AgencyScope`.

#### Scenario: Consultar indicadores del dashboard
- **WHEN** un administrador consulta `GET /api/v1/admin/agencies/{agencyId}/dashboard` con la agencia activa autorizada
- **THEN** recibe ventas de hoy y del mes en PEN por canal, pasajes emitidos hoy, ocupación promedio de las salidas de los próximos siete días, las ocho próximas salidas y alertas de salidas dentro de 48 horas con ocupación igual o superior al 70 %.

#### Scenario: Consultar detalle de próximas salidas
- **WHEN** el dashboard devuelve una salida próxima
- **THEN** incluye fecha y hora local de Lima, origen y destino, vehículo registrado y modelo, asientos vendidos y capacidad, y porcentaje de ocupación.

#### Scenario: Acceso o datos fuera de ámbito
- **WHEN** una persona sin sesión o con una agencia no asignada consulta el dashboard
- **THEN** la API responde HTTP 401 o HTTP 403 con `ProblemDetails` y no incluye totales ni salidas de otra agencia.

### Requirement: Programación recurrente de viajes en lote
La API SHALL permitir previsualizar y programar salidas recurrentes de una agencia, omitiendo conflictos por viaje, fecha pasada o tarifa ausente y limitando cada lote a 300 viajes candidatos.

#### Scenario: Previsualizar un lote
- **WHEN** el administrador envía `dryRun=true` a `POST /api/v1/admin/agencies/{agencyId}/trips/batch` con ruta, vehículo, rango, días, horas y duración válidos
- **THEN** recibe la cantidad y lista de viajes candidatos, junto con las omisiones y su motivo, sin crear viajes ni asientos.

#### Scenario: Crear los viajes no conflictivos
- **WHEN** el administrador confirma el mismo lote con `dryRun=false`
- **THEN** la API crea en una transacción cada candidato no conflictivo con tarifa resuelta, instantáneas del viaje y `TripSeat` según el modelo, y devuelve los creados y omitidos con su motivo; invalida una vez la caché de búsqueda después del commit.

#### Scenario: Conflictos de vehículo, fecha o tarifa
- **WHEN** un candidato usa un vehículo ocupado, una fecha pasada o una ruta sin tarifa vigente
- **THEN** ese candidato se reporta omitido con el motivo correspondiente y no se crean viajes ni asientos parciales para ese candidato.

#### Scenario: Lote inválido o excesivo
- **WHEN** el rango supera 62 días, faltan selecciones requeridas, la combinación produce más de 300 candidatos o la agencia no está autorizada
- **THEN** la API responde HTTP 400 para la solicitud inválida o HTTP 403 para el ámbito no autorizado, mediante `ProblemDetails`, y no crea registros.

### Requirement: Tarifas especiales nombradas y actualización de viajes futuros
La API SHALL exigir nombre a las tarifas especiales y SHALL actualizar solo los precios de viajes futuros de la ruta sin ventas confirmadas ni holds activos cuando cambie una tarifa.

#### Scenario: Crear tarifa especial nombrada
- **WHEN** el administrador crea una tarifa especial con nombre de hasta 60 caracteres, fechas, precio y ruta válidos
- **THEN** la tarifa se guarda y se presenta como nombre, rango de fechas y precio; un nombre ausente o inválido responde HTTP 400 y los periodos solapados responden HTTP 409.

#### Scenario: Actualizar tarifa y viajes elegibles
- **WHEN** el administrador modifica una tarifa base o especial
- **THEN** se actualiza el precio de los viajes futuros de la ruta que no tengan tickets confirmados ni holds activos, y los viajes con ventas, tickets confirmados o holds mantienen el precio previamente copiado.

#### Scenario: Retirar fechas especiales
- **WHEN** el administrador retira una tarifa especial de una ruta
- **THEN** la tarifa queda inactiva, no se ofrece para viajes nuevos y los viajes existentes conservan su precio.

### Requirement: Rutas normalizadas y sin duplicados
La API SHALL normalizar los nombres visibles de origen y destino y SHALL impedir rutas duplicadas dentro de la misma empresa, sin distinguir mayúsculas, acentos ni espacios.

#### Scenario: Guardar una ruta normalizada
- **WHEN** el administrador registra o edita una ruta de su empresa con ciudades escritas en distinta capitalización o espaciado
- **THEN** los nombres guardados se presentan en formato de título; el índice asegura unicidad entre rutas activas y la validación de aplicación impide reutilizar la misma clave incluso si la ruta coincidente está inactiva.

#### Scenario: Rechazar una ruta duplicada
- **WHEN** se intenta crear o editar una ruta que coincide con otra activa o inactiva de la misma empresa al ignorar mayúsculas, acentos y espacios
- **THEN** la API responde HTTP 409 con `ProblemDetails` cuyo detalle es `Esta ruta ya existe.` y no modifica rutas ni viajes.

#### Scenario: Consolidar duplicados históricos
- **WHEN** se aplica la migración idempotente a una base con rutas duplicadas por diferencias de capitalización o formato
- **THEN** conserva como canónica la ruta con más viajes y, si empatan, la de menor UUID; reasigna a ella los viajes, desactiva las tarifas y rutas duplicadas sin borrar registros, normaliza las ciudades y aplica una restricción única normalizada para rutas activas.

### Requirement: Experiencia operativa consistente del administrador de agencia
La interfaz SHALL presentar de forma coherente las páginas de catálogo y operaciones del personal, preservando navegación, accesibilidad, datos y acciones dentro del ámbito actual.

#### Scenario: Formularios y acciones de catálogo
- **WHEN** el administrador crea o edita rutas, vehículos, viajes, tarifas o agentes
- **THEN** los formularios usan panel lateral compartido, campos con espaciado consistente, pie fijo con Cancelar y acción principal, textos operativos concisos, errores accesibles y acciones por fila uniformes; la ruta muestra origen y destino en columnas distintas y el estado usa texto con punto de color sin pastilla.

#### Scenario: Programar recurrencia desde la interfaz
- **WHEN** el administrador elige `Horario recurrente`
- **THEN** puede seleccionar días y uno o más horarios, editar el rango y duración local de Lima, previsualizar la cantidad y conflictos antes de programar, y confirmar solo después de revisar el resultado.

#### Scenario: Gestionar tarifas por ruta
- **WHEN** el administrador abre Tarifas
- **THEN** ve una fila por ruta con origen, destino, precio normal, fechas especiales nombradas y acciones; el drawer permite editar el precio base y las tarifas especiales sin obligar a seleccionar primero una ruta y advierte cuántos viajes futuros elegibles cambiarán.

#### Scenario: Consultar dashboard y gráfico
- **WHEN** el administrador abre `/admin-agencia`
- **THEN** ve cuatro indicadores en una fila, las próximas salidas, alertas operativas y un gráfico SVG de ventas por canal de los últimos 14 días, con estados de carga, error y vacío comprensibles.
