# Design

## Context

Ver `proposal.md` para la motivación y `specs/` para los contratos observables. El flujo pasajero vive en `src/frontend/src`:

| Ruta | Página | Referencia de diseño |
|---|---|---|
| `/pasajero` | `pages/TripSearchPage.tsx` | `design/stitch/pasajero/03-inicio-busqueda/` |
| `/pasajero/resultados` | `pages/TripResultsPage.tsx` | `design/stitch/pasajero/04-resultados/` |
| `/pasajero/viajes/:tripId/asientos` | `pages/SeatSelectionPage.tsx` + `components/seats/SeatLayoutView.tsx` | `design/stitch/pasajero/05-seleccion-asiento/` |
| `/pasajero/reservas/:id/pasajeros` · `pago` · `emitido` | `pages/PassengerCheckoutPages.tsx` | `06-datos-pasajeros/`, `07-pago/`, `08-pasaje-emitido/` |
| `/pasajero/pasajes` | `pages/PassengerTripsPage.tsx` | `09-mis-viajes/`, `10-detalle-reserva/` |
| layout | `layouts/PassengerLayout.tsx` (header, nav, footer y nav inferior en línea) | `design/stitch/DESIGN.md` |

Hallazgos de la exploración:

- `tailwind.config.ts` ya define paleta `primary/accent/neutral/success/danger/warning`, radios, sombras y curvas `brand-out`, `brand-in-out`, `drawer`; no define duraciones. `styles.css` fija colores slate (`#0f172a` sobre `#f8fafc`) que contradicen los neutros verdosos de `DESIGN.md`.
- Ninguna fuente de marca se carga: `index.html` no enlaza fuentes y no hay `@fontsource`.
- `src/assets/search/`: `fondo.jpg` (1,01 MB), `fondo-2.jpg` (1,07 MB, usado por la tarjeta de Lima), `fondo-3.jpg` (189 KB), `fondo-4.jpg` (655 KB).
- Lima aparece como destino en `TripSearchPage.tsx` (L13 `cities`, L15 `popularRoutes`, L25 estado inicial), en el mapa de códigos de `PassengerCheckoutPages.tsx` (L52 `Lima: 'LIM'`) y en fixtures de `TripSearchPages.test.tsx`, `SeatSelectionPage.test.tsx` y `PassengerTripsPage.test.tsx`. El resto de apariciones son zona horaria y se conservan.
- `_assets/app.css` define keyframes (`pop`, `badge`, `fade`, `rise`, `sk`) que no se portaron al frontend.
- Jest no tiene `coverageThreshold`; `package.json` no tiene script de cobertura.

## Goals / Non-Goals

**Goals:**

- Que el pasajero entienda en el primer pantallazo qué es RutaAndina (Huamanga → provincias), cómo comprar y que puede buscar de inmediato.
- Consistencia con `DESIGN.md` y `_assets/app.css`, con una identidad andina sobria (no plantilla genérica): tipografía de marca, verde profundo y acento ámbar, ritmos de 8 px, fotografías reales recortadas con intención.
- Adaptabilidad real de 320 px a 1440 px y fluidez al redimensionar la ventana.
- Accesibilidad AA: contraste, foco visible, nombres accesibles, objetivos táctiles ≥ 44 px, `prefers-reduced-motion`.
- Mantener intactos API, contratos, lógica de reserva/pago y las funciones de zona horaria.

**Non-Goals:**

- Cambiar backend, seed, endpoints, DTOs o reglas de negocio.
- Rediseñar login/registro o pantallas del personal.
- Agregar librerías de animación (Motion), toasts (Sonner) u otras dependencias de UI.

## Decisions

### 1. Alcance geográfico como constante de presentación

- Existen viajes de ida y de regreso (por ejemplo Huanta → Ayacucho). Origen y destino se eligen de **una sola lista**.
- Se crea `src/frontend/src/lib/passengerCatalog.ts` con `CITIES = ['Ayacucho','Huanta','San Miguel','Cangallo','Vilcas Huamán','Puquio','Coracora','Huancapi','Querobamba']`, `DEFAULT_ORIGIN = 'Ayacucho'`, `DEFAULT_DESTINATION = 'Huanta'`, las rutas populares y los códigos cortos de ciudad (sin `LIM`). Los selectores de origen y destino usan `CITIES`. `TripSearchPage` y `PassengerCheckoutPages` lo consumen; así una sola fuente evita que Lima reaparezca.
- El botón intercambiar permuta origen y destino dentro de `CITIES` (Ayacucho ↔ Huanta queda Huanta → Ayacucho). Si origen y destino coinciden, el envío se bloquea con un mensaje en español; es validación de formulario, no regla de negocio nueva.
- Las rutas populares quedan: Ayacucho → Huanta, Ayacucho → Cangallo («Salidas diarias», imagen existente), Ayacucho → San Miguel y Ayacucho → Puquio. Valores por defecto: origen Ayacucho, destino Huanta.
- La búsqueda sigue enviando el texto de ciudad que hoy envía; no se valida ni filtra en el cliente lo que el backend acepta (no es regla de negocio nueva, es solo la lista ofrecida).
- `limaToday()`, `formatLima*()`, `limaDateKey` y `America/Lima` no se renombran. Solo el texto visible «hora de Lima» pasa a «hora de Perú».

