# Spec Delta

## MODIFIED Requirements

### Requirement: Códigos de venta y pasajes descargables
Cada venta SHALL tener un código legible y único; cada asiento SHALL tener un pasaje con código único y un PDF descargable con un pasaje por página.

#### Scenario: Descargar pasajes emitidos
- **WHEN** el agente autorizado abre o descarga el PDF de una venta propia
- **THEN** recibe un PDF con una página por pasajero que incluye empresa, ruta, horario local, asiento y piso, pasajero, importe, método en español, agente y agencia; el DNI se imprime solo si fue registrado y el QR contiene solo el código de ese pasaje.

#### Scenario: Imprimir o enviar por WhatsApp
- **WHEN** se muestra la confirmación de venta
- **THEN** `Imprimir` abre el PDF y `Nueva venta` inicia otro flujo; si se otorgó consentimiento se muestra un mensaje por celular notificado enmascarado con solo sus tres últimos dígitos, y si no se otorgó se muestra `No se envió por WhatsApp`.

## ADDED Requirements

### Requirement: Consentimiento de WhatsApp en ventas de ventanilla
La solicitud de venta SHALL aceptar `whatsappConsent` opcional, cuyo valor predeterminado es `false`, y la interfaz SHALL permitir registrar el consentimiento del pasajero para recibir el pasaje por WhatsApp.

#### Scenario: Cobrar con consentimiento
- **WHEN** el agente confirma una venta con el consentimiento marcado
- **THEN** la solicitud incluye `whatsappConsent: true` y MI05 persiste en la misma transacción un evento `CounterSaleWhatsappRequested` por cada celular normalizado distinto, sin alterar el evento `CounterSaleCompleted`.

#### Scenario: Cobrar sin consentimiento o con un cliente anterior
- **WHEN** el agente desmarca el consentimiento o un cliente omite el campo
- **THEN** el valor se interpreta como `false`, no se crea ningún `CounterSaleWhatsappRequested` y la venta y `CounterSaleCompleted` conservan su comportamiento actual.

#### Scenario: Agrupar pasajeros por celular
- **WHEN** una venta consentida contiene varios pasajeros con el mismo celular normalizado
- **THEN** se crea un solo evento para ese celular con el primer nombre del primer pasajero del grupo y los números de asiento de todos los pasajeros del grupo.

#### Scenario: Proteger los datos del evento de WhatsApp presencial
- **WHEN** MI05 persiste `CounterSaleWhatsappRequested`
- **THEN** el payload tiene la forma de `OnlineSaleConfirmed` (`saleCode` y `notification`) e incluye solo consentimiento y fecha UTC, primer nombre, celular de contacto, origen, destino, salida UTC, asientos del grupo y código de venta; no incluye DNI, apellidos, correo ni montos.
