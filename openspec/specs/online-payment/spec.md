# online-payment Specification

## Purpose

Permite que un pasajero autenticado complete una compra digital de asientos con tarjeta, confirme su reserva, obtenga pasajes verificables y consulte sus propios viajes sin exponer información personal a otros canales.

## Requirements

### Requirement: Acceso de pasajero y retorno seguro al flujo
El mapa y las etapas posteriores de compra SHALL requerir una sesión con rol `passenger`; el retorno tras autenticarse SHALL aceptar únicamente rutas internas que comiencen con `/pasajero`.

#### Scenario: Pasajero inicia sesión desde la selección de viaje
- **WHEN** una persona sin sesión pulsa «Elegir asiento» en resultados
- **THEN** se redirige a `/pasajero/login?returnTo=<ruta-interna-del-mapa>` y, tras autenticarse o registrarse, vuelve al mapa solicitado.

#### Scenario: Restaurar sesión después de recargar
- **WHEN** el pasajero recarga una pantalla protegida con un token vigente
- **THEN** la aplicación restaura la sesión desde `sessionStorage`, o desde `localStorage` si eligió «Mantener la sesión iniciada», y vuelve a la ruta solicitada; los tokens expirados se descartan y cerrar sesión elimina ambos almacenamientos.

#### Scenario: ReturnTo externo o fuera del área pasajero
- **WHEN** `returnTo` no comienza con `/pasajero` o representa una URL externa
- **THEN** la autenticación lo ignora y usa el destino seguro predeterminado del pasajero.

#### Scenario: Cuenta de personal intenta comprar
- **WHEN** una sesión con rol distinto de `passenger` accede al mapa o a una etapa de compra
- **THEN** la API responde HTTP 403 con `ProblemDetails` y la interfaz informa que la compra online está disponible para pasajeros.

#### Scenario: Completar registro con perfil de pasajero
- **WHEN** una persona registra una cuenta de pasajero
- **THEN** ingresa nombres y apellidos separados, tipo de documento (`DNI`, `CE` o `Pasaporte`) y número, celular peruano de nueve dígitos que inicia en 9, correo y contraseña; acepta obligatoriamente términos y privacidad y puede marcar el consentimiento opcional de WhatsApp. La API devuelve los datos de perfil sin secretos.

#### Scenario: Registro sin aceptación de términos
- **WHEN** una persona envía el registro sin aceptar términos y privacidad o con un campo obligatorio inválido
- **THEN** la API responde HTTP 400 con `ProblemDetails` y no crea la cuenta.

#### Scenario: Obtener perfil para autocompletar
- **WHEN** el pasajero autenticado consulta su sesión/perfil
- **THEN** recibe `firstNames`, `lastNames`, `documentType`, número de documento, celular y correo propios; `fullName` corresponde a nombres y apellidos y nunca se exponen estos campos en respuestas públicas.

#### Scenario: Inicio de sesión persistente opcional
- **WHEN** el pasajero inicia sesión con «Mantener la sesión iniciada» desmarcado o marcado
- **THEN** la sesión se guarda respectivamente en `sessionStorage` o `localStorage`; el vínculo de recuperación de contraseña no inicia un flujo de recuperación en este change y el botón de Google no se muestra.

### Requirement: Datos ampliados del viaje y mapa autenticado
El mapa SHALL presentar el plano y disponibilidad vigentes junto con el resumen del viaje, sin datos personales.

#### Scenario: Consultar mapa para elegir asientos
- **WHEN** un pasajero autenticado consulta `GET /api/v1/trips/{tripId}/seats`
- **THEN** recibe origen, destino, horarios locales, empresa, agencia o terminal, vehículo, precio por asiento, plano y estados vigentes; la API no incluye datos personales ni usa caché de búsqueda.

#### Scenario: Formatear nombre de vehículo sin duplicar modelo
- **WHEN** la interfaz o el PDF muestran un vehículo
- **THEN** presentan el nombre visible y solo agregan ` · <modelo>` si nombre y modelo difieren al comparar sin distinguir mayúsculas/minúsculas y normalizando espacios; nunca muestran el mismo nombre duplicado.