### 2. Sistema visual

- **Fuentes:** `@fontsource-variable/plus-jakarta-sans` y `@fontsource-variable/inter` importadas en `main.tsx` (solo subconjunto latino, `font-display: swap`). Autoalojadas: no hay solicitudes a Google Fonts ni rastreo de terceros.
- **Tokens:** `styles.css` adopta `neutral-50 #F6F8F7` de fondo y `neutral-900 #111B19` de texto. `tailwind.config.ts` agrega `transitionDuration` (`press 160ms`, `fast 150ms`, `base 200ms`, `modal 250ms`, `drawer 420ms`) y keyframes `fade-up`, `seat-pop`, `shimmer` portados de `_assets/app.css`. Toda clase de color nueva se declara en la configuración.
- **Movimiento:** solo `transform` y `opacity`, curvas de marca, nunca `transition: all` ni `ease-in`; presión `scale(.97)`; hover solo bajo `(hover:hover) and (pointer:fine)`; entrada escalonada corta (≤ 60 ms entre elementos, ≤ 400 ms total) en el inicio y resultados; todo se desactiva o suaviza con `prefers-reduced-motion`.
- **Anti-plantilla:** se evitan degradados morados, glassmorphism y tarjetas idénticas en rejilla de tres; el inicio usa una composición asimétrica (titular editorial + buscador superpuesto a la foto) y tipografía con tracking ajustado, cifras tabulares en precios y horarios.

### 3. Componentes reutilizables de pasajero (`src/components/passenger/`)

- `SearchForm` (origen y destino desde `CITIES`, fecha con atajos Hoy/Mañana, botón intercambiar, envío). Reutilizado en inicio y en el resumen editable de resultados.
- `TripCard` y `TripCardSkeleton` (mismas dimensiones para evitar CLS).
- `HowItWorks` (4 pasos) y `TrustStrip` (retención 10 min, pago seguro, pasaje digital, soporte local) como información inicial.
- `PopularRouteCard` con imagen `aspect-ratio` fijo, `width/height` explícitos y `loading="lazy"` salvo la primera.
- `BookingSummary` (panel lateral en `lg`, barra inferior fija en móvil con `env(safe-area-inset-bottom)`), usado en asientos, datos y pago.
- `HoldCountdown` solo presentacional: recibe la fecha de expiración que ya entrega la API; no calcula ni extiende la retención.
- `EmptyState` y `ErrorState` con acción de recuperación.
- `CheckoutStepper` existente se restiliza sin cambiar sus props.
- `SeatLayoutView` (compartido con ventanilla) solo cambia clases visuales y leyenda; su API y comportamiento no cambian, por lo que las pruebas de ventanilla deben seguir pasando.

### 4. Adaptabilidad

- Mobile-first con breakpoints Tailwind (`sm 640`, `md 768`, `lg 1024`, `xl 1280`); contenedor `max-w-container` y gutter `page-gutter`. Tipografía de titulares con `clamp()`.
- Asientos: en `< lg` el mapa ocupa todo el ancho con desplazamiento horizontal contenido si el modelo es ancho, y el resumen es barra inferior; en `lg` dos columnas.
- Formularios de pasajeros/pago: una columna en móvil, dos en `md` para campos cortos.
- Se verifica a 360, 390, 768, 1024 y 1280 px y redimensionando la ventana, sin scroll horizontal del documento.

### 5. Imágenes livianas

- Se recomprimen in situ `fondo.jpg`, `fondo-2.jpg` y `fondo-4.jpg` a JPEG progresivo de 1600 px de ancho máximo y calidad ~72 usando el codificador de .NET disponible en Windows (sin dependencias nuevas). Objetivo ≤ 250 KB cada una. Se mantienen los nombres para no romper imports.
- La imagen de Cangallo reutiliza una existente (`fondo-2.jpg`, que deja de representar a Lima).
- Ninguna imagen ni video nuevo.

