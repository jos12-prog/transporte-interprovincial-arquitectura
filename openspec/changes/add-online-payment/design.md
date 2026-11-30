# Diseño: pagos online con Mercado Pago

## Contexto

Ver `proposal.md` y los contratos `specs/online-payment/spec.md` y `specs/seat-hold-reservation/spec.md`. MI04 crea holds digitales y MI05 registra pagos presenciales; el Host ya demuestra coordinación de contextos MI04/MI05 en `CounterSaleTransactionCoordinator`. El flujo digital reutiliza esas bases sin cruzar límites de propiedad de datos.

La plataforma exige Clean Architecture, contratos de Aplicación y adaptadores de Infraestructura. La regla de acceso a reserva será identidad `PassengerUserId` más token temporal para el hold. Las pantallas de referencia son `design/stitch/pasajero/05-seleccion-asiento` a `09-mis-viajes`, `design/stitch/DESIGN.md` y `design/stitch/_assets/app.css`.

## Objetivos y exclusiones

**Objetivos:** completar compra por tarjeta, evitar cargos o confirmaciones duplicados, no vender viajes partidos/no programados, permitir reanudar la compra tras una recarga, admitir reintentos tras rechazo/error, mantener inventario seguro, emitir pasajes y alinear las pantallas 01–09 con Stitch.

**No objetivos:** Yape/PagoEfectivo online, integración 3DS, reembolso iniciado por el pasajero, cancelación o reprogramación de la compra, envío de correo/WhatsApp, publicador de Outbox, auditoría MI07 y comprobante SUNAT.

## Decisiones

### 1. Límites de módulo y dependencias

- MI01 valida sesión y roles; `passenger` es el único rol que compra online. El perfil de cuenta expone nombres, apellidos, tipo/documento y celular para el formulario «Soy yo»; el correo y el perfil solo se devuelven al titular.
- MI03 excluye de la búsqueda los viajes cuyo estado no sea `Scheduled` o cuya salida sea menor o igual a `TimeProvider.GetUtcNow()`.
- MI04 es dueño de Reservation, ReservationSeat, TripSeat y Ticket. Agrega `PassengerUserId`, datos de pasajero/contacto y consentimiento a la reserva/elementos correspondientes; la reserva digital confirmada se identifica por canal Digital. El hold token sigue almacenándose como hash.
- MI05 es dueño de Sale, Payment y Outbox. La venta digital guarda `PassengerUserId`, canal Digital y `AgentUserId` nulo. Payment registra ReservationId como referencia externa de MI04 y SaleId opcional mientras solo exista el intento; tras aprobación queda asociado a la venta.
- Aplicación define `IPaymentGateway` y contratos de pago/checkout; Infraestructura registra `MercadoPagoPaymentAdapter` y `FakePaymentGateway`. No se invocan servicios MI04/MI05 mediante tablas cruzadas.
- El Host coordina la unidad de trabajo compartida entre los DbContext de MI04/MI05 usando el patrón de `CounterSaleTransactionCoordinator`. La llamada HTTP a Mercado Pago no se mantiene dentro de una transacción SQL.

### 2. Estados, importes e idempotencia

