# Tasks

> Cambio solo de presentación: no hay tareas de Domain, Application, Infrastructure ni API. No se tocan `src/backend`, `docs/` ni `AGENTS.md`.

## 1. Base visual

- [x] 1.1 Agregar `@fontsource-variable/plus-jakarta-sans` y `@fontsource-variable/inter`, importarlas en `main.tsx` y ajustar `fontFamily` en `tailwind.config.ts`; verificar que `npm run build` no hace solicitudes a dominios externos de fuentes.
- [x] 1.2 Alinear `styles.css` con los neutros de `DESIGN.md` (fondo `#F6F8F7`, texto `#111B19`), agregar `transitionDuration` y keyframes `fade-up`, `seat-pop`, `shimmer` en `tailwind.config.ts`, y extender el bloque `prefers-reduced-motion`; declarar en la configuración toda clase de color nueva.
- [x] 1.3 Recomprimir `src/assets/search/fondo.jpg`, `fondo-2.jpg` y `fondo-4.jpg` (≤ 1600 px, JPEG progresivo, ≤ 250 KB cada una) sin cambiar nombres; registrar pesos antes/después.

## 2. Alcance geográfico (sin Lima como destino)

- [x] 2.1 Crear `src/lib/passengerCatalog.ts` con una sola lista `CITIES` (Ayacucho, Huanta, San Miguel, Cangallo, Vilcas Huamán, Puquio, Coracora, Huancapi, Querobamba) usada para origen y destino, `DEFAULT_ORIGIN = 'Ayacucho'`, `DEFAULT_DESTINATION = 'Huanta'`, rutas populares y códigos de ciudad sin `LIM`; prueba Jest que asegure que `Lima` no está en `CITIES`, rutas ni códigos y que ambos valores por defecto pertenecen a `CITIES`.
- [x] 2.2 En `TripSearchPage.tsx` quitar `'Lima'` de `cities` (reemplazada por `CITIES` para origen y destino), reemplazar la ruta popular Ayacucho → Lima por Ayacucho → Cangallo («Salidas diarias», imagen existente de `src/assets/search/`) y usar por defecto origen `'Ayacucho'` y destino `'Huanta'`.
- [x] 2.3 En `PassengerCheckoutPages.tsx` usar los códigos de `passengerCatalog.ts`; cambiar el texto visible «hora de Lima» por «hora de Perú» en el flujo pasajero sin modificar `limaToday()`, `formatLima*()` ni `America/Lima`.
- [x] 2.4 Revisar textos, `alt`, placeholders y ejemplos del flujo pasajero para que ningún destino visible sea Lima.

## 3. Componentes de pasajero

- [x] 3.1 Crear `SearchForm` con origen y destino desde `CITIES`, intercambio, atajos Hoy/Mañana, bloqueo de envío si origen y destino coinciden y etiquetas accesibles; pruebas Jest/RTL de envío, atajos, origen igual a destino, ausencia de Lima en ambos selectores e intercambio Ayacucho ↔ Huanta (resultado Huanta → Ayacucho y envío con esos valores).
- [x] 3.2 Crear `TripCard` y `TripCardSkeleton` de igual altura, `PopularRouteCard`, `HowItWorks`, `TrustStrip`, `EmptyState` y `ErrorState`, con pruebas Jest/RTL.
- [x] 3.3 Crear `BookingSummary` (panel en `lg`, barra inferior fija con safe-area en móvil) y `HoldCountdown` presentacional que solo muestra la expiración recibida; probar formato de tiempo y estado expirado.
- [x] 3.4 Restilizar `CheckoutStepper` sin cambiar props y `SeatLayoutView` sin cambiar API (leyenda, contraste de estados, `seat-pop`); ejecutar pruebas de pasajero y de ventanilla.

## 4. Pantallas

- [x] 4.1 Rediseñar `PassengerLayout` (header fijo, nav activa, footer «© 2026 RutaAndina · Ayacucho, Perú», nav inferior móvil) conservando rutas y menú de sesión; actualizar `PassengerLayout.test.tsx`.
- [x] 4.2 Rediseñar `TripSearchPage`: portada Huamanga → provincias, buscador protagonista, rutas populares, información inicial (cómo comprar, retención 10 min, pago seguro, pasaje digital) y banner del próximo viaje existente, según `design/stitch/pasajero/03-inicio-busqueda/`.
- [x] 4.3 Rediseñar `TripResultsPage` con resumen editable, `TripCard`, esqueletos sin CLS y estados vacío/error, según `04-resultados/`.
- [x] 4.4 Rediseñar `SeatSelectionPage` con mapa, leyenda y `BookingSummary`, según `05-seleccion-asiento/`, sin cambiar las llamadas a `createReservationHold` ni `getTripSeatMap`.
- [x] 4.5 Rediseñar `PassengerDetailsPage`, `PaymentPage` y `PassengerPurchaseCompletePage` (formularios responsivos, resumen plegable, `HoldCountdown`, estados del pago, pasaje tipo ticket) según `06`–`08`, sin cambiar la integración de Mercado Pago ni las llamadas a la API.
- [x] 4.6 Rediseñar `PassengerTripsPage` con grupos Próximos/Pasados/Cancelados y tarjetas tipo pasaje según `09-mis-viajes/`; restilizar `PassengerHelpPage`.

