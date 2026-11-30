# Spec Delta

## ADDED Requirements

### Requirement: Conservar el contexto del viaje durante el checkout
El frontend SHALL conservar el contexto público del viaje seleccionado y SHALL recuperar el hold vigente aunque falte el estado de navegación de React.

#### Scenario: Volver al mapa después de autenticarse o registrarse
- **WHEN** el pasajero inicia sesión o se registra desde la selección de un viaje y vuelve al mapa sin estado de navegación
- **THEN** el mapa recupera el viaje y la búsqueda guardados para ese `tripId`, y muestra su ruta, horario, empresa, vehículo y precio.

#### Scenario: Recargar la selección con contexto guardado
- **WHEN** el pasajero recarga la pantalla de asientos y existe contexto guardado para el viaje
- **THEN** el mapa conserva el resumen y calcula el total usando el precio de ese viaje.

#### Scenario: Recargar la selección sin contexto guardado
- **WHEN** el pasajero recarga la pantalla de asientos y no hay estado de navegación ni contexto guardado
- **THEN** el mapa de asientos sigue disponible, la interfaz no presenta un total `S/ 0.00` como si fuera válido y ofrece «Volver a los horarios».

#### Scenario: Recuperar un hold con viaje ausente
- **WHEN** el pasajero abre o recarga Datos del pasajero o Pago con un hold en el estado de navegación, pero sin datos del viaje
- **THEN** el frontend consulta las reservas del titular, restaura el hold vigente y completa el viaje desde el contexto público guardado cuando esté disponible; no muestra «No encontramos la retención activa» mientras el hold siga vigente.

#### Scenario: Limpiar contexto al cerrar o completar la compra
- **WHEN** el pasajero cierra sesión o llega a la compra completa con los pasajes emitidos
- **THEN** el frontend elimina todos los contextos de viaje guardados al cerrar sesión y elimina solo el contexto de ese viaje al emitir sus pasajes.

#### Scenario: Almacenamiento de sesión no disponible
- **WHEN** las políticas del navegador impiden leer o escribir `sessionStorage`
- **THEN** la aplicación continúa sin fallar y usa el estado de navegación o la recuperación disponible desde la API.
