# agency-catalog-administration Specification

## Purpose

Permite al Administrador de Agencia mantener rutas, tarifas, vehículos y viajes dentro de su empresa y agencias autorizadas, respetando el inventario de asientos y la continuidad de los viajes ya creados.

## Requirements

### Requirement: Ámbito de administración de agencia
La API SHALL permitir estas operaciones únicamente a `agency_admin` autenticados y SHALL validar la empresa del token y la agencia activa seleccionada mediante `X-Agency-Id` y `AgencyScope`.

#### Scenario: Empresa y agencia autorizadas
- **WHEN** el administrador opera con una agencia activa asignada en su token y un registro de la empresa de su token
- **THEN** la operación puede continuar y los datos compartidos de ruta/tarifa se guardan bajo `company_id` del token, mientras que vehículos y viajes quedan asociados a la agencia seleccionada.

#### Scenario: Agencia fuera del ámbito
- **WHEN** el administrador usa una agencia no asignada, inactiva o de otra empresa
- **THEN** la API responde HTTP 403 con `ProblemDetails` y no consulta ni modifica datos fuera del ámbito.

#### Scenario: Sin autenticación o rol incorrecto
- **WHEN** una solicitud carece de token válido o pertenece a un rol distinto de `agency_admin`
- **THEN** la API responde HTTP 401 o HTTP 403, respectivamente, con `ProblemDetails`.

### Requirement: Administración de rutas y vehículos
La API SHALL permitir crear, consultar, editar y desactivar rutas por empresa y vehículos por agencia; no SHALL borrar físicamente estos registros.

#### Scenario: Crear o editar una ruta
- **WHEN** el administrador envía datos válidos para una ruta de su empresa
- **THEN** la API persiste los datos bajo el `company_id` del token y responde con el recurso actualizado.

#### Scenario: Desactivar ruta o vehículo
- **WHEN** el administrador desactiva una ruta o vehículo existente
- **THEN** el registro se conserva, deja de ofrecerse para viajes nuevos y los viajes existentes continúan con sus datos.

#### Scenario: Registrar vehículo
- **WHEN** el administrador registra placa, nombre visible y un modelo activo del catálogo global
- **THEN** el vehículo queda asociado a la empresa y agencia autorizadas; placa duplicada responde HTTP 409 con `ProblemDetails`.

#### Scenario: Usar el nombre visible del vehículo
- **WHEN** un pasajero consulta resultados de viaje o el mapa de asientos de un viaje con vehículo registrado
- **THEN** la API incluye el nombre visible del vehículo junto con el modelo para que ambas pantallas lo presenten.

#### Scenario: Modelo inactivo o cambio de modelo en uso
- **WHEN** se registra un vehículo con un modelo inactivo, o se intenta cambiar el modelo de un vehículo que ya tiene viajes
- **THEN** la API responde HTTP 409 con `ProblemDetails` y conserva el vehículo sin cambios.

### Requirement: Tarifas con vigencia y precio de viaje
La API SHALL administrar tarifas base y especiales por fecha para rutas de la empresa, impedir periodos solapados del mismo tipo y copiar al viaje el precio vigente al programarlo.

#### Scenario: Tarifa especial vigente
- **WHEN** se crea un viaje cuya fecha local de servicio tiene una tarifa especial activa y vigente para su ruta
- **THEN** se copia el precio especial a `Trip` y ese precio se mantiene aunque cambien tarifas después.

#### Scenario: Aplicar tarifa base
- **WHEN** no existe tarifa especial vigente para la fecha pero existe una tarifa base activa y vigente
- **THEN** se copia a `Trip` el precio base vigente y un único precio aplica a todos sus asientos.

#### Scenario: No existe una tarifa vigente
- **WHEN** se programa un viaje para una ruta y fecha sin tarifa especial ni base vigente
- **THEN** la API responde HTTP 409 con `ProblemDetails` cuyo detalle es `La ruta no tiene tarifa vigente para esa fecha` y no crea el viaje.

