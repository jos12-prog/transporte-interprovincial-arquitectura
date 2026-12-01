# Counter Sales Specification

## Purpose

Permite al personal autorizado vender pasajes en ventanilla usando el inventario común de asientos, registrar el pago presencial y emitir comprobantes sin sobreventa ni datos parciales.

## Requirements

### Requirement: Acceso y ámbito de las operaciones de ventanilla
La API SHALL autorizar ventas a `agent` y `agency_admin` mediante `AgencyScope`, validar la agencia de ruta y token, y limitar cada agente a sus propias operaciones; `super_admin` no SHALL vender.

#### Scenario: Personal vende en agencia asignada
- **WHEN** un agente o administrador de agencia autenticado opera en una agencia incluida en su ámbito y perteneciente a su empresa
- **THEN** puede consultar sus salidas y realizar ventas en esa agencia.

#### Scenario: Solicitud sin autenticación
- **WHEN** una solicitud de venta no incluye un token válido
- **THEN** la API responde HTTP 401 con `ProblemDetails`.

#### Scenario: Rol o agencia fuera del ámbito
- **WHEN** el usuario tiene un rol sin permiso de venta, incluido `super_admin`, o la agencia de la ruta no pertenece a su ámbito
- **THEN** la API responde HTTP 403 con `ProblemDetails` y no devuelve datos de otra agencia.

#### Scenario: Consultar una venta ajena
- **WHEN** el usuario consulta una operación o PDF que no fue registrada por su identidad
- **THEN** la API responde HTTP 404 con `ProblemDetails` y no revela si la venta existe ni sus datos personales.

### Requirement: Salidas y resumen de ventanilla
La API SHALL mostrar las salidas de una agencia para una fecha local de `America/Lima`, con datos de viaje y disponibilidad; la fecha omitida SHALL significar hoy.

#### Scenario: Consultar salidas del día
- **WHEN** el personal consulta las salidas de su agencia para hoy o una fecha indicada
- **THEN** recibe destino, horario, nombre registrado y modelo del vehículo, ocupación, asientos libres y un estado que distingue salidas que ya partieron.

#### Scenario: Salida ya partida o cancelada
- **WHEN** una salida tiene hora de partida menor o igual al momento actual o está cancelada
- **THEN** la interfaz la marca como `Partió` o `Cancelado` y no permite iniciar una venta.

#### Scenario: Filtrar salidas y ver indicadores
- **WHEN** el agente filtra por destino o carga el panel para la fecha
- **THEN** puede filtrar la lista y ve sus ventas en soles, pasajes emitidos desglosados por método y su próxima salida.

### Requirement: Selección de asientos y pasajeros por asiento
La interfaz SHALL reutilizar el mapa `GET /api/v1/trips/{tripId}/seats` y permitir seleccionar de uno a diez asientos `Available` de un mismo viaje.

#### Scenario: Refrescar mapa compartido
- **WHEN** el agente mantiene abierto el mapa durante la venta
- **THEN** el cliente consulta nuevamente la disponibilidad al menos cada diez segundos y presenta el mismo plano y estados que el canal pasajero.

#### Scenario: Registrar pasajero por asiento
- **WHEN** el agente prepara una venta con uno o varios asientos
- **THEN** puede asociar a cada asiento nombres y apellidos obligatorios, un celular obligatorio de nueve dígitos que empieza en 9 y un DNI opcional de ocho dígitos.

#### Scenario: Usar los mismos datos para todos los asientos
- **WHEN** el agente selecciona dos o más asientos y elige `Un solo nombre para todos`
- **THEN** registra una sola vez nombres, apellidos, celular obligatorio y DNI opcional; la solicitud envía esos datos para cada asiento y se emite un pasaje por asiento con esos datos.

#### Scenario: Cantidad o datos de pasajero inválidos
- **WHEN** la solicitud contiene cero o más de diez asientos, nombres o apellidos ausentes, celular ausente o inválido, o un DNI informado que no tiene ocho dígitos
- **THEN** la API responde HTTP 400 con `ProblemDetails` y no persiste cambios.

### Requirement: Cobro presencial y cálculo del total
El total SHALL ser el precio vigente copiado en `Trip` multiplicado por los asientos vendidos, expresado en PEN; los métodos aceptados SHALL ser efectivo, Yape/Plin y POS.

#### Scenario: Cobro en efectivo
- **WHEN** el agente cobra en efectivo un importe recibido igual o superior al total
- **THEN** el pago queda `Approved`, se registra importe recibido y vuelto, y la interfaz muestra el vuelto calculado.

