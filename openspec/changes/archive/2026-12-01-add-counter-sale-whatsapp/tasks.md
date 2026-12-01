# Tasks

## 1. Contrato y armado del evento de MI05

- [x] 1.1 Agregar `WhatsappConsent` opcional con default `false` a `CreateCounterSaleHttpRequest` y `CreateCounterSaleRequest`; probar que clientes que omiten el campo siguen creando la solicitud sin consentimiento.
- [x] 1.2 Implementar el armado puro de notificaciones de ventanilla: agrupar por celular normalizado, obtener el primer nombre y ordenar asientos; agregar pruebas Unit para mismo celular (un evento, dos asientos), celulares distintos (dos eventos), sin consentimiento (cero eventos) y ausencia de DNI/apellidos en payload.

## 2. Coordinación transaccional en Host

- [x] 2.1 Agregar `CounterSaleWhatsappRequested` a Outbox antes del commit, uno por celular distinto y con el payload consentido compatible; conservar exactamente `CounterSaleCompleted`. Verificar con Integration que `whatsappConsent: true` crea los eventos en la misma venta y que el campo omitido o `false` no crea ninguno.

## 3. Consumidor MI07

- [x] 3.1 Enlazar la cola principal existente al routing key adicional `CounterSaleWhatsappRequested`, sin renombrar colas ni alterar retry/dead-letter; probar el procesamiento con `ProcessOnlineSaleConfirmedUseCase` y la plantilla `pasaje_confirmado`.
- [x] 3.2 Agregar prueba Unit de consumo del evento presencial con parámetros de plantilla y probar que el consumidor acepta el contrato compartido sin decidir el tipo de evento por `delivery.RoutingKey` (la cola de reintento puede restaurar `OnlineSaleConfirmed`).
- [x] 3.3 Corregir `ParseEvent` para leer propiedades de notificación en PascalCase/camelCase y convertir propiedades obligatorias ausentes o inválidas a `JsonException`; probar ambos formatos y que malformados entran en la rama de dead-letter existente.

## 4. Interfaz de ventanilla

- [x] 4.1 Añadir al paso de cobro la casilla “El pasajero acepta recibir su pasaje por WhatsApp”, marcada por defecto, y enviar `whatsappConsent`; verificar el estado inicial y el request mediante Jest/RTL.
- [x] 4.2 En el resultado, mostrar un aviso por cada celular distinto con solo sus últimos tres dígitos o “No se envió por WhatsApp”; verificar agrupación/enmascaramiento y el caso sin consentimiento con Jest/RTL.

## 5. Verificación integrada

- [x] 5.1 Ejecutar `dotnet build`, pruebas Unit, Architecture e Integration; Jest frontend y API; verificar `openspec validate add-counter-sale-whatsapp --strict` y `openspec validate --all --strict`.
