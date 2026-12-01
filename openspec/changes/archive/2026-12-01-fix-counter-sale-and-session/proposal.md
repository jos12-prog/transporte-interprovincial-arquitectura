# Proposal

## Why

En producción, la venta de una salida que no es de hoy no encuentra el viaje y deja precio y total en cero; además, una sesión vencida puede permanecer abierta hasta que las llamadas fallen y la UI exponga mensajes técnicos. La inconsistencia de fecha y hora en el checkout también dificulta confirmar que se está comprando el viaje correcto.

## What Changes

- Mantener la fecha Lima seleccionada al abrir una venta desde el botón «Vender» o el atajo F2, y cargar la salida para esa fecha; explicar claramente cuando el viaje no aparece y deshabilitar el cobro sin presentar montos engañosos.
- Mostrar el origen real de la salida en la ruta de la cabecera. Añadir el campo aditivo `origin` a la respuesta de salidas y al tipo del frontend, sin cambiar los demás contratos ni reglas de venta.
- Cerrar y redirigir la sesión al vencer `expiresAtUtc` o ante HTTP 401 de una llamada autenticada; mostrar el aviso de expiración y volver a la ruta solicitada tras autenticarse. Los HTTP 403 conservan el mensaje de permiso denegado.
- Unificar la fecha y hora del viaje en las pantallas 05–08 del checkout con el formato de `formatLimaTripDateTime`.
- Añadir pruebas frontend y de integración del nuevo campo de origen.

## Capabilities

### New Capabilities

### Modified Capabilities

- `counter-sales`: abrir y procesar una venta con la fecha de Lima de la salida seleccionada y presentar el origen real.
- `identity-access`: expirar sesión por reloj o respuesta 401, informar al usuario y restaurar el retorno seguro después del login.

## Impact

- Módulos: MI05 Ventas y Pagos (solo campo aditivo `origin` en la respuesta de salidas), MI01 Identidad y Acceso (comportamiento de sesión frontend); pantallas React de ventanilla y checkout.
- APIs frontend afectadas: `counter-sales.ts` y el cliente común para solicitudes autenticadas. No se agregan endpoints ni dependencias.
- Pruebas afectadas: Jest/RTL de ventanilla, sesión y checkout; integración del endpoint de salidas. El cambio cubre el flujo de HU15, HU17, HU18, HU19, HU21 y HU44; RF23–RF26; EQ-02/EQ-03 para preservar el flujo existente de venta segura.
- Fuera de alcance: cambios de JWT/backend de autenticación, renovación de tokens, nuevas reglas de venta, cambios a 403/429, capturas automatizadas y documentación en `docs/` o `docs/evidencias/`.