#### Scenario: Excluir viajes partidos o no programados de la búsqueda
- **WHEN** se busca por origen, destino y fecha
- **THEN** solo se devuelven viajes `Scheduled` cuya `DepartureAtUtc` sea posterior a la hora actual proporcionada por `TimeProvider`; una salida con hora menor o igual a ahora no aparece aunque su fecha local sea hoy.

#### Scenario: Consultar mapa sin sesión
- **WHEN** una solicitud al mapa no incluye autenticación válida
- **THEN** la API responde HTTP 401 con `ProblemDetails`.

### Requirement: Flujo de compra en cuatro pasos
La interfaz SHALL guiar al pasajero por Asientos, Datos del pasajero, Pago y Compra completa, conservando viaje y selección.

#### Scenario: Pasajero continúa desde el mapa
- **WHEN** el pasajero elige entre uno y diez asientos disponibles y continúa
- **THEN** el sistema crea el hold, guarda `reservationId` y `holdToken` solo en `sessionStorage` y abre Datos del pasajero mostrando el vencimiento del servidor.

#### Scenario: Disponibilidad cambia mientras el mapa está abierto
- **WHEN** el mapa permanece visible
- **THEN** la interfaz actualiza la disponibilidad cada quince segundos y después de recibir 409, no ofrece refresco manual y permite volver a resultados preservando filtros.

#### Scenario: Retener al continuar desde el resumen
- **WHEN** el pasajero selecciona uno o más asientos disponibles y pulsa «Continuar» en el resumen del viaje
- **THEN** la API crea el hold y la pantalla de datos muestra la cuenta regresiva; el mapa no crea holds al seleccionar asientos ni muestra acciones de liberar/continuar para un hold preexistente.

#### Scenario: Pasajero vuelve desde los datos al mapa
- **WHEN** pulsa Volver antes del pago
- **THEN** el hold se libera, el mapa vuelve a mostrar el estado transaccional y el token no se persiste en `localStorage`.

#### Scenario: Reconstruir el checkout tras F5
- **WHEN** el pasajero recarga Datos, Pago o Compra completa sin el estado de navegación de React
- **THEN** el frontend recupera la reserva del titular desde `GET /api/v1/me/reservations` y recompone los datos de viaje/pasajeros; no presenta «Retención no disponible» si el hold o la compra siguen vigentes.

### Requirement: Rechazar viajes no disponibles por hora o estado
La búsqueda, el hold y el pago online SHALL aceptar únicamente viajes `Scheduled` con `DepartureAtUtc` posterior al instante actual obtenido mediante `TimeProvider`.

#### Scenario: Búsqueda de viajes próximos
- **WHEN** una persona busca una fecha que incluye salidas anteriores a la hora actual local
- **THEN** los resultados omiten cualquier viaje con `DepartureAtUtc <= ahora` y cualquier viaje cuyo estado no sea `Scheduled`.

#### Scenario: Hold o pago intenta continuar con viaje partido
- **WHEN** se solicita un hold o se inicia un pago para un viaje partido/no disponible
- **THEN** el endpoint responde HTTP 409 con `ProblemDetails` y detalle «El viaje ya partió o no está disponible»; no crea el hold ni llama al gateway.

### Requirement: Navegación pasajero y stepper compartido
El flujo pasajero SHALL presentar una navegación persistente y un stepper único y consistente para las etapas de compra.

#### Scenario: Navegación entre búsqueda y viajes
- **WHEN** el pasajero navega en desktop o móvil
- **THEN** la barra superior permanece fija, marca la ruta activa, muestra avatar y menú de sesión; la navegación móvil llama «Mis viajes» y el pie presenta «© 2026 RutaAndina · Ayacucho, Perú» y sus enlaces.

#### Scenario: Consultar ayuda del pasajero
- **WHEN** el pasajero abre «Ayuda» desde la navegación de escritorio o móvil
- **THEN** navega a `/ayuda` y ve contenido informativo estático sobre cómo comprar, qué hacer si se rechaza el pago, la retención de 10 minutos y cómo descargar el pasaje, sin requerir autenticación ni llamar a un endpoint.

