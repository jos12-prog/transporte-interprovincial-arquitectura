# Proposal

## Why

El flujo de compra pierde el resumen público del viaje cuando el pasajero vuelve del login o registro, recarga la página o abre el checkout sin el estado de navegación original. Esto deja la selección sin precio contextual y puede impedir que las pantallas de pasajeros y pago recuperen un hold que sí sigue activo.

## What Changes

- Persistir en `sessionStorage` el contexto público de viaje y búsqueda, con una clave por `tripId` y manejo seguro cuando el almacenamiento no esté disponible.
- Recuperar el contexto guardado en selección de asientos y en las pantallas de pasajeros y pago; si no existe en la selección, mostrar el mapa con un enlace para volver a los horarios y no mostrar un total engañoso.
- Restaurar la reserva mediante el endpoint existente cuando el hold está en el estado de navegación pero falta el viaje, y limpiar el contexto al emitir pasajes y cerrar sesión.
- Añadir pruebas Jest/RTL para retorno autenticado, recarga sin contexto, recuperación del hold y almacenamiento no disponible.

## Capabilities

### New Capabilities

### Modified Capabilities

- `online-payment`: conservar el viaje, su precio y el hold al autenticarse, registrarse o recargar durante el flujo de compra.

## Impact

- Solo frontend React/TypeScript: `TripResultsPage`, `SeatSelectionPage`, `PassengerCheckoutPages`, `AuthContext` y un helper de sesión en `src/frontend/src/lib/`.
- No cambia backend, endpoints ni contratos HTTP. El contexto persistido contiene exclusivamente información pública del viaje y filtros de búsqueda; no contiene datos personales ni el token del hold.
- Afecta las pruebas Jest/RTL del frontend y la cobertura de líneas existente, que debe mantenerse en al menos 80 %.