- `PaymentStatus` comprende Pending, Approved, Rejected, Error y Refunded; `PaymentMethod` agrega Card sin alterar los métodos de ventanilla. Los importes internos y enviados al proveedor son PEN decimales con dos posiciones, no céntimos.
- Payment conserva identificadores únicos del proveedor (`ProviderOrderId` y `ProviderPaymentId`), `ReservationId`, `ClientRequestId`, importe PEN, estado, hora y metadatos técnicos mínimos; nunca persiste el token de tarjeta ni el cuerpo íntegro del proveedor.
- Se crea y confirma un intento `PENDING` antes de invocar el proveedor. La combinación pasajero, reserva y `clientRequestId` es idempotente. Una restricción única impide más de un intento no terminal por reserva; una solicitud concurrente devuelve el estado existente o 409 y no inicia otro pago.
- El backend calcula `total_amount` desde la reserva; ignora cualquier monto enviado por el cliente. La clave `X-Idempotency-Key` se deriva de `reservationId`, `clientRequestId` y la etapa de operación. Así, reintentar una etapa produce la misma clave, mientras crear, procesar y reembolsar usan claves distintas.
- El proveedor se llama fuera de SQL. Aprobación se aplica en transacción coordinada única: Payment, reserva/asientos, Sale, tickets y Outbox. Rechazo/error confirmado actualiza el intento, conserva el hold hasta su vencimiento y permite reintento con nuevo `clientRequestId`.
- Un timeout de transporte con resultado desconocido permanece `PENDING` hasta reconciliarse; no se inicia un pago alternativo mientras ese resultado sea ambiguo.
- Si la aprobación llega después de expirar el hold, se intenta confirmar bajo bloqueo de los TripSeat. Si todos siguen libres se completa; si no, Payment pasa a Refunded, se solicita un reembolso total y se devuelve 409. El reembolso no es una transacción distribuida: se registra y reintenta/reconcilia si Mercado Pago no responde.
- Cada pasaje recibe código único y Outbox `OnlineSaleConfirmed` omite DNI, nombres, apellidos, teléfono y correo.

### 3. Mercado Pago Checkout API vía Orders API

La documentación oficial de Mercado Pago Perú ofrece Checkout API vía Orders API para pagos online con tarjeta. Se elige Orders API (no Payments API) porque crea y procesa la order con tarjeta tokenizada y permite consultar y reembolsar la misma order. Contratos usados:

| Operación | Contrato oficial | Campos y uso en RutaAndina |
|---|---|---|
| Crear/procesar pago online | `POST https://api.mercadopago.com/v1/orders` | `Authorization: Bearer <Access Token>`, `X-Idempotency-Key`; body `type=online`, `external_reference`, `processing_mode=automatic`, `capture_mode=automatic`, `total_amount` decimal como string, `transactions.payments[0].amount` y `payment_method` (`id`, `type=credit_card`, `token`, `installments=1`), `payer.email` e `identification`. El total lo calcula el backend. Respuesta 201 con `id` de order y pago en `transactions.payments[0].id`, más `status` y `status_detail`. |
| Consultar | `GET https://api.mercadopago.com/v1/orders/{order_id}` | Bearer access token. Se obtiene la order, sus transacciones/pagos y el estado actual. |
| Reembolsar totalmente | `POST https://api.mercadopago.com/v1/orders/{order_id}/refund` | Bearer access token, `X-Idempotency-Key` propio de reembolso y body vacío para reembolso total. |