#### Scenario: Mostrar pasos de compra
- **WHEN** el pasajero está en una de las pantallas 05–08
- **THEN** un stepper compartido presenta Asientos, Pasajeros, Pago y Pasaje con indicadores completado/actual/pendiente y la ayuda contextual de la etapa; en 08 el encabezado es «¡Compra completa!» y los cuatro pasos aparecen completos.

### Requirement: Datos del titular y de cada pasajero
El sistema SHALL conservar datos de contacto y datos requeridos por asiento mientras el hold pertenezca al pasajero y siga vigente.

#### Scenario: Registrar datos distintos por asiento
- **WHEN** el pasajero completa Datos del pasajero para uno o más asientos
- **THEN** ingresa por asiento tipo y número de documento (DNI de ocho dígitos, CE o pasaporte), nombres y apellidos; además ingresa celular peruano obligatorio de nueve dígitos que empieza en 9 y correo obligatorio.

#### Scenario: Usar los datos de la cuenta
- **WHEN** el pasajero activa «Soy yo» en un asiento
- **THEN** el formulario prellena nombres, apellidos, tipo y número de documento, celular y correo de su perfil y permite editar los campos.

#### Scenario: Compartir nombre entre asientos
- **WHEN** el pasajero elige «Un nombre para todos»
- **THEN** los datos de pasajero se copian a cada asiento y siguen editables antes del pago.

#### Scenario: Mostrar controles de pasajero y contacto
- **WHEN** se abre Datos del pasajero
- **THEN** se muestran el subtítulo de coincidencia con el documento, modos «Un pasajero por asiento»/«Un solo nombre para todos», tarjeta por asiento con número/piso y toggle «Soy yo», campos de documento/nombres/apellidos y contacto con prefijo visual +51; no se promete el envío de correo.

#### Scenario: Consentimiento opcional de WhatsApp
- **WHEN** el pasajero marca el recordatorio por WhatsApp
- **THEN** se registra el consentimiento con su fecha UTC; si no lo marca, no se registra consentimiento ni se envía un mensaje en este change.

#### Scenario: Datos inválidos o hold vencido
- **WHEN** faltan datos obligatorios, un documento o celular no cumple formato, o el hold venció
- **THEN** la API responde HTTP 400 para datos inválidos o HTTP 409 para hold vencido y no inicia un pago.

#### Scenario: «Soy yo» completa todos los datos desde el perfil
- **WHEN** el pasajero activa el interruptor «Soy yo» en su primer asiento
- **THEN** se completan nombres, apellidos, tipo y número de documento, celular y correo desde su perfil; los valores permanecen editables.

### Requirement: Pago seguro con tarjeta vía Mercado Pago
El canal online SHALL aceptar tarjeta tokenizada por el Card Payment Brick de Mercado Pago y SHALL mantener los datos sensibles de tarjeta fuera de RutaAndina.

#### Scenario: Tokenizar y pagar con Card Payment Brick
- **WHEN** el pasajero confirma el pago de un hold vigente con al menos 30 segundos restantes
- **THEN** la pantalla carga `https://sdk.mercadopago.com/js/v2` solo en el paso 07, inicializa `new MercadoPago(publicKey, { locale: 'es-PE' })` y crea el Brick `cardPayment` embebido en la tarjeta «Pago» con `hidePaymentButton=true`; el botón propio «Pagar S/ X» invoca `getFormData()` para obtener un token nuevo, y envía solo `token`, `payment_method_id`, `issuer_id`, `installments`, `payer.email`, `payer.identification` y un `clientRequestId` nuevo al backend. El monto es PEN decimal y se calcula desde la reserva.

#### Scenario: Backend calcula el importe y crea una order
- **WHEN** el backend recibe los datos tokenizados y el `clientRequestId` de un hold válido
- **THEN** calcula el total consultando la reserva, ignora cualquier importe del cliente y crea una order Mercado Pago `type=online`, `processing_mode=automatic`, `capture_mode=automatic`, con importe PEN decimal, pago de tarjeta e idempotencia; ningún dato de tarjeta sin token se registra ni persiste.

#### Scenario: Montar y desmontar el Brick
- **WHEN** el pasajero entra o sale de pantalla 07
- **THEN** el SDK se carga una sola vez solo en esa pantalla y se desmonta la instancia del Brick al abandonarla; el SDK queda aislado en un módulo simulable desde Jest.

