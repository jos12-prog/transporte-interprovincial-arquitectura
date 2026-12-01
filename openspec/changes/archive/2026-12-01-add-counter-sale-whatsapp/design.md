# Design

## Context

Ver [proposal.md](proposal.md) para la motivación y las deltas de [whatsapp-notifications](specs/whatsapp-notifications/spec.md) y [counter-sales](specs/counter-sales/spec.md) para el contrato observable.

La venta presencial crea `CounterSaleCompleted` en `CounterSaleTransactionCoordinator` dentro de la transacción compartida de MI04 y MI05. Ese evento no contiene datos personales y no debe cambiar. MI07 ya procesa `OnlineSaleConfirmed` con `ProcessOnlineSaleConfirmedUseCase`, entrega idempotente y política de reintentos. La cola principal se enlaza actualmente solo a `OnlineSaleConfirmed`; la cola retry enruta los mensajes de vuelta usando una routing key fija `OnlineSaleConfirmed`.

## Goals / Non-Goals

**Goals:**

- Incorporar notificaciones opcionales de venta presencial por el flujo Outbox + RabbitMQ existente.
- Mantener atomicidad de la venta y limitar el payload a los datos necesarios para `pasaje_confirmado`.
- Reutilizar el consumidor y el registro de entregas de MI07, sin duplicar la integración de WhatsApp.
- Informar en el resultado de ventanilla sin devolver teléfonos completos en nuevas respuestas de API.

**Non-Goals:**

- Cambiar `CounterSaleCompleted`, los nombres y configuración de las colas, el proveedor, la plantilla, el consentimiento online o la política de reintentos.
- Enviar WhatsApp sin consentimiento, envío síncrono, documentos/evidencias o migraciones de base de datos.

## Decisions

### 1. Consentimiento aditivo en la solicitud de MI05

Agregar `WhatsappConsent` a `CreateCounterSaleHttpRequest` y `CreateCounterSaleRequest`, opcional y con valor predeterminado `false`. El frontend lo envía como booleano desde una casilla marcada por defecto durante el cobro. Esto conserva la compatibilidad de los clientes existentes: omitir el campo no autoriza el envío.

La alternativa de derivar el consentimiento de la existencia de un celular queda descartada: tener un número de contacto no equivale a autorizar mensajes.

### 2. Evento Outbox por destinatario, dentro de la transacción existente

Cuando el consentimiento es `true`, `CounterSaleTransactionCoordinator` agrupa a los pasajeros por teléfono normalizado (solo dígitos, acorde al celular validado de nueve dígitos) y agrega un `CounterSaleWhatsappRequested` por grupo antes del commit de la transacción compartida. Cada evento tiene un `MessageId` propio. Para cada grupo, `PassengerFirstName` es el primer nombre del primer pasajero del grupo; los asientos se ordenan numéricamente. `WhatsappConsentAtUtc` usa la hora de creación de la venta.

El JSON conserva exactamente la estructura compatible de `OnlineSaleConfirmed`: `saleCode` y `notification` con `WhatsappConsent`, `WhatsappConsentAtUtc`, `PassengerFirstName`, `ContactPhone`, `Origin`, `Destination`, `DepartureAtUtc` y `SeatNumbers`. Origen, destino y salida se toman del snapshot del viaje usado por la venta. No se agregan DNI, apellidos, correo, montos ni datos de pago. `CounterSaleCompleted` conserva tipo y payload sin cambios.

La alternativa de publicar desde el caso de uso después de confirmar la venta se descarta porque podría perder la notificación entre el commit y la publicación; guardarla en Outbox en la misma transacción mantiene el evento durable junto con la venta.

### 3. Enlace adicional a la cola y procesamiento común en MI07

La cola principal existente recibe un binding adicional para `CounterSaleWhatsappRequested`; no se renombran colas ni exchanges. Ambos eventos pasan al mismo caso de uso y a la misma plantilla. El consumidor no usa `delivery.RoutingKey` para decidir el tipo: la cola retry devuelve mensajes bajo `OnlineSaleConfirmed`, por lo que la decisión se basa en el payload compartido. Se mantienen ACK manual, idempotencia por identificador de mensaje y destinatario, límite de reintentos y dead-letter.

Se descarta crear una cola o consumidor separado: duplicaría la política de entrega y podría divergir de la idempotencia ya existente.

### 4. Resultado de UI calculado con el estado local de la venta

En el paso de cobro, la casilla “El pasajero acepta recibir su pasaje por WhatsApp” inicia marcada y puede desmarcarse antes de enviar. El payload de venta lleva `whatsappConsent`. Tras el éxito, si se aceptó el consentimiento, la pantalla muestra una línea por teléfono normalizado distinto, por ejemplo `Pasaje enviado por WhatsApp a 9•• ••• 321`; si se desmarcó, muestra `No se envió por WhatsApp`.

El frontend deriva los destinatarios enmascarados de los pasajeros que ya tiene en memoria y no amplía la respuesta de venta para devolver teléfonos. El número completo nunca se muestra en el resultado ni se añade a logs.

### 5. Cobertura y límites de arquitectura

- MI05 conserva la propiedad de la venta y su Outbox; Host agrega el mensaje dentro de su coordinación transaccional actual.
- MI07 conserva el gateway, consumidor, persistencia de entregas y política común.
- Las pruebas unitarias cubren la agrupación pura por teléfono, la forma y privacidad del payload y el consumo de la plantilla para el evento presencial sin depender de routing key.
- Integration verifica Outbox junto a la venta y el comportamiento cuando se omite o desactiva el consentimiento; Jest verifica casilla, request y enmascaramiento.
- No se añade tabla, columna ni migración.

## Risks / Trade-offs

- [Una variación de formato del celular podría crear dos grupos para el mismo destinatario] → Normalizar a dígitos antes de agrupar y probar formatos equivalentes.
- [Una redelivery por la cola retry pierde la routing key original] → Interpretar el contrato del payload compartido y probar el evento `CounterSaleWhatsappRequested` independientemente de la routing key; conservar la configuración retry existente.
- [El checkbox marcado por defecto podría confundirse con consentimiento informado] → Mostrar el texto explícito de aceptación y permitir desmarcar antes de confirmar; MI05 solo persiste mensajes cuando recibe `true`.
- [La UI podría mostrar éxito antes de que WhatsApp entregue] → El texto comunica que se solicitó el envío; la venta no espera al proveedor y la entrega se mantiene asíncrona.

## Migration Plan

No requiere migración. Desplegar primero el consumidor MI07 capaz de aceptar el nuevo evento y luego la API/UI MI05 que lo produce. Para rollback, retirar la emisión y el binding adicional; conservar Outbox ya persistidos para reintento o diagnóstico y no borrar `CounterSaleCompleted`.

## Open Questions

Sin preguntas pendientes.
