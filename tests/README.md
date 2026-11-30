# Prueba manual de notificaciones por WhatsApp

La prueba manual usa únicamente el número de prueba de Meta y un destinatario que esté verificado en esa cuenta. No guardes tokens ni teléfonos reales en archivos versionados, capturas o reportes.

1. Completa localmente las variables `WHATSAPP_PROVIDER=WhatsApp`, `WHATSAPP_ACCESS_TOKEN`, `WHATSAPP_PHONE_NUMBER_ID`, `WHATSAPP_BUSINESS_ACCOUNT_ID`, `WHATSAPP_API_VERSION`, `WHATSAPP_TEMPLATE_NAME=pasaje_confirmado` y `WHATSAPP_TEMPLATE_LANGUAGE=es` en `.env` (ignorado por Git). Configura los datos de acceso RabbitMQ locales si difieren del Compose.
2. Levanta la infraestructura con `docker compose up --build -d` y comprueba `/health`; el componente `notification_workers` debe estar `healthy`.
3. Usa una cuenta pasajero de pruebas cuyo celular esté verificado con el número de prueba de Meta. Compra un viaje futuro y marca el consentimiento de WhatsApp en la pantalla de contacto.
4. Comprueba en el teléfono verificado que llegó la plantilla aprobada `pasaje_confirmado`. No habilites registros HTTP detallados, porque la solicitud contiene datos de contacto.
5. Cambia `WHATSAPP_PROVIDER` a `Fake` al terminar, borra el token de `.env` y revoca o rota la credencial temporal en Meta. No incluyas el token en comandos, logs, capturas o respuestas compartidas.

Para la verificación automatizada sin credenciales reales, usa `WHATSAPP_PROVIDER=Fake`; el adaptador Fake no envía solicitudes externas y enmascara el teléfono en sus logs.