#### Scenario: Configuración pública del checkout
- **WHEN** el frontend prepara el checkout
- **THEN** obtiene únicamente la clave pública desde `GET /api/v1/payments/config`; el access token y el secreto de webhook solo se usan en backend y ninguna credencial real se incluye en bundle, respuestas, logs o archivos versionados.

#### Scenario: Falta tiempo o información para cobrar
- **WHEN** el hold tiene menos de 30 segundos, está vencido o faltan datos completos de pasajero/contacto
- **THEN** la API responde HTTP 409 con `ProblemDetails` y no solicita una order al proveedor.

#### Scenario: Proveedor rechaza o devuelve un error recuperable
- **WHEN** Mercado Pago devuelve `failed`/rechazado o un error recuperable
- **THEN** el pago queda `REJECTED` o `ERROR` con un mensaje seguro derivado de `status_detail`, el hold permanece hasta expirar y el pasajero puede corregir datos de tarjeta y volver a pagar; cada intento obtiene otro token con `getFormData()` y otro `clientRequestId`, sin reutilizar el token anterior.

#### Scenario: Mostrar confirmación de pago pendiente
- **WHEN** el pago queda `PENDING` mientras se consulta o reconcilia la order
- **THEN** se muestra el modal «Confirmando tu pago…» con el texto «Esto puede tardar unos segundos. Te avisaremos apenas Mercado Pago lo apruebe.» y no se permite duplicar el intento pendiente.

#### Scenario: Pago pendiente de procesamiento
- **WHEN** Mercado Pago devuelve `processing`/`in_process` o una respuesta cuyo resultado no es terminal
- **THEN** el pago permanece `PENDING`, no se confirma la reserva y su resultado se concilia mediante webhook firmado o consulta autenticada de la order.

#### Scenario: Acción 3DS requerida
- **WHEN** Mercado Pago devuelve un estado que requiere acción 3DS del pagador
- **THEN** el flujo actual no continúa, informa claramente que el método no está disponible y no confirma la reserva.

#### Scenario: Selección de resultado Fake
- **WHEN** `Payments:Provider=Fake` en Development o CI
- **THEN** se muestra el selector de prueba Aprobar/Rechazar/Error en vez del Brick y los casos no requieren conexión ni credenciales reales de Mercado Pago.

### Requirement: Confirmación atómica e idempotente de compra
Un pago aprobado SHALL confirmar la reserva y sus asientos, crear la venta digital, emitir un pasaje por asiento y persistir `OnlineSaleConfirmed` en Outbox dentro de la transacción PostgreSQL coordinada. El evento no SHALL contener documentos, correo ni datos de tarjeta; solo incluirá los datos mínimos de contacto para WhatsApp cuando el pasajero haya consentido.

#### Scenario: Pago aprobado
- **WHEN** la order está `processed` con `status_detail=accredited` para un hold válido
- **THEN** MI04 cambia reserva y asientos a `CONFIRMED`, MI05 registra venta digital, pago `APPROVED` y `OnlineSaleConfirmed`, y emite un pasaje `ISSUED` por asiento en una transacción PostgreSQL coordinada.

#### Scenario: Datos mínimos de WhatsApp con consentimiento
- **WHEN** el pago aprobado corresponde a una reserva cuyo titular aceptó el consentimiento WhatsApp y tiene celular
- **THEN** `OnlineSaleConfirmed` incluye de forma aditiva el primer nombre, celular, consentimiento y fecha UTC, origen, destino, salida, asientos y código de venta o reserva requeridos por la plantilla; no incluye DNI, correo ni datos de tarjeta.

#### Scenario: Pago aprobado sin consentimiento o sin celular
- **WHEN** el pago aprobado corresponde a una reserva sin consentimiento WhatsApp o sin celular
- **THEN** `OnlineSaleConfirmed` conserva los campos existentes y datos de viaje necesarios para el evento, omite nombre y celular para WhatsApp, y MI04/MI05 confirman la compra normalmente.

#### Scenario: Respuesta aprobada después de vencer el hold
- **WHEN** la order se aprueba después del vencimiento de la reserva
- **THEN** el sistema confirma solo si todos los asientos siguen libres; si alguno no está disponible, reembolsa la order, registra el resultado y responde HTTP 409 con mensaje comprensible.