#### Scenario: Periodo de tarifas solapado
- **WHEN** se registra o edita una tarifa cuyo periodo se cruza con otra tarifa del mismo tipo y ruta
- **THEN** la API responde HTTP 409 con `ProblemDetails` y no cambia ninguna tarifa.

### Requirement: Programación de viajes y asientos
La API SHALL permitir programar viajes para vehículos activos de la agencia y crear sus asientos conforme al plano del modelo, conservando la propiedad de `TripSeat` en MI04.

#### Scenario: Programar viaje válido
- **WHEN** se crea un viaje con ruta activa de la empresa, vehículo activo de la agencia y tarifa vigente
- **THEN** el viaje queda `Scheduled`, guarda la tarifa resuelta y tiene un `TripSeat` por cada asiento del plano del modelo.

#### Scenario: Vehículo ocupado en el horario
- **WHEN** dos viajes programados del mismo vehículo tienen intervalos horarios que se solapan
- **THEN** la segunda operación responde HTTP 409 con `ProblemDetails` y no crea un viaje ni asientos parciales.

#### Scenario: Datos inválidos
- **WHEN** faltan datos obligatorios, la llegada no es posterior a la salida o las referencias pertenecen a otro ámbito
- **THEN** la API responde HTTP 400 para validación o HTTP 403 para ámbito no autorizado, con `ProblemDetails` y sin persistencia parcial.

### Requirement: Cancelación administrativa de viajes
La API SHALL cancelar un viaje programado sin borrarlo físicamente, preservar su registro y rechazar la operación si tiene asientos confirmados.

#### Scenario: Cancelar viaje sin ventas confirmadas
- **WHEN** el administrador cancela un viaje que no tiene asientos confirmados
- **THEN** el viaje pasa a `Cancelled`, se liberan sus holds activos y deja de aparecer en la búsqueda pública.

#### Scenario: Cancelar viaje con asiento confirmado
- **WHEN** el viaje tiene al menos un asiento en estado confirmado/ocupado
- **THEN** la API responde HTTP 409 con `ProblemDetails`, mantiene el viaje `Scheduled` y no libera ni altera sus asientos.

#### Scenario: Cancelación repetida
- **WHEN** se intenta cancelar un viaje ya cancelado
- **THEN** la API responde de forma idempotente sin crear efectos secundarios ni modificar datos de reservas.

### Requirement: Interfaz del Administrador de Agencia
La interfaz SHALL ofrecer al rol `agency_admin` las pantallas de rutas, vehículos, horarios/viajes y tarifas según Stitch, y SHALL mantener accesibles la sesión y la navegación según el diseño aprobado.

#### Scenario: Administrar catálogo y consultar plano
- **WHEN** un administrador abre las pantallas del catálogo
- **THEN** puede realizar las operaciones autorizadas, ver el plano del vehículo mediante `SeatLayoutView` y recibe estados claros de carga, vacío, validación y conflicto.

#### Scenario: Shell de personal y acceso desde login pasajero
- **WHEN** una persona autenticada usa el shell de personal o abre el login de pasajero
- **THEN** el shell coloca nombre, rol y `Cerrar sesión` al pie de la barra lateral y deja título/insignia en la barra superior; el login pasajero ofrece `¿Eres personal de agencia?` hacia `/personal/login`.

### Requirement: Selector de agencia y navegación con módulo activo
La interfaz SHALL mostrar las agencias asignadas en el selector superior del grupo `.top .agency` y SHALL indicar el módulo actual en la navegación lateral mediante `NavLink` y `aria-current="page"`.

#### Scenario: Seleccionar agencia asignada
- **WHEN** un administrador carga una agencia previamente guardada en `sessionStorage` que todavía pertenece a su lista asignada
- **THEN** el selector la muestra como activa, conserva la selección en `sessionStorage` y pasa su identificador y datos públicos a la pantalla hija.