Todos los importes de Orders API se expresan en PEN con dos decimales. Se guarda `order_id` y el `transactions.payments[].id` para reconciliar la notificación de pago y consultar la order. Los endpoints de escritura requieren `X-Idempotency-Key`; una clave reutilizada con un body distinto se rechaza con 409. Referencias: [Checkout API vía Orders](https://www.mercadopago.com.pe/developers/es/reference/online-payments/checkout-api/overview), [crear order](https://www.mercadopago.com.pe/developers/es/reference/online-payments/checkout-api/create-order/post), [obtener order](https://www.mercadopago.com.pe/developers/es/reference/online-payments/checkout-api/get-order/get), [reembolsar order](https://www.mercadopago.com.pe/developers/es/reference/online-payments/checkout-api/refund-order/post).

El adapter HTTP tipado usa `https://api.mercadopago.com`, `Authorization: Bearer <access token>` y timeout de 15 s. El frontend envía al backend únicamente el token y los datos del Card Payment Brick permitidos; jamás se envían PAN, CVV ni fecha de vencimiento. No se almacena el token del Brick.

#### Estados del proveedor

La respuesta y consulta se interpretan usando `status` junto con `status_detail`:

| Mercado Pago | Estado local |
|---|---|
| `processed` + `accredited` | Approved |
| `processing` + `in_process` | Pending; webhook/consulta posterior |
| `action_required` con acción 3DS requerida | Rejected con mensaje claro; 3DS está fuera de alcance |
| `action_required` con otro estado aún no final | Pending y conciliación posterior |
| `failed` o transacción rechazada | Rejected; `status_detail` se traduce mediante mensajes seguros y sin exponer mensajes internos |
| `canceled` / `refunded` | Error de pago cancelado / Refunded, según corresponda |

Las respuestas desconocidas o ambiguas no confirman la reserva. Los logs excluyen access token, token de tarjeta, correo completo, DNI y cuerpo íntegro del proveedor. Referencia: [estados de Orders](https://www.mercadopago.com.pe/developers/es/docs/checkout-api-orders/payment-management/status/order-status) y [migración de estados Payments a Orders](https://www.mercadopago.com.pe/developers/es/docs/checkout-api-orders/resources/migrate-payments-to-orders).

### 4. Configuración y entorno Fake

- `GET /api/v1/payments/config` devuelve solo la clave pública y ajustes no secretos.
- `Payments:Provider` acepta `MercadoPago` o `Fake`; `MercadoPago:BaseUrl`, `PublicKey`, `AccessToken` y `WebhookSecret` se configuran mediante `MERCADOPAGO_PUBLIC_KEY`, `MERCADOPAGO_ACCESS_TOKEN` y `MERCADOPAGO_WEBHOOK_SECRET`. Compose los expone sin valores por defecto secretos y `.env.example` deja los valores vacíos. No se incluyen credenciales reales en repo, pruebas, Postman, respuestas ni bundle.
- Development y CI usan `FakePaymentGateway` con `tkn_test_approve`, `tkn_test_decline` y `tkn_test_error`; no cargan el SDK remoto ni requieren credenciales reales. Una selección visual Fake solo aparece en ese modo. En Production se rechaza `Payments:Provider=Fake`.
- Claves de prueba de Mercado Pago se usan solo en la prueba manual local/sandbox; no se versionan.

### 5. Webhook firmado y reconciliación

- Endpoint anónimo `POST /api/v1/payments/mercadopago/webhook`, límite 30 solicitudes por minuto, tamaño máximo 32 KiB y timeout 15 s. Se preservan el rate limit de login y el de cinco fallos por identificador/5 min.
- Antes de procesar, el Host valida `x-signature` (campos `ts` y `v1`), `x-request-id`, `data.id` y `MERCADOPAGO_WEBHOOK_SECRET`. Según la guía oficial sin SDK, construye `id:<data.id>;request-id:<x-request-id>;ts:<ts>;`, calcula HMAC-SHA256 usando el secreto, compara `v1` en tiempo constante y responde 401 si falta o no coincide. [Documentación oficial de firma de Webhooks](https://www.mercadopago.com.pe/developers/es/docs/checkout-api-orders/optional-notifications).
- Con firma válida, busca el intento local por `ProviderPaymentId`, consulta su `ProviderOrderId` con `GET /v1/orders/{order_id}` usando el access token y aplica el estado confirmado por Mercado Pago. La reconciliación es idempotente por identificadores de proveedor; las notificaciones duplicadas/fuera de orden no duplican efectos. Un ID no asociado a un intento local no altera reservas.
- Se responde 200 después de aceptar/procesar la reconciliación sin trabajo innecesario; no se confía en el estado del payload.
- La exigencia de HMAC de ADR-11, RF19 y `AGENTS.md` no se cambia. La actualización documental fuera de OpenSpec queda a cargo de Claude; este change no edita `docs/` ni `AGENTS.md`.

### 6. Endpoints y autorización

- `GET /api/v1/trips/{tripId}/seats`: autenticado para `passenger`, `agent` y `agency_admin`; entrega datos del viaje/mapa sin PII.
- `POST /api/v1/reservations/holds`: solo rol `passenger`; crea hold asociado al `sub` del JWT, únicamente para un viaje `Scheduled` con `DepartureAtUtc > ahora`. `DELETE /api/v1/reservations/holds/{id}`: solo titular `passenger`, con `X-Hold-Token`. No autenticado → 401, rol no permitido → 403, hold ajeno/inexistente → 404; viaje partido/no programado al retener → 409 con «El viaje ya partió o no está disponible».
- `PUT /api/v1/reservations/{id}/passengers`: propietario del hold; valida y guarda pasajeros por asiento, contactos y consentimiento. `POST /api/v1/reservations/{id}/payments`: propietario, datos tokenizados del Brick y `clientRequestId`; el backend fija el monto desde la reserva.
- `GET /api/v1/payments/config`: público; `POST /api/v1/payments/mercadopago/webhook`: anónimo y limitado por tasa; `GET /api/v1/me/reservations`: sesión passenger; `GET /api/v1/me/tickets/{code}/pdf` y `/qr`: propietario, PDF y `image/svg+xml` respectivamente. Viaje partido/no programado antes de pagar → 409 antes de llamar al proveedor.
- Los endpoints devuelven ProblemDetails en errores y documentan respuestas 200/201/204/400/401/403/404/409/429 en Swagger.

### 7. Card Payment Brick y pantallas

- Cargar `https://sdk.mercadopago.com/js/v2` solo en pantalla 07, aislado en un módulo único para simularlo en Jest. Inicializar `new MercadoPago(publicKey, { locale: 'es-PE' })` y crear `bricks().create('cardPayment', container, settings)` dentro de la tarjeta «Pago».
- El Brick recibe `initialization.amount` como total decimal PEN calculado desde la reserva y `initialization.payer.email` del contacto de pantalla 06; permite una cuota (`customization.paymentMethods.minInstallments=maxInstallments=1`), oculta su botón con `customization.visual.hidePaymentButton=true` y usa los colores de `DESIGN.md`. El botón propio «Pagar S/ X» obtiene un `getFormData()` nuevo por intento y envía solo `token`, `payment_method_id`, `issuer_id`, `installments`, `payer.email`, `payer.identification` y un `clientRequestId` nuevo. Backend nunca confía en el monto del cliente ni conserva el token.
- Desmontar el controlador del Brick al abandonar pantalla 07. El Fake selector se mantiene en vez del Brick con Provider=Fake.
- Textos de seguridad: «Pago procesado de forma segura por Mercado Pago. RutaAndina no guarda los datos de tu tarjeta.»; stepper «Paga seguro con Mercado Pago» y en inicio (03) «Paga con tarjeta de forma segura con Mercado Pago». No se ofrece un formulario propio de tarjeta ni alternativa modal de Culqi.
- Si el pago termina `Rejected` o `Error`, se muestra el mensaje y el Brick queda listo para un nuevo token y otro `clientRequestId`; un `Pending` abre el modal «Confirmando tu pago…» con el texto de `screen-confirmando.png` mientras se reconcilia.
- `AuthContext` restaura la sesión desde `sessionStorage`; si se marcó «Mantener la sesión iniciada», usa `localStorage`. Al iniciar, descarta tokens expirados; al cerrar sesión elimina ambas copias. Hold y datos de navegación no se mueven a `localStorage`.
- Las pantallas 06–08 restauran una reserva propia mediante `GET /api/v1/me/reservations` si falta `location.state`; reconstruyen el viaje y su estado sin convertir reservas ajenas en visibles. «Cambiar asientos» y «Volver» liberan el hold según el contrato vigente.
- El vehículo se muestra como `<nombre visible>` y añade ` · <modelo>` solo si ambos nombres difieren ignorando mayúsculas y espacios; el PDF aplica la misma regla.
- `returnTo` se valida como ruta interna bajo `/pasajero`.
- Reutilizar `SeatLayoutView`, helpers de fecha/dinero y `QuestTicketPdfGenerator` (Lato), un pasaje por página. Mantener responsive, accesibilidad de teclado y reduced-motion.

### 8. Pantallas de Stitch con comportamiento distinto

Los campos dibujados en la tarjeta «Pago» de la maqueta 07 son espacios del formulario seguro del Card Payment Brick, no campos propios de RutaAndina. La pantalla 08 ofrece «Descargar PDF» e «Ir a mis viajes», sin calendario. El resto del contenido y la jerarquía visual de 05–09 se implementa conforme a `code.html`, `screen*.png`, `_assets/app.css` y `DESIGN.md`; la sustitución de marca/proveedor es Culqi por Mercado Pago, sin Yape/PagoEfectivo, correo prometido ni «Agregar al calendario».

### 9. Correcciones registradas en revisión manual del 29/11

- Viajes: la búsqueda, creación de hold e inicio de pago usan `TimeProvider` y requieren `Scheduled` y `DepartureAtUtc > ahora`; la API devuelve 409 antes de crear el hold o llamar a Mercado Pago si la salida ya pasó/no está disponible.
- Sesión: sesión de pasajero recuperable tras F5, por defecto en `sessionStorage`; la preferencia explícita de mantener sesión habilita `localStorage`. Pantallas 06–08 reconstruyen estado desde el API del titular cuando falta estado de navegación.
- Reintento: el Card Payment Brick se monta sin botón, cada click del botón propio obtiene `getFormData()` (token nuevo) y genera `clientRequestId` nuevo. `Rejected`/`Error` permiten otro intento; `Pending` muestra el modal de confirmación.
- Datos de perfil: MI01 guarda y retorna `FirstNames`, `LastNames` y `DocumentType`, reutiliza el documento/celular existentes; `FullName` se calcula como nombres + apellidos y, para filas actuales, se separa usando todas las palabras salvo la última como nombres. La migración nueva rellena estos campos sin modificar migraciones aplicadas.
- QR: `GET /api/v1/me/tickets/{code}/qr` solo entrega el SVG del código propio (`image/svg+xml`); recurso ajeno o inexistente responde 404 con ProblemDetails. QR contiene exclusivamente el código de pasaje.
- Layout: `PassengerLayout` fijo/sticky con navegación y menú de avatar, pie; `CheckoutStepper` compartido para pasos 05–08; 05 crea el hold al continuar y refresca mapa cada 15 s y después de 409; las pantallas 05–09 respetan textos, orden, estados, leyendas, vistas y acciones descritos en los diseños aprobados.
- Identidad visual del vehículo: nombres visibles no duplican modelo en 05–09, resumen, mis viajes ni PDF, aplicando comparación case-insensitive que ignora espacios externos y repetidos.
- Registro: nombres y apellidos separados, tipo/documento, celular peruano con prefijo visual +51, correo, contraseña, aceptación obligatoria de términos y checkbox opcional WhatsApp. «Continuar con Google» pertenece al change futuro `add-google-login` y no aparece en este flujo.

### 10. Revisión de fidelidad final de pantallas pasajero

La revisión manual de la compra Fake del 29/11 detectó diferencias visuales entre las pantallas implementadas y las capturas/código de `design/stitch/pasajero/`. La sección 9 de `tasks.md` las corrige por pantalla, usando `code.html`, `screen.png` y `design/stitch/_assets/app.css` como fuente. Las etiquetas y la jerarquía deben coincidir con el diseño aprobado; el comportamiento de reservas/pagos y los contratos API existentes se mantienen.

- La navegación de pasajero usa «Buscar viajes», «Mis viajes» y «Ayuda» en escritorio y móvil, con estado activo según la ruta. `/ayuda` es una página informativa estática. No se añade lógica de soporte ni endpoint.
- Checkout 05–08 conserva el orden del stepper y los subtítulos por etapa; los tiempos de hold usan el tratamiento sólido accent-500. Los resúmenes y el mapa se presentan según las referencias de cada pantalla.
- Las pantallas de autenticación usan `auth.css` como referencia de marca, composición, fondos, controles y estados de autofill, pero conservan el flujo real de registro/login. No incluir Google ni hacer promesas de correo.
- Excepciones a la maqueta: Mercado Pago reemplaza Culqi; solo se ofrece tarjeta, no Yape/PagoEfectivo; no se ofrece calendario; el paso 4 indica «Pasaje · Descárgalo en PDF»; WhatsApp permanece como consentimiento opcional del registro y del pasaje, sin afirmar que se envíe ya.
- El alcance es frontend y pruebas. No requiere cambios en backend, migraciones, datos, contratos ni endpoints existentes; `/ayuda` es una ruta estática local.

## Riesgos y compensaciones

- **Credenciales sandbox y país:** validar el flujo con cuenta/credenciales de prueba de Mercado Pago Perú antes de habilitar producción; el desarrollo y CI siguen con Fake.
- **Estados pendientes:** la order puede quedar `processing` o requerir acción; mantener reserva pendiente y reconciliarla, sin confirmar asientos hasta `processed/accredited`.
- **Token de un solo uso y respuesta incierta:** nunca volver a procesar el mismo token como nuevo intento ni crear otro pago cuando el resultado sea ambiguo; consultar por Order ID.
- **3DS:** queda fuera de alcance. Si el proveedor exige una acción 3DS, RutaAndina no continúa el flujo y comunica rechazo/no disponibilidad sin confirmar la reserva.
- **Coordinación MI04/MI05:** un fallo local tras aprobación externa no deshace el pago; reconciliar la order y evitar confirmar asientos fuera de la transacción coordinada.
- **Webhook:** firma HMAC autentica la notificación; además consultar el estado oficial de la order y deduplicar por los IDs del proveedor. Aplicar límites de tasa, tamaño y timeout.
- **Datos personales:** proteger consultas por ownership, excluir PII del Outbox y de endpoints públicos y reducir logs.

## Plan de migración

1. Mantener las migraciones aplicadas; agregar una migración nueva en MI05 para los identificadores de order/pago del proveedor y sus restricciones únicas, sin editar migraciones anteriores. MI04 conserva los cambios existentes de propietario/datos del hold.
2. Agregar una migración nueva de MI01 para `FirstNames`, `LastNames` y `DocumentType`; rellenar nombres/apellidos de usuarios existentes desde `FullName` (todas las palabras salvo la última forman `FirstNames`) y conservar el número de documento/celular existentes. No editar migraciones aplicadas.
3. Desplegar configuración `MercadoPago` y Fake, endpoints y frontend. En Development/CI usar Fake; producción requiere claves y provider MercadoPago.
4. Desplegar búsqueda/hold/pago con filtro de viajes futuros y sesión passenger restaurable; coordinar el frontend para que cada reserva propia se recupere desde la API tras F5.
5. Reversión: deshabilitar temporalmente compra digital por configuración/ruta y volver al build anterior. Conservar pagos/orders ya creados; no eliminar registros financieros. Reparar esquema con migración compensatoria si fuese necesario.
6. Antes de habilitar tráfico real, completar la alineación de ADR-11/RF19 por Claude y ejecutar las pruebas Integration, sandbox y Docker pendientes.

## Validaciones previas a producción

- Probar en sandbox creación, consulta, rechazo, estado pendiente, webhook firmado y reembolso tardío con credenciales de prueba; confirmar que el token del Brick y secretos nunca llegan a logs ni al bundle.
- Verificar las tarjetas de prueba oficiales y la accesibilidad del Brick con idioma `es-PE`; no habilitar producción hasta contar con credenciales autorizadas.