#### Scenario: Dos intentos simultáneos para la misma reserva
- **WHEN** llegan solicitudes simultáneas de pago para el mismo hold
- **THEN** se procesa como máximo una order y no se crean pagos, ventas, confirmaciones, pasajes ni eventos Outbox duplicados.

#### Scenario: Reintento idempotente
- **WHEN** se repite el mismo `clientRequestId` para la misma reserva y pasajero
- **THEN** se devuelve el resultado ya registrado sin crear otra order ni efectos asociados.

### Requirement: Reconciliación firmada del resultado de Mercado Pago
El webhook SHALL validar la firma HMAC y consultar la order mediante credenciales del servidor antes de cambiar el estado local.

#### Scenario: Webhook firmado repetido o fuera de orden
- **WHEN** llega un webhook con `x-signature` y `x-request-id` válidos, `data.id` asociado a un intento local y el resultado ya fue procesado o está conciliándose
- **THEN** el backend valida el manifiesto `id:<data.id>;request-id:<x-request-id>;ts:<ts>;`, consulta `GET /v1/orders/{order_id}` con el access token y aplica el resultado idempotentemente por identificadores del proveedor; responde HTTP 200 sin duplicar efectos.

#### Scenario: Firma del webhook inválida o incompleta
- **WHEN** falta `x-signature`, `x-request-id`, `data.id` o la firma HMAC-SHA256 no coincide al compararla en tiempo constante
- **THEN** la API responde HTTP 401 y no consulta Mercado Pago ni cambia pago, reserva, asientos o pasajes.

#### Scenario: Webhook válido sin un intento local asociado
- **WHEN** el webhook tiene firma válida pero `data.id` no corresponde a un `ProviderPaymentId` local
- **THEN** el backend no confirma ni emite pasajes, no altera reservas y responde HTTP 200 después de descartar el evento de forma segura.

#### Scenario: Error consultando la order
- **WHEN** la firma es válida pero Mercado Pago no permite obtener la order o el estado no es verificable
- **THEN** el pago queda pendiente de reconciliación y no se confirma la reserva ni se emiten pasajes.

### Requirement: Expiración compatible con pagos pendientes
El proceso de expiración SHALL liberar holds vencidos salvo cuando un intento de pago siga en estado pendiente de resolución.

#### Scenario: Expirar hold sin pago pendiente
- **WHEN** vence un hold sin pago pendiente
- **THEN** pasa a `EXPIRED` y libera todos sus asientos.

#### Scenario: Hold con pago pendiente
- **WHEN** vence `expiresAtUtc` mientras existe un pago `PENDING` asociado a la reserva
- **THEN** el proceso de expiración no libera esos asientos hasta reconciliar el resultado; si queda aprobado, aplica la regla de aprobación tardía.

### Requirement: Pasajes digitales descargables
Una compra aprobada SHALL exponer pasajes y un PDF con un pasaje por página, reutilizando el formato visual y la privacidad de los pasajes existentes.

#### Scenario: Descargar pasajes propios
- **WHEN** el pasajero autenticado abre el PDF de su compra
- **THEN** recibe un PDF de una página por asiento con empresa, ruta, vehículo y modelo, horario de Lima, asiento y piso, pasajero, documento parcialmente enmascarado, monto, terminal y código; el QR contiene solo el código del pasaje. El nombre de modelo se añade al nombre visible solo cuando son distintos al comparar ignorando mayúsculas y espacios.

#### Scenario: Consultar QR SVG propio
- **WHEN** el propietario autenticado solicita `GET /api/v1/me/tickets/{code}/qr`
- **THEN** recibe `image/svg+xml` cuyo QR codifica únicamente el código del pasaje; un código ajeno o inexistente responde HTTP 404 con `ProblemDetails`.

#### Scenario: Mostrar compra completa
- **WHEN** una compra termina aprobada
- **THEN** muestra el stepper «¡Compra completa!» con cuatro pasos completos y el paso 4 «Pasaje · Descárgalo en PDF», «Listo, <nombre>. Tu viaje está confirmado» y «Muestra el código QR al abordar». Presenta una tarjeta-boleto por asiento con empresa, vehículo sin nombres duplicados, origen/destino y duración, pasajero, documento parcialmente oculto, fecha, embarque, asiento/piso, QR y código; «Descargar PDF» descarga los pasajes de la reserva e «Ir a mis viajes» navega al historial. No incluye promesas de correo ni acción de calendario.