#### Scenario: Primera selección y estados del selector
- **WHEN** no hay una selección guardada válida o la consulta de agencias está cargando, vacía o falla
- **THEN** se selecciona la primera agencia asignada cuando exista; en los demás casos se muestra el estado de carga, vacío o error accesible correspondiente.

#### Scenario: Navegar por un módulo
- **WHEN** el administrador abre una ruta del módulo de vehículos, tarifas, rutas o viajes
- **THEN** el enlace correspondiente mantiene `aria-current="page"` también en sus rutas hijas y el enlace Dashboard no aparece activo en una ruta hija.

### Requirement: Gestión de agentes por administrador de agencia
La API SHALL permitir a `agency_admin` administrar cuentas `agent` únicamente para una agencia activa asignada al administrador y perteneciente a la empresa de su token.

#### Scenario: Listar agentes de una agencia autorizada
- **WHEN** `agency_admin` consulta `GET /api/v1/admin/agencies/{agencyId}/agents` para una agencia asignada
- **THEN** recibe solo los agentes asociados a esa agencia, sin usuarios de otras agencias o empresas.

#### Scenario: Crear agente de su ámbito
- **WHEN** `agency_admin` crea un agente con nombres, apellidos, correo único, celular peruano de nueve dígitos iniciado en 9 y DNI opcional, para una agencia activa asignada de su empresa
- **THEN** la API crea una cuenta `agent` asignada a esa única agencia, devuelve HTTP 201 y una contraseña temporal de un solo uso conforme a `identity-access`.

#### Scenario: Intentar crear o editar agente fuera del ámbito
- **WHEN** `agency_admin` envía una agencia no asignada o perteneciente a otra empresa, o intenta editar un agente ajeno a su agencia
- **THEN** la API responde HTTP 404 con `ProblemDetails` para recursos fuera del ámbito y no revela ni cambia sus datos.

#### Scenario: Editar, activar o desactivar agente propio
- **WHEN** `agency_admin` actualiza datos de un agente propio o cambia su estado
- **THEN** la API conserva el rol `agent`, mantiene la asignación dentro de la agencia autorizada y responde con el recurso actualizado.

#### Scenario: Restablecer contraseña de agente propio
- **WHEN** `agency_admin` restablece la contraseña de un agente de su agencia
- **THEN** la API devuelve una contraseña temporal de un solo uso y requiere que el agente la cambie en su próximo acceso.

#### Scenario: Rol incorrecto o falta de sesión
- **WHEN** un cliente sin token o con un rol distinto de `agency_admin` accede a los endpoints de agentes
- **THEN** la API responde HTTP 401 o HTTP 403, respectivamente, con `ProblemDetails`.

### Requirement: Interfaz de administración de agentes
La interfaz SHALL ofrecer a `agency_admin` la gestión de agentes de la agencia activa y SHALL revelar contraseñas temporales solo en el momento de su creación o restablecimiento.

#### Scenario: Consultar y administrar el equipo
- **WHEN** `agency_admin` abre la opción `Agentes` del grupo `Equipo`
- **THEN** ve la tabla `Agente (nombre + correo) | Agencia | Estado | Acciones` y puede abrir el formulario lateral `Nuevo agente` o editar, activar, desactivar y restablecer contraseña de un agente autorizado.

#### Scenario: Compartir una contraseña temporal
- **WHEN** se crea o restablece un agente correctamente
- **THEN** la interfaz muestra una sola vez el modal `Contraseña temporal`, permite copiarla e informa `Compártela de forma privada. No se volverá a mostrar.`; el modal solo se cierra con `Ya la copié`.

#### Scenario: Administrador sin agencias asignadas
- **WHEN** `agency_admin` todavía no tiene una agencia autorizada
- **THEN** se muestra el mensaje definido en `platform-administration` sin presentar error ni datos de otra empresa.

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
