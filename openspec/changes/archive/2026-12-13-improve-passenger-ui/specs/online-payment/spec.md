# Spec Delta

## ADDED Requirements

### Requirement: Flujo de compra del pasajero adaptable y accesible
Las pantallas de selección de asiento, datos de pasajeros, pago, pasaje emitido y Mis viajes SHALL adaptarse desde 320 px hasta escritorio, SHALL mantener visible el resumen de la compra y el tiempo restante de la retención, y MUST NOT alterar los contratos de API, la duración de la retención ni la integración de pago.

#### Scenario: Seleccionar asiento en celular
- **WHEN** el pasajero abre la selección de asiento en un ancho menor a 1024 px
- **THEN** el mapa ocupa el ancho disponible con leyenda de estados libre, seleccionado, retenido y ocupado, y una barra inferior fija muestra asientos elegidos, total y la acción para continuar, respetando el área segura del dispositivo.

#### Scenario: Seleccionar asiento en escritorio
- **WHEN** el pasajero abre la selección de asiento en un ancho de 1024 px o más
- **THEN** el mapa y el resumen de compra se muestran en dos columnas, y el resumen permanece visible al desplazarse.

#### Scenario: Ver el tiempo de retención
- **WHEN** el pasajero completa datos o paga con una retención vigente
- **THEN** la interfaz muestra el tiempo restante calculado a partir de la expiración entregada por la API y, al llegar a cero, informa que la retención expiró y ofrece volver a elegir asiento, sin extender ni recalcular la retención en el cliente.

#### Scenario: Pagar con un estado de carga o rechazo
- **WHEN** el formulario de pago está cargando, procesando o recibe un rechazo
- **THEN** la interfaz muestra un estado claro en español con la acción disponible (esperar, reintentar o cambiar de tarjeta) y conserva el comportamiento existente de la integración de pago.

#### Scenario: Consultar Mis viajes en celular
- **WHEN** el pasajero abre `/pasajero/pasajes` en cualquier ancho
- **THEN** ve sus viajes agrupados en Próximos, Pasados y Cancelados en tarjetas tipo pasaje con fecha, hora de Perú, ruta, asientos y la acción principal (completar pago o ver pasaje), sin scroll horizontal.

#### Scenario: Volver y ver el paso al hacer scroll
- **WHEN** el pasajero se desplaza en selección de asiento, datos o pago
- **THEN** el stepper grande con la ayuda de la etapa permanece arriba de la página; cuando sale de la pantalla aparece una barra fija bajo el encabezado con «Volver» y el stepper compacto (en celular solo «Volver» y «Paso X de 4»), que desaparece al volver arriba.

#### Scenario: Ver un asiento retenido por otra persona
- **WHEN** el mapa muestra un asiento retenido por otra compra
- **THEN** la leyenda y el nombre accesible lo describen como «Retenido · otra persona lo está pagando» sin indicar tiempo, tanto en el flujo pasajero como en ventanilla.

#### Scenario: Vehículo de un solo piso
- **WHEN** el vehículo del viaje tiene un solo piso
- **THEN** la interfaz no muestra «Piso 1» en pestañas, encabezados ni textos de asiento.

#### Scenario: Navegar con teclado
- **WHEN** el pasajero recorre el flujo de compra con teclado
- **THEN** cada control interactivo, incluidos los asientos, recibe foco visible y tiene un nombre accesible en español.

### Requirement: Descarga de pasajes por reserva agrupados por pasajero
La API SHALL exponer `GET /api/v1/me/reservations/{reservationId}/tickets.pdf` solo al pasajero dueño de la reserva digital, SHALL agrupar los pasajes emitidos por pasajero (tipo y número de documento; sin documento, nombres y apellidos) con una página por pasajero y un QR por asiento rotulado «Asiento N», y MUST NOT exponer datos personales en la clave de agrupamiento ni el documento sin enmascarar en el PDF. La emisión de pasajes y los PDF y QR existentes no cambian.

#### Scenario: Descargar los pasajes de la propia reserva
- **WHEN** el pasajero dueño solicita el PDF de una reserva con pasajes emitidos
- **THEN** la API responde HTTP 200 `application/pdf` con una página por pasajero que incluye sus datos con documento enmascarado, el viaje y un QR por cada asiento rotulado «Asiento N» cuyo contenido es solo el código del pasaje; el archivo se llama `<código>.pdf`, o `<código>-<nombre>.pdf` si contiene un solo pasajero.

#### Scenario: Descargar solo un pasajero
- **WHEN** el dueño envía `?passenger=<clave>` con la clave opaca de un grupo de la reserva
- **THEN** el PDF contiene solo la página de ese pasajero; una clave que no pertenece a la reserva produce HTTP 404 con `ProblemDetails`.

#### Scenario: Reserva ajena o inexistente
- **WHEN** otra cuenta o una persona sin sesión solicita el PDF de la reserva
- **THEN** la API responde HTTP 404 con `ProblemDetails` para la cuenta ajena o inexistente, o HTTP 401 sin sesión, sin revelar si la reserva existe.

#### Scenario: Clave de pasajero en Mis viajes
- **WHEN** el pasajero consulta `GET /api/v1/me/reservations`
- **THEN** cada pasaje incluye `passengerKey`, igual para los asientos del mismo pasajero y sin contener documento ni nombre.

#### Scenario: Descargar desde la interfaz
- **WHEN** el pasajero presiona «Descargar pasajes» en Pasaje emitido o en una reserva confirmada de Mis viajes
- **THEN** si todos los asientos son del mismo pasajero se descarga un PDF; si hay varios pasajeros se descarga automáticamente un PDF por pasajero, uno tras otro con una pausa breve; no hay botones de descarga por asiento ni por pasajero, y las tarjetas muestran un pasajero por tarjeta como «Nombre · Asientos 1, 3 y 4».

### Requirement: Validación de datos de pasajeros en español
La interfaz SHALL validar los datos de pasajeros y contacto con las mismas reglas del dominio antes de enviarlos, y la API SHALL responder los datos inválidos con HTTP 400 `ProblemDetails` cuyo `detail` esté en español y MUST NOT exponer mensajes técnicos de excepción.

#### Scenario: Corregir un dato inválido antes de enviar
- **WHEN** el pasajero presiona «Ir a pagar» con un DNI que no tiene 8 dígitos, nombres o apellidos vacíos, un celular que no tiene 9 dígitos o no empieza en 9, o un correo inválido
- **THEN** la interfaz no envía los datos, muestra bajo cada campo inválido un mensaje en español como «El DNI debe tener 8 dígitos.» con el campo resaltado, y lleva el foco al primer campo inválido.

#### Scenario: El servidor rechaza los datos
- **WHEN** `PUT /api/v1/reservations/{id}/passengers` recibe un dato que el dominio rechaza
- **THEN** responde HTTP 400 con `ProblemDetails` y `detail` en español sin el nombre del parámetro ni texto en inglés, y la interfaz muestra ese aviso en español junto al formulario y se desplaza hacia él.

#### Scenario: Otros errores del flujo de reserva
- **WHEN** crear un hold, consultar el mapa de asientos, liberar un hold o guardar pasajeros falla por datos inválidos, recurso inexistente o conflicto
- **THEN** la API responde `ProblemDetails` con `title` y `detail` en español, y la interfaz muestra solo mensajes en español.

#### Scenario: Hora del pasaje en PDF
- **WHEN** el pasajero descarga un pasaje digital en PDF o el personal descarga el PDF de una venta en ventanilla
- **THEN** la salida se rotula en «hora de Perú».