#### Scenario: Cobro por Yape, Plin o POS
- **WHEN** el agente elige Yape/Plin o POS e ingresa un código de operación de cuatro a treinta caracteres
- **THEN** el pago aprobado conserva el método y código asociados a la venta.

#### Scenario: Datos de cobro inválidos
- **WHEN** el efectivo recibido es menor al total o falta/está fuera de formato el código para Yape/Plin o POS
- **THEN** la API responde HTTP 400 con `ProblemDetails` y no confirma asientos ni registra una venta parcial.

### Requirement: Venta, reserva, pago y pasajes atómicos
Una venta SHALL confirmar directamente los asientos sin `HELD` y SHALL persistir reserva confirmada, pasajeros por asiento, venta, pago aprobado, un pasaje emitido por asiento y `CounterSaleCompleted` en Outbox dentro de una sola transacción.

#### Scenario: Venta presencial completada
- **WHEN** todos los asientos, pasajeros y datos de pago son válidos y el viaje permite vender
- **THEN** la API confirma cada `TripSeat`, crea la reserva de canal presencial, venta y pago, emite un pasaje por asiento y persiste el evento Outbox sin datos personales.

#### Scenario: Falla al completar la transacción
- **WHEN** falla cualquier persistencia de la reserva, asientos, pago, venta, pasajes o Outbox
- **THEN** la transacción se revierte y no queda ninguno de esos cambios parcial o confirmado.

### Requirement: Disponibilidad segura para ventas concurrentes
La confirmación SHALL bloquear los asientos en PostgreSQL y SHALL impedir más de una reserva activa por asiento mediante la restricción única parcial existente.

#### Scenario: Asiento retenido o ya vendido
- **WHEN** al confirmar la venta algún asiento ya está `Held` o `Confirmed`
- **THEN** la API responde HTTP 409 con `ProblemDetails`, no modifica ningún asiento solicitado y la interfaz actualiza el mapa e indica qué asiento dejó de estar libre.

#### Scenario: Dos agentes venden el mismo asiento
- **WHEN** dos ventas concurrentes intentan confirmar el mismo asiento disponible
- **THEN** como máximo una venta se confirma, la otra responde HTTP 409 y PostgreSQL conserva como máximo una reserva activa `HELD` o `CONFIRMED` para ese asiento.

#### Scenario: Viaje inexistente, cancelado o ya partido
- **WHEN** la venta referencia un viaje inexistente, cancelado o con `DepartureAtUtc` menor o igual al momento actual
- **THEN** la API responde HTTP 404 para el viaje inexistente o HTTP 409 para el viaje que ya no admite ventas, sin cambios parciales.

### Requirement: Idempotencia de la solicitud de venta
Cada solicitud SHALL incluir un `clientRequestId` GUID único dentro de su agencia para evitar ventas duplicadas por reintento.

#### Scenario: Repetir una solicitud confirmada
- **WHEN** se reintenta en la misma agencia una venta ya completada con el mismo `clientRequestId`
- **THEN** la API devuelve la misma venta y sus pasajes sin crear otra reserva, pago, venta, Outbox ni asignación de asiento.

### Requirement: Códigos de venta y pasajes descargables
Cada venta SHALL tener un código legible y único; cada asiento SHALL tener un pasaje con código único y un PDF descargable con un pasaje por página.

#### Scenario: Descargar pasajes emitidos
- **WHEN** el agente autorizado abre o descarga el PDF de una venta propia
- **THEN** recibe un PDF con una página por pasajero que incluye empresa, ruta, horario local, asiento y piso, pasajero, importe, método en español, agente y agencia; el DNI se imprime solo si fue registrado y el QR contiene solo el código de ese pasaje.

#### Scenario: Imprimir o enviar por WhatsApp
- **WHEN** se muestra la confirmación de venta
- **THEN** `Imprimir` abre el PDF y `Nueva venta` inicia otro flujo; si se otorgó consentimiento se muestra un mensaje por celular notificado enmascarado con solo sus tres últimos dígitos, y si no se otorgó se muestra `No se envió por WhatsApp`.

### Requirement: Consulta de operaciones propias
La API SHALL permitir consultar las ventas del usuario autenticado por fecha, estado y método, con importes agregados por método y total del día.

#### Scenario: Consultar Mis operaciones
- **WHEN** el agente consulta operaciones sin fecha o con fecha y filtros opcionales
- **THEN** recibe únicamente sus ventas de esa agencia con hora, código, pasajero principal, viaje y su fecha y hora de salida, asientos, método, importe y estado, además de sus totales.

#### Scenario: Consultar operaciones de otra agencia
- **WHEN** un agente modifica el `agencyId` de la ruta para acceder a otra agencia
- **THEN** la API responde 403 con `ProblemDetails` y no devuelve operaciones ni totales ajenos.

