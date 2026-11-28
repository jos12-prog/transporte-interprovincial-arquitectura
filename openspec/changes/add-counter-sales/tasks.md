# Tasks

## 1. Domain — MI04 y MI05

- [ ] 1.1 Extender `Reservation` con canal `Digital`/`Counter`, fábrica explícita para reserva digital y para reserva Counter nacida `Confirmed`, token/expiración nullable solo para Counter y transiciones permitidas; verificar con xUnit las transiciones Counter y que los holds digitales conservan sus invariantes.
- [ ] 1.2 Añadir `TripSeat.Confirm()` directo desde `Available`, datos de pasajero por `ReservationSeat` y entidad `Ticket` `Issued` por asiento con código único; verificar estados y validaciones de DNI/celular con pruebas de dominio.
- [ ] 1.3 Crear modelo de dominio MI05 para venta, método/estado/montos del pago y cálculo de total/vuelto; verificar xUnit Cash, Yape/Plin, POS, importe insuficiente, códigos inválidos e importes PEN.

## 2. Application — contratos y casos de uso

- [ ] 2.1 Definir contratos y requests/results para venta, salidas y operaciones propias; el caso de uso dependerá de interfaces de MI05 y del contrato público MI04 en `Shared.Contracts`, sin referencias a EF ni entidades concretas ajenas.
- [ ] 2.2 Implementar `CreateCounterSaleUseCase` con validación de GUID `clientRequestId`, 1–10 asientos, pasajero por asiento, total desde el precio snapshot de `Trip`, método de pago y alcance de agencia; cubrir éxitos, errores y reintentos con pruebas xUnit de aplicación.
- [ ] 2.3 Implementar consultas de salidas y Mis operaciones con fecha `America/Lima`, usuario actual, filtros y totales sin exponer PII no autorizada; verificar filtros, fecha omitida, próxima salida y aislamiento por agente con pruebas xUnit.

## 3. Infrastructure — persistencia y coordinación

- [ ] 3.1 Configurar MI04 para canal, pasajeros, tickets y transiciones, preservar `UX_reservation_seats_active_trip_seat` y crear migración del esquema `reservations`; verificar modelo EF, índice parcial y migración con Integration/Testcontainers.
- [ ] 3.2 Configurar MI05 (`sales`, `payments`, `outbox_messages` JSONB, secuencias de códigos e índices únicos de venta/idempotencia), agregar `SalesPaymentsDesignTimeFactory` y migración del esquema `sales_payments`; verificar claves, secuencias y modelo con pruebas Integration.
- [ ] 3.3 Implementar repositorios de MI05 y `CounterSaleTransactionCoordinator` en Host: misma conexión y `DbTransaction` para ambos contextos, lock del viaje y luego `SELECT ... FOR UPDATE` de asientos; verificar rollback y atomicidad de reserva, venta, pago, tickets y Outbox en Integration.
- [ ] 3.4 Implementar `IReservationsApi` para confirmar en MI04 la reserva Counter y sus asientos dentro de la transacción compartida; verificar 409 ante asiento `Held`/`Confirmed`, protección del índice parcial y ausencia de cambios parciales.
- [ ] 3.5 Fijar QuestPDF y QRCoder en `Directory.Packages.props`, configurar la licencia Community, modificar `src/backend/Host/Dockerfile` para instalar `fonts-dejavu-core` y usar DejaVu Sans; generar PDF de una página por ticket con QR solo del código y verificar con prueba Integration `%PDF` y una página por ticket. La verificación dentro del contenedor Docker la ejecuta el usuario y se registra en la evidencia (tarea 6.4).
- [ ] 3.6 Registrar servicios, coordinador y migraciones MI04/MI05 en el arranque de Development; verificar inicio con migraciones aplicadas y seed actual intacto mediante Integration.

## 4. Presentation — API staff