### 6. Seguridad y calidad

- No se usa `dangerouslySetInnerHTML`; todo texto dinámico (ruta, nombres, códigos) se renderiza como texto React.
- No se guardan datos personales nuevos en `localStorage`/`sessionStorage`; se reutilizan `holdSession` y `tripContextSession` existentes sin cambios.
- La integración de Mercado Pago (brick, configuración, reintentos) no cambia; solo su contenedor visual.
- No se agregan URLs externas en tiempo de ejecución (fuentes autoalojadas).

## Risks / Trade-offs

- **Pruebas por texto/estructura:** el rediseño rompe consultas de Jest basadas en texto; se actualizan priorizando `getByRole`/`getByLabelText` para que sean más robustas.
- **`SeatLayoutView` compartido:** un cambio visual afecta ventanilla; se limita a clases y se ejecutan sus pruebas.
- **Recompresión de imágenes:** pérdida de calidad leve a cambio de ~80 % menos peso.
- **Nuevas dependencias de fuentes:** +~60 KB woff2 en caché; aceptable frente a la mejora de identidad.

## Open Questions

- ¿Se agrega `coverageThreshold` global de 80 % en `jest.config.cjs`? Propuesta: **no** forzarlo en CI (igual que el change anterior) y verificarlo manualmente con `jest --coverage` en la tarea final.

## Ampliación: pasajes por reserva (grupo 7)

### 7. Agrupamiento y clave opaca

- La regla vive solo en MI04 (función pura de aplicación): clave natural = tipo + número de documento normalizados; sin documento, nombres + apellidos sin acentos, espacios colapsados y en mayúsculas. La clave pública `passengerKey` es el `ReservationSeatId` menor del grupo (formato `N`).
- Se descarta usar el documento o el nombre en `?passenger=`: quedaría en logs, historial y proxies. La clave opaca no revela datos personales y solo tiene sentido dentro de la reserva del dueño.
- `OnlinePassengerTicketSummary` gana `PassengerKey` (aditivo); el frontend agrupa por esa clave y no reimplementa la regla.

### 8. PDF por reserva

- MI05 expone `GET /api/v1/me/reservations/{reservationId}/tickets.pdf` en `OnlinePaymentsController` (`[Authorize(Roles = "passenger")]`). `GetReservationTicketsPdfUseCase` obtiene vía contrato de MI04 la reserva propia con pasajes emitidos y datos por asiento, y de su propio repositorio la venta digital (código, empresa, terminal). Sin reserva propia, sin pasajes o con clave desconocida → 404 `Problem()` (misma respuesta para no revelar existencia).
- `ITicketPdfGenerator` gana un método nuevo para el PDF agrupado (A5, `Fonts.Lato`, una página por pasajero, QR PNG por asiento con solo el código del pasaje, rotulado «Asiento N», piso solo si el vehículo tiene dos pisos, documento enmascarado). Los métodos existentes no cambian.
- Nombre del archivo: `<código>.pdf` o `<código>-<nombre>.pdf` (ASCII, minúsculas, guiones) cuando hay un solo pasajero; se sanea para `Content-Disposition`.

### 9. Descarga en el frontend

- Un pasajero → una descarga sin `?passenger=`. Varios → una descarga por `passengerKey`, secuencial con una pausa de ~700 ms para que el navegador no las bloquee; cada `objectURL` se revoca tras iniciar la descarga.
- Pasaje emitido: un solo botón; Mis viajes: un botón por reserva confirmada. Sin botones por asiento o pasajero.

### 10. Ajustes de flujo

- El stepper grande con la ayuda de la etapa se mantiene arriba (spec de navegación). Un `IntersectionObserver` sobre el stepper (con `rootMargin` que descuenta el header) muestra una barra compacta fija bajo el header (`top-16`, `z` menor que el header) solo cuando el stepper sale de la pantalla; sin soporte de `IntersectionObserver` la barra no aparece y el stepper grande sigue disponible. En móvil la barra muestra «Volver» + «Paso X de 4». La barra fija no ocupa espacio en el flujo (sin saltos de layout) y su aparición usa solo opacidad/transform respetando reduced-motion.
- Asiento retenido: «Retenido · otra persona lo está pagando» sin tiempo, también en el nombre accesible de `SeatLayoutView` (compartido con ventanilla).
- Vehículos de un piso: no se muestra «Piso 1» en pestañas, encabezados ni textos de asiento.