#### Scenario: Consultar PDF de otra persona
- **WHEN** un pasajero solicita el PDF de una venta ajena o un código no propio
- **THEN** la API responde HTTP 404 con `ProblemDetails` sin revelar si el recurso existe.

### Requirement: Mis viajes del pasajero
El pasajero SHALL consultar únicamente sus reservas y pasajes digitales en estados próximos, pasados o cancelados.

#### Scenario: Consultar viajes propios
- **WHEN** un pasajero autenticado abre `GET /api/v1/me/reservations`
- **THEN** recibe sus viajes agrupados en Próximos, Pasados y Cancelados, con fechas, ruta, hora, empresa, asientos y códigos; un pendiente incluye su cuenta regresiva y «Completar pago», y un confirmado permite abrir el pasaje. El vehículo no repite el modelo cuando ambos nombres coinciden.

#### Scenario: Continuar hold propio pendiente
- **WHEN** el pasajero consulta un hold propio vigente
- **THEN** ve el tiempo restante y puede reanudar la captura de datos o el pago conservando el hold.

#### Scenario: Recargar datos, pago o pasaje
- **WHEN** el pasajero recarga las pantallas 06, 07 u 08 sin estado de navegación
- **THEN** la interfaz obtiene la reserva propia desde `GET /api/v1/me/reservations`, recompone el viaje, asientos y datos necesarios y continúa en la misma etapa sin mostrar «Retención no disponible»; si la reserva no es propia o no existe, mantiene el 404/estado seguro definido por el endpoint.

#### Scenario: Consultar viajes sin sesión o de otra cuenta
- **WHEN** no hay token válido o se intenta consultar un recurso perteneciente a otro pasajero
- **THEN** la API responde HTTP 401 o HTTP 404 con `ProblemDetails`, respectivamente, sin devolver datos personales.

### Requirement: Conservar el contexto del viaje durante el checkout
El frontend SHALL conservar el contexto público del viaje seleccionado y SHALL recuperar el hold vigente aunque falte el estado de navegación de React.

#### Scenario: Volver al mapa después de autenticarse o registrarse
- **WHEN** el pasajero inicia sesión o se registra desde la selección de un viaje y vuelve al mapa sin estado de navegación
- **THEN** el mapa recupera el viaje y la búsqueda guardados para ese `tripId`, y muestra su ruta, horario, empresa, vehículo y precio.

#### Scenario: Recargar la selección con contexto guardado
- **WHEN** el pasajero recarga la pantalla de asientos y existe contexto guardado para el viaje
- **THEN** el mapa conserva el resumen y calcula el total usando el precio de ese viaje.

#### Scenario: Recargar la selección sin contexto guardado
- **WHEN** el pasajero recarga la pantalla de asientos y no hay estado de navegación ni contexto guardado
- **THEN** el mapa de asientos sigue disponible, la interfaz no presenta un total `S/ 0.00` como si fuera válido y ofrece «Volver a los horarios».

#### Scenario: Recuperar un hold con viaje ausente
- **WHEN** el pasajero abre o recarga Datos del pasajero o Pago con un hold en el estado de navegación, pero sin datos del viaje
- **THEN** el frontend consulta las reservas del titular, restaura el hold vigente y completa el viaje desde el contexto público guardado cuando esté disponible; no muestra «No encontramos la retención activa» mientras el hold siga vigente.

#### Scenario: Limpiar contexto al cerrar o completar la compra
- **WHEN** el pasajero cierra sesión o llega a la compra completa con los pasajes emitidos
- **THEN** el frontend elimina todos los contextos de viaje guardados al cerrar sesión y elimina solo el contexto de ese viaje al emitir sus pasajes.

#### Scenario: Almacenamiento de sesión no disponible
- **WHEN** las políticas del navegador impiden leer o escribir `sessionStorage`
- **THEN** la aplicación continúa sin fallar y usa el estado de navegación o la recuperación disponible desde la API.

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