## 5. Pruebas

- [x] 5.1 Cambiar a `Huanta` los fixtures y URLs que usan `Lima` como destino en `TripSearchPages.test.tsx`, `SeatSelectionPage.test.tsx` y `PassengerTripsPage.test.tsx`; actualizar las pruebas rotas por textos o estructura priorizando consultas por rol y etiqueta.
- [x] 5.2 Agregar pruebas Jest/RTL para componentes nuevos y estados (carga, vacío, error, expirado) hasta que la cobertura global de Jest sea ≥ 80 %.
- [x] 5.3 Verificar manualmente la adaptabilidad en 360, 390, 768, 1024 y 1280 px y al redimensionar la ventana: sin scroll horizontal, objetivos táctiles ≥ 44 px, foco visible y `prefers-reduced-motion`.

## 6. Verificación final

- [x] 6.1 Ejecutar `npm run build`, `npx jest --coverage` (≥ 80 % global), `dotnet build` (sin cambios en backend) y `openspec validate --all --strict`; resolver fallos antes de cerrar el change. Sin commit hasta aprobación.

## 7. Pasajes por reserva y ajustes del flujo (cambian comportamiento)

### Application (MI04 Reservations)

- [x] 7.1 Crear en MI04 la regla pura de agrupamiento de pasajes por pasajero: clave natural = tipo + número de documento normalizados (sin espacios, mayúsculas); si no hay documento, nombres + apellidos normalizados (sin acentos, espacios colapsados, mayúsculas). La clave pública del grupo (`passengerKey`) es el `ReservationSeatId` menor del grupo en formato `N`, opaca y sin datos personales. Pruebas Unit: mismo documento con distinto formato agrupa, documentos distintos separan, sin documento agrupa por nombres, orden de asientos ascendente y clave estable.

### Infrastructure / contratos

- [x] 7.2 Agregar `PassengerKey` a `OnlinePassengerTicketSummary` (cambio aditivo) calculado con la regla 7.1 en `GetPassengerReservationsAsync`.
- [x] 7.3 Agregar a `IReservationsOnlinePaymentsApi` una consulta del dueño que devuelva, para una reserva digital propia, los pasajes emitidos con asiento, piso, código, datos del pasajero y `PassengerKey`; una reserva ajena, inexistente o sin pasajes emitidos devuelve `null`.

### Application y Presentation (MI05 SalesPayments)

- [x] 7.4 Crear `GetReservationTicketsPdfUseCase`: obtiene la reserva propia (7.3) y los datos de la venta digital, agrupa por `PassengerKey`, filtra por `passenger` si llega (clave desconocida → no encontrado) y genera una página A5 por pasajero con sus datos (documento enmascarado como hoy), el viaje y un QR por asiento rotulado «Asiento N»; el QR contiene solo el código del pasaje. Nombre de archivo: `<código>.pdf`, o `<código>-<nombre-normalizado>.pdf` cuando el PDF es de un solo pasajero (ASCII, minúsculas, guiones). Reutiliza `ITicketPdfGenerator`/QuestPDF con `Fonts.Lato`; no cambia la emisión ni los PDF/QR existentes. Pruebas Unit del caso de uso (filtro, clave desconocida, nombre de archivo).
- [x] 7.5 Exponer `GET /api/v1/me/reservations/{reservationId}/tickets.pdf?passenger=<clave>` en `OnlinePaymentsController` (rol `passenger`): 200 `application/pdf`; ajena/inexistente/clave desconocida → 404 con `Problem()`; documentación Swagger en español.
- [x] 7.6 Integration (Testcontainers): dueño 200 `application/pdf` con una página por pasajero; otra cuenta 404 `application/problem+json`; `?passenger=` devuelve solo ese pasajero (una página) y su nombre de archivo; el PDF no contiene el documento sin enmascarar.
- [x] 7.7 Agregar a `tests/postman/RutaAndina-Sprint2.postman_collection.json`, en «Pagos digitales (passenger)» después de P10 (antes de las solicitudes que desactivan datos), la solicitud del PDF por reserva con pruebas de estado 200, `application/pdf` y `%PDF`; validar el JSON.

### Frontend

