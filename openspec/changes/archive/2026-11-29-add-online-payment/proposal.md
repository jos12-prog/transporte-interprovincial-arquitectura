# Propuesta: pagos online con Mercado Pago

## Por qué

El canal pasajero ya permite buscar y retener asientos y el pago con Mercado Pago ya está integrado. La revisión manual del 29/11 encontró que aún puede ofrecerse un viaje que ya partió, que la compra se pierde al recargar, que un rechazo bloquea un segundo intento y que el nombre del vehículo se duplica en varias pantallas y en el PDF. Este change completa y corrige el recorrido autenticado, conserva el inventario consistente y alinea las pantallas del pasajero con los diseños aprobados.

## Qué cambia

- Completar la compra online: excluir viajes partidos o no programados de la búsqueda, hold y pago; reanudar la sesión y el checkout tras F5; permitir un nuevo intento de tarjeta después de rechazo/error; confirmar idempotentemente; emitir PDF y QR por pasaje y consultar Mis viajes.
- Alinear registro, inicio de sesión, perfil de pasajero y shell de navegación con `design/stitch/pasajero`; almacenar los datos de perfil necesarios para autocompletar «Soy yo».
- Unificar el stepper y las vistas 05–09 con los diseños aprobados, incluida la disposición de resumen, estados, responsive y nombres de vehículo sin duplicados.
- Modificar `seat-hold-reservation`: el mapa requiere autenticación; solo `passenger` puede crear o liberar holds, y cada hold queda asociado al pasajero autenticado. La liberación verifica además `X-Hold-Token`; propietario distinto recibe 404.
- Incorporar un gateway `IPaymentGateway` con adaptadores `MercadoPagoPaymentAdapter` y `FakePaymentGateway`, webhook con firma HMAC y reconciliación idempotente, protección contra reintentos/cargos duplicados, expiración compatible con pagos pendientes y pruebas de extremo a extremo.
- Sustituir la integración de Culqi ya implementada; no mantener dos proveedores ni duplicar la funcionalidad.
- Persistir la sesión de pasajero en `sessionStorage` o, cuando la persona elija «Mantener la sesión iniciada», en `localStorage`; preservar `returnTo` únicamente para rutas internas bajo `/pasajero`.

## Capabilities

### Nuevas capacidades
- `online-payment`: compra digital del pasajero con tarjeta, confirmación de reserva, pasajes y consulta de sus propios viajes.

### Capacidades modificadas
- `seat-hold-reservation`: acceso autenticado al mapa y holds ligados al propietario autenticado.

## Impacto

- Módulos MI01 Identidad y Acceso, MI03 Transporte y Programación, MI04 Reservas y Pasajes, MI05 Ventas y Pagos; Host para coordinar transacciones MI04/MI05; frontend pasajero, pruebas API/Integration/Unit/Jest, Postman, k6 y CI.
- Endpoints: búsqueda y `GET /api/v1/trips/{tripId}/seats`, `POST/DELETE /api/v1/reservations/holds`, registro/sesión con datos del perfil, endpoints de datos de pasajero/pago, configuración pública de pagos, webhook Mercado Pago, Mis viajes, PDF y `GET /api/v1/me/tickets/{code}/qr`.
- Añadir integración HTTP con Checkout API vía Orders API y Card Payment Brick. Los importes se envían en soles con dos decimales. No se versionan credenciales reales ni se procesan datos de tarjeta en RutaAndina.
- Trazabilidad: HU04–HU09, HU44; RF07, RF10, RF13, RF14, RF18–RF21; EQ-02, EQ-05, EQ-06; ADR-11. Se justifica el cruce MI04/MI05 porque RF18–RF21 exigen coordinar reserva, pago aprobado, pasaje y Outbox; el proveedor externo queda fuera de la transacción PostgreSQL.
- Fuera de alcance: Yape/PagoEfectivo, pagos en ventanilla, 3DS, inicio con Google (se propondrá en `add-google-login`), recuperar contraseña, cancelación/reprogramación de compras, envío de correo/WhatsApp, conciliación contable, comprobante SUNAT y publicador del Outbox.
