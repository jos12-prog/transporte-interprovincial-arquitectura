# Proposal

## Why

La experiencia del pasajero (inicio, resultados, asientos, pago y Mis viajes) funciona, pero visualmente se percibe genérica: el inicio no transmite que RutaAndina es un servicio de Ayacucho hacia sus provincias, las tipografías de marca no se cargan (Plus Jakarta Sans e Inter caen a fuentes del sistema), `styles.css` usa neutros que contradicen `design/stitch/DESIGN.md`, las imágenes del buscador pesan hasta 1,1 MB y varias pantallas no se adaptan bien a anchos intermedios (ventana reducida en escritorio, tablet) ni a celulares pequeños.

Además, la interfaz de pasajero ofrece Lima como destino (lista de ciudades, ruta popular y destino por defecto), lo cual no corresponde al alcance del negocio: la plataforma opera **solo desde Ayacucho (Huamanga) hacia sus provincias** —Huanta, San Miguel, Cangallo, Vilcas Huamán, Puquio, Coracora, Huancapi y Querobamba—.

Este cambio es exclusivamente de presentación. Cubre la experiencia de **HU01** y **RF01–RF04** (búsqueda y resultados comparables), **HU04/HU06** y **RF05, RF08, RF09, RF11–RF13** (selección y retención de asiento), **HU09/HU44** y **RF07, RF10, RF13, RF14, RF18–RF21** (datos, pago, pasaje y Mis viajes). Se relaciona con **EQ-01** (rendimiento percibido de consulta), **EQ-05/EQ-06** (usabilidad y adaptabilidad), **RC12** y **RC15**, y **ADR-01/ADR-11**. No altera EQ-02 (concurrencia) ni EQ-03 (aislamiento), porque no toca backend ni contratos.

## What Changes

- **Alcance geográfico en la UI de pasajero:** se elimina Lima de la lista de ciudades, de las rutas populares y del destino por defecto (pasa a Huanta). La ruta popular Ayacucho → Lima se reemplaza por Ayacucho → Cangallo («Salidas diarias») con una imagen existente de `src/assets/search/`. Ningún texto, imagen, ejemplo ni mapa de códigos de ciudad del flujo pasajero menciona Lima como destino. El texto visible «hora de Lima» pasa a «hora de Perú»; las funciones `limaToday()`, `formatLima*()` y la zona `America/Lima` **no cambian**.
- **Inicio/búsqueda (`/pasajero`):** portada con identidad local (Huamanga y provincias), buscador protagonista con intercambio origen/destino, accesos rápidos de fecha (Hoy, Mañana), rutas populares, bloque informativo inicial (cómo comprar en 4 pasos, retención de 10 minutos, pago seguro, pasaje digital) y banner del próximo viaje existente.
- **Resultados:** tarjetas comparables más legibles (horario, duración, empresa, vehículo, precio, asientos libres), resumen de búsqueda editable, esqueletos sin saltos de layout y estado vacío útil.
- **Selección de asiento:** mapa más claro con leyenda, resumen fijo de selección en móvil (barra inferior) y panel lateral en escritorio; estados libre/seleccionado/retenido/ocupado con contraste accesible.
- **Datos y pago:** formularios en una columna en móvil, resumen de compra plegable, temporizador de retención visible y estados de carga/error del pago más claros, sin tocar la integración con Mercado Pago.
- **Mis viajes:** lista agrupada (Próximos, Pasados, Cancelados) con tarjetas tipo pasaje y acción principal evidente.
- **Sistema visual:** carga local de Plus Jakarta Sans e Inter, tokens de `DESIGN.md`/`_assets/app.css` llevados a `tailwind.config.ts` y `styles.css` (neutros verdosos, duraciones de movimiento), componentes reutilizables de pasajero y animaciones solo con CSS ligero (transform/opacity) respetando `prefers-reduced-motion`.
- **Adaptabilidad:** diseño mobile-first verificado a 360, 390, 768, 1024 y 1280 px, objetivos táctiles de al menos 44 px, sin desbordes horizontales y con navegación inferior móvil existente.
- **Peso de imágenes:** las fotos del buscador se cargan con dimensiones explícitas, `loading="lazy"` fuera del primer pantallazo y versiones recomprimidas (objetivo ≤ 250 KB cada una).

- **Ampliación (grupo 7 de tareas, cambia comportamiento):** descarga de pasajes por reserva agrupados por pasajero (`GET /api/v1/me/reservations/{reservationId}/tickets.pdf`, filtro opcional `?passenger=` con clave opaca, `passengerKey` aditivo en `GET /api/v1/me/reservations`), un solo botón «Descargar pasajes» en Pasaje emitido y en cada reserva confirmada de Mis viajes, tarjetas agrupadas por pasajero, barra fija con «Volver» y stepper compacto, asiento retenido descrito sin tiempo y ocultar «Piso 1» en vehículos de un piso.

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `trip-search`: presentación del inicio y de los resultados acotada a Ayacucho y sus provincias, información inicial y adaptabilidad.
- `online-payment`: presentación adaptable de selección de asiento, datos, pago, pasaje emitido y Mis viajes.

## Impact

- **Módulos:** presentación web de MI06 (búsqueda), MI04 (asientos y Mis viajes) y MI05 (pago). La ampliación del grupo 7 agrega en MI04 la regla de agrupamiento de pasajes por pasajero y una consulta del dueño en `IReservationsOnlinePaymentsApi` (aditiva), y en MI05 el caso de uso y endpoint del PDF por reserva reutilizando `ITicketPdfGenerator`. No cambian la emisión de pasajes, los PDF/QR existentes ni las reglas de reserva, retención o pago; MI05 no consulta tablas de MI04.
- **Frontend:** `src/frontend/src/pages/` de pasajero, `layouts/PassengerLayout.tsx`, `components/passenger/`, `components/seats/SeatLayoutView.tsx` (solo estilos, compartido con ventanilla sin cambiar su API), `styles.css`, `tailwind.config.ts`, `assets/search/`, `index.html`/`main.tsx` (fuentes) y las pruebas Jest afectadas.
- **Dependencias:** se agregan `@fontsource-variable/plus-jakarta-sans` y `@fontsource-variable/inter` (fuentes autoalojadas, sin llamadas a terceros en tiempo de ejecución). No se agregan librerías de animación ni de UI.
- **Fuera de alcance:** cambios de backend distintos del grupo 7, `DevelopmentDataSeeder.cs`, `docs/`, `AGENTS.md`, pantallas de personal (agencia, ventanilla, plataforma) y sus pruebas, login/registro, cambios de API o contratos, videos, imágenes nuevas pesadas y librerías de animación JS.