- [x] 7.8 Agregar `downloadReservationTicketsPdf(reservationId, passengerKey?)` en `src/api/reservations.ts` y el tipo `passengerKey`; en Pasaje emitido un solo botón «Descargar pasajes» y en Mis viajes uno por reserva confirmada, sin botones por pasajero ni por asiento: con un pasajero descarga un PDF; con varios descarga automáticamente un PDF por pasajero (`?passenger=`) uno tras otro con una pausa breve. Tarjetas del pasaje emitido agrupadas por pasajero: «Nombre · Asientos 1, 3 y 4». Pruebas Jest/RTL de agrupamiento, texto de asientos y una/varias descargas.
- [x] 7.9 En asientos, datos y pago se mantiene arriba el stepper grande con la ayuda de cada etapa (como antes); una barra compacta fija bajo el header con «Volver» y el stepper compacto (en celular solo «Volver» y «Paso X de 4») aparece solo cuando el stepper grande sale de la pantalla al bajar (IntersectionObserver) y desaparece al volver arriba. Pruebas Jest/RTL de visibilidad y del texto compacto.
- [x] 7.10 Leyenda y estado de asiento retenido: «Retenido · otra persona lo está pagando», sin mencionar tiempo, también en el nombre accesible del asiento (compartido con ventanilla) y en el aviso de asientos retenidos de la selección. Actualizar pruebas.
- [x] 7.11 Ocultar «Piso 1» (pestañas, encabezados y textos de asiento) cuando el vehículo tiene un solo piso. Pruebas Jest/RTL de uno y dos pisos.

### Verificación

- [x] 7.12 Ejecutar `dotnet build`, Unit, Integration del PDF por reserva, `npm run build`, Jest con cobertura y `openspec validate --all --strict`. Sin commit.

## 8. Correcciones con revisión en el navegador

- [x] 8.1 Barra compacta (corrige 7.9): conectar el `IntersectionObserver` también en Asientos, Pago y Pasaje emitido (revisar ref no asignado o stepper distinto); en Pasaje emitido la barra muestra los 4 pasos completos y «Ir a mis viajes» en lugar de «Volver». Pruebas Jest/RTL por pantalla.
- [x] 8.2 Backend (MI04): `PUT /api/v1/reservations/{id}/passengers` responde `Problem()` 400 con `detail` en español por campo (p. ej. «El DNI debe tener 8 dígitos.») en lugar del mensaje de la excepción; ningún 400 de este endpoint expone texto técnico en inglés ni «(Parameter '…')». Pruebas Unit del mapeo e Integration del 400.
- [x] 8.3 Frontend: validación en el cliente antes de enviar con las mismas reglas del backend (DNI 8 dígitos numéricos, `maxLength` 8, `inputMode="numeric"`; CE/pasaporte sin espacios y hasta 32 caracteres; nombres y apellidos obligatorios; celular de 9 dígitos que empieza en 9; correo válido), mensaje en español bajo cada campo con borde rojo y `aria-invalid`/`aria-describedby`; al presionar «Ir a pagar» con errores no envía y hace scroll y foco al primer campo inválido. Si el servidor responde 400, se muestra un mensaje en español junto al formulario (nunca el texto técnico) y se hace scroll hacia él. Pruebas Jest/RTL.
- [x] 8.4 Pasaje emitido (corrige 4.5): en tarjetas con varios asientos, los QR van en una franja inferior en grilla de 2–3 columnas, cada uno con «Asiento N» y su código; con un solo asiento se mantiene la columna lateral. Pruebas Jest/RTL.
- [x] 8.5 Mis viajes (corrige 4.6): sin barra de scroll visible junto a las pestañas Próximos/Pasados/Cancelados; si hay overflow horizontal en celular, ocultarla visualmente (`scrollbar-width: none` y equivalente WebKit).
- [x] 8.6 PDF (`GenerateGrouped` y el PDF digital individual del pasajero): «(hora de Lima)» pasa a «(hora de Perú)»; ajustar pruebas que lo verifiquen.
- [x] 8.7 Revisar en el navegador Asientos, Pasajeros, Pago, Pasaje emitido y Mis viajes; ejecutar `dotnet build`, Unit, Integration afectados, `npm run build`, Jest con cobertura y `openspec validate --all --strict`. Sin commit.

## 9. Cierre: mensajes en español y revisión de anchos

- [x] 9.1 Backend (MI04): los endpoints de reservas del pasajero (crear hold, mapa de asientos, liberar hold y 404/409 de `PUT /api/v1/reservations/{id}/passengers`) responden `Problem()` con `title` y `detail` en español, sin `exception.Message` en inglés; los mensajes de las excepciones de aplicación de esos casos de uso pasan a español. Pruebas Unit de los mensajes e Integration de los 400/404/409.
- [x] 9.2 PDF de ventanilla: «(hora de Lima)» pasa a «(hora de Perú)».
- [x] 9.3 Frontend: el flujo pasajero nunca muestra un mensaje técnico en inglés del servidor (hold, mapa de asientos, datos, pago, Mis viajes): se usa el `detail` solo si está en español y, si no, un mensaje en español por contexto. Pruebas Jest.
- [x] 9.4 Mis viajes: las pestañas Próximos, Pasados y Cancelados caben completas a 375 px sin desplazamiento. Prueba Jest/RTL de estructura.
- [x] 9.5 Ejecutar `dotnet build`, Unit, Integration completo, `npm run build`, Jest con cobertura, `openspec validate --all --strict` y Newman si el entorno lo permite. Sin commit.