- [ ] 4.1 Exponer salidas, crear venta, listar/detallar operaciones y descargar PDF bajo `/api/v1/staff/agencies/{agencyId}/...`; aplicar `AgencyScope` y roles `agent`/`agency_admin`, documentar en Swagger y responder errores 400/403/404/409 con `ProblemDetails`.
- [ ] 4.2 Agregar pruebas Integration de endpoints: sin token → 401; `super_admin` o agencia ajena → 403; venta/PDF de otro agente → 404; viaje inexistente → 404; 400 de validación y 409 de viaje cancelado/partido; verificar que endpoints públicos no exponen PII.

## 5. Frontend — ventanilla

- [ ] 5.1 Añadir al `StaffShell` navegación de agente Ventanilla/Nueva venta/Mis operaciones con estado activo y agencia asignada en el selector superior; verificar rutas protegidas y selección de agencia con Jest/RTL.
- [ ] 5.2 Crear panel de ventanilla con fecha por defecto hoy en Lima, filtro destino, tabla de salidas, ocupación/libres, estados Partió/Cancelado, KPIs y F2; mostrar el nombre registrado del vehículo (p. ej. “Toyota Avanza”) y su modelo. Las acciones de fila serán botones visibles con ícono y color, sin menú “⋯”; la barra lateral marcará la opción activa conforme a `design/stitch/agente/01-panel-ventanilla`. Conectar API real y cubrir carga, vacío, filtros y salida no vendible con Jest/RTL.
- [ ] 5.3 Crear pantalla de venta con `SeatLayoutView` compartido, actualización del mapa cada 10 s y formularios por asiento para DNI/nombres/apellidos/celular; mostrar el nombre registrado del vehículo (p. ej. “Toyota Avanza”) y su modelo, y marcar la opción activa de la barra lateral conforme a `design/stitch/agente/02-venta-asientos`; cubrir mapa actualizado, validaciones y selección máxima de diez con Jest/RTL.
- [ ] 5.4 Implementar cobro Cash/Yape-Plin/POS, vuelto, F9, cancelación Esc y resultado emitido con códigos; abrir/imprimir PDF, botón WhatsApp deshabilitado con “Disponible próximamente” y F2 para nueva venta; marcar la opción activa de la barra lateral conforme a `design/stitch/agente/03-cobro-emision` y cubrir los estados con Jest/RTL.
- [ ] 5.5 Crear Mis operaciones con fecha, filtros de estado/método, solo ventas propias, detalle y totales diarios; las acciones de fila serán botones visibles con ícono y color, sin menú “⋯”, y la barra lateral marcará la opción activa conforme a `design/stitch/agente/04-operaciones-del-dia`; cubrir filtros, permisos y formato `es-PE`/`America/Lima` con Jest/RTL.

## 6. Tests, colección y evidencia

- [ ] 6.1 Completar Integration/Testcontainers: venta exitosa; asiento retenido → 409; dos ventas paralelas mismo asiento → una sola confirmación; sin token → 401; `super_admin` o agencia ajena → 403; venta/PDF de otro agente → 404; viaje partido → 409; mismo `clientRequestId` → misma venta; PDF `%PDF` con una página por pasajero; cancelación de viaje con venta → rechazada; y Outbox sin PII.
- [ ] 6.2 Agregar Jest API contra HTTP real para venta, 400, 403, 404, 409, operaciones propias e `application/pdf`; verificar request idempotente no duplica la venta.
- [ ] 6.3 Agregar solicitudes y aserciones a `RutaAndina-Sprint2.postman_collection.json` para venta, conflictos, alcance, operaciones y PDF; documentar orden/variables en `tests/postman/README.md` y verificar JSON válido.
- [ ] 6.4 Añadir sección `add-counter-sales` a `docs/evidencias/README.md` con requisitos, comandos y enlaces a resultados, dejando resultados sin ejecutar como pendientes; el usuario ejecuta `docker compose up --build`, descarga un PDF de venta desde la API en el contenedor y guarda una captura en `docs/evidencias/capturas/`; registrar allí el resultado y enlace de la captura, y verificar enlaces/rutas.
- [ ] 6.5 Ejecutar `dotnet build`, `dotnet test`, `npm run build`, Jest frontend/API, Newman y `openspec validate --all --strict`; corregir fallos y registrar resultados antes de cerrar el change.