### Requirement: Privacidad de los datos personales de venta
Los datos de pasajero de una venta SHALL estar disponibles solo en endpoints autenticados de personal autorizado y SHALL NOT aparecer en búsqueda/mapa públicos, logs ni payloads del evento Outbox.

#### Scenario: Consultar interfaces públicas o revisar el evento
- **WHEN** un cliente consulta búsqueda, mapa o el evento `CounterSaleCompleted`
- **THEN** no recibe DNI, nombres, apellidos ni celular del pasajero.

### Requirement: Conservar la fecha de la salida al iniciar una venta
La interfaz de ventanilla SHALL abrir y cargar la venta usando la fecha local de Lima de la salida seleccionada.

#### Scenario: Vender una salida de otra fecha
- **WHEN** un agente elige «Vender» o usa F2 con una fecha seleccionada distinta de hoy
- **THEN** la ruta de venta conserva esa fecha como `fecha`, carga la salida de esa fecha y muestra su precio y disponibilidad para permitir el cobro.

#### Scenario: La salida no está disponible para la fecha
- **WHEN** la salida no aparece al consultarla en la fecha de la ruta o de la query
- **THEN** la pantalla informa «No encontramos esta salida. Vuelve a la ventanilla.», ofrece el enlace a ventanilla y mantiene Cobrar deshabilitado con el motivo visible, sin presentar `S/ 0.00` como un importe válido.

### Requirement: Incluir el origen en las salidas de ventanilla
La respuesta de salidas SHALL incluir el origen de cada viaje junto con su destino.

#### Scenario: Consultar origen y destino
- **WHEN** el personal consulta las salidas de una agencia para una fecha
- **THEN** cada salida incluye `origin` con el origen de la ruta asociada al viaje y la interfaz presenta la ruta como «Origen – Destino».

### Requirement: Consentimiento de WhatsApp en ventas de ventanilla
La solicitud de venta SHALL aceptar `whatsappConsent` opcional, cuyo valor predeterminado es `false`, y la interfaz SHALL permitir registrar el consentimiento del pasajero para recibir el pasaje por WhatsApp.

#### Scenario: Cobrar con consentimiento
- **WHEN** el agente confirma una venta con el consentimiento marcado
- **THEN** la solicitud incluye `whatsappConsent: true` y MI05 persiste en la misma transacción un evento `CounterSaleWhatsappRequested` por cada celular normalizado distinto, sin alterar el evento `CounterSaleCompleted`.

#### Scenario: Cobrar sin consentimiento o con un cliente anterior
- **WHEN** el agente desmarca el consentimiento o un cliente omite el campo
- **THEN** el valor se interpreta como `false`, no se crea ningún `CounterSaleWhatsappRequested` y la venta y `CounterSaleCompleted` conservan su comportamiento actual.

#### Scenario: Agrupar pasajeros por celular
- **WHEN** una venta consentida contiene varios pasajeros con el mismo celular normalizado
- **THEN** se crea un solo evento para ese celular con el primer nombre del primer pasajero del grupo y los números de asiento de todos los pasajeros del grupo.

#### Scenario: Proteger los datos del evento de WhatsApp presencial
- **WHEN** MI05 persiste `CounterSaleWhatsappRequested`
- **THEN** el payload tiene la forma de `OnlineSaleConfirmed` (`saleCode` y `notification`) e incluye solo consentimiento y fecha UTC, primer nombre, celular de contacto, origen, destino, salida UTC, asientos del grupo y código de venta; no incluye DNI, apellidos, correo ni montos.

### Requirement: Formatos locales en pantallas operativas del personal
Las pantallas de ventanilla y operaciones SHALL presentar fechas y horas en `America/Lima`, rangos de fechas de forma breve y montos PEN con un formato local consistente.

#### Scenario: Mostrar fecha y hora de operación
- **WHEN** el personal consulta una salida, venta u operación con fecha y hora
- **THEN** la interfaz la muestra en hora de Lima con el formato `lun 01 dic · 07:00`, sin exponer cadenas ISO ni segundos.

#### Scenario: Mostrar rango o monto
- **WHEN** una pantalla operativa presenta un rango de fechas o importe
- **THEN** el rango usa un formato compacto como `24–26 dic` y el monto PEN usa el formato `S/ 1 250.00`.

#### Scenario: Mostrar el estado de una operación
- **WHEN** el personal consulta una venta, pasaje o salida en una pantalla operativa
- **THEN** el estado aparece con su etiqueta en español y un punto de color de 8 px, sin fondo de pastilla; los pasajes emitidos se muestran como `Emitido`.
