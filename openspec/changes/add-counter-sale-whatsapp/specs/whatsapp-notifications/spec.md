# Spec Delta

## MODIFIED Requirements

### Requirement: Entrega asíncrona de pasajes confirmados
El sistema SHALL publicar en RabbitMQ los eventos `OnlineSaleConfirmed` y `CounterSaleWhatsappRequested` persistidos en Outbox y SHALL procesar las notificaciones fuera de la transacción de compra.

#### Scenario: Compra online aprobada con consentimiento y celular
- **WHEN** se confirma una compra online cuyo pasajero autorizó WhatsApp y tiene celular válido
- **THEN** el evento llega a MI07 y se envía la plantilla de utilidad `pasaje_confirmado` con nombre, origen, destino, salida en hora de Lima, asientos y código de venta o reserva; la compra confirmada no espera la respuesta de WhatsApp.

#### Scenario: Venta de ventanilla consentida
- **WHEN** se confirma una venta de ventanilla con consentimiento explícito de WhatsApp
- **THEN** MI05 persiste dentro de la transacción un evento `CounterSaleWhatsappRequested` por cada celular normalizado distinto, MI07 envía a cada uno la plantilla `pasaje_confirmado` con el primer nombre y los asientos de ese grupo, y la venta no espera la respuesta de WhatsApp.

#### Scenario: Venta de ventanilla sin consentimiento
- **WHEN** se confirma una venta de ventanilla sin el campo de consentimiento o con `whatsappConsent` igual a `false`
- **THEN** MI05 no crea eventos `CounterSaleWhatsappRequested`, MI07 no envía mensajes para esa venta y el evento `CounterSaleCompleted` conserva su contrato actual.

#### Scenario: Compra confirmada sin consentimiento o celular
- **WHEN** MI07 recibe cualquiera de los eventos admitidos sin consentimiento de WhatsApp o sin celular válido
- **THEN** registra la entrega como `Skipped`, no llama al proveedor y confirma el mensaje de RabbitMQ.

#### Scenario: WhatsApp no disponible
- **WHEN** el proveedor no responde o devuelve un fallo reintentable
- **THEN** la operación de compra permanece confirmada y la notificación se reintenta de forma limitada y asíncrona; al agotar intentos, el mensaje se conserva en dead-letter para diagnóstico.

#### Scenario: Evento con nombres de campo en PascalCase o camelCase
- **WHEN** MI07 recibe un evento válido con las propiedades de `notification` en PascalCase o camelCase
- **THEN** procesa ambos formatos de manera equivalente y envía `pasaje_confirmado` con los seis parámetros requeridos.
