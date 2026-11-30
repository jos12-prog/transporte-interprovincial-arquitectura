# Pruebas de pagos

En Development y CI el proveedor es `Fake`; usa `tkn_test_approve`, `tkn_test_decline` o `tkn_test_error`. No se envía información financiera real.

## Sandbox Mercado Pago

Configura las credenciales únicamente en `.env` local o en el gestor de secretos del entorno: `PAYMENTS_PROVIDER=MercadoPago`, `MERCADOPAGO_PUBLIC_KEY`, `MERCADOPAGO_ACCESS_TOKEN` y `MERCADOPAGO_WEBHOOK_SECRET`. Para webhook desde un entorno local, configura el túnel HTTPS indicado en el panel de Mercado Pago y apunta sus notificaciones a `/api/v1/payments/mercadopago/webhook`. No copies credenciales ni datos de tarjeta a archivos versionados, Postman, logs o capturas.

La pantalla carga MercadoPago.js v2 solo durante el pago y monta el Card Payment Brick; RutaAndina recibe únicamente el token y metadatos necesarios, nunca PAN, CVV ni vencimiento. Utiliza las tarjetas de prueba vigentes de la documentación oficial de Mercado Pago y vuelve a `PAYMENTS_PROVIDER=Fake` después de la prueba.

En Postman, define `mercadoPagoWebhookSecret` como variable de entorno para firmar los webhooks del proveedor Fake local. La colección no contiene el secreto. Las pruebas automatizadas de integración cubren el proveedor Fake; las credenciales reales se reservan para la verificación manual.
