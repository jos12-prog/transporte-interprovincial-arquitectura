# Design

## Context

Ver `proposal.md` para el problema. La selección recibe `trip` y `search` por `location.state`; ese estado se pierde al volver desde autenticación y al recargar. Las pantallas de checkout consultan `getMyReservations`, pero la restauración actual puede no empezar si el hold existe en navegación y falta el viaje. La referencia es el flujo de compra existente en `openspec/specs/online-payment`.

## Goals / Non-Goals

**Goals:** conservar en la pestaña el contexto público de búsqueda asociado a cada viaje; recuperar una reserva vigente incluso cuando el viaje no esté en el estado de React Router; limpiar datos temporales al cerrar sesión o completar la compra.

**Non-Goals:** modificar backend, contratos HTTP, identidad, persistencia de datos personales, la duración del hold o el comportamiento del mapa y las reservas.

## Decisions

### Contexto público en `sessionStorage`

Crear un helper en `src/frontend/src/lib/tripContextSession.ts`, con operaciones para guardar, leer y limpiar el contexto. Usar el prefijo `ra.trip.` y una clave por `tripId`, por ejemplo `ra.trip.<tripId>`. El valor contiene `TripSearchResult` y el texto de búsqueda necesarios para reconstruir resumen y retorno a resultados. No incluir perfil, pasajeros, credenciales ni `holdToken`. Las operaciones capturan excepciones de almacenamiento como `holdSession.ts`; si el navegador bloquea `sessionStorage`, el flujo sigue usando `location.state` y la recuperación por API.

Guardar el contexto en la acción «Elegir asiento» antes de navegar. En `SeatSelectionPage`, priorizar `location.state` y usar el valor guardado solo como respaldo. Sin ninguno, cargar y mostrar el mapa, permitir el retorno a resultados y ocultar el importe dependiente del viaje en vez de presentar `S/ 0.00`.

### Restauración de Datos y Pago

Cuando el estado de navegación no contenga `trip`, iniciar el estado `restoring` como activo y consultar `getMyReservations`, aunque el estado sí contenga un hold. Emparejar la reserva de la ruta con el resultado de la API y completar la información pública del viaje desde `tripContextSession` si existe. Aplicar el mismo criterio a Datos del pasajero y Pago; evitar que un hold válido se interprete como ausente mientras la consulta está en curso.

### Limpieza por ciclo de vida

Al completar la compra, borrar únicamente la clave del viaje que acaba de emitir pasajes. Al cerrar sesión, limpiar todas las claves `ra.trip.*`, en paralelo con la limpieza de holds que ya hace `AuthContext`. Si no se puede leer el almacenamiento, la limpieza es best-effort y no bloquea el cierre ni la confirmación.

### Pruebas

Cubrir helper con almacenamiento disponible y bloqueado; retorno al mapa sin `location.state` pero con contexto; recarga sin ambos con mapa y enlace a horarios; y restauración de Datos con hold presente y viaje ausente. Mantener la cobertura de líneas frontend en al menos 80 %.

## Risks / Trade-offs

- [El contexto guardado puede quedar obsoleto mientras la pestaña está abierta] → El resumen es informativo; la disponibilidad autoritativa sigue viniendo del mapa/API y la creación del hold sigue aplicando sus validaciones actuales.
- [El almacenamiento puede estar deshabilitado por el navegador] → El helper no arroja excepciones; se conservan los respaldos existentes de estado de navegación y restauración por API.

## Migration Plan

No hay migración de datos ni despliegue backend. Publicar el frontend y validar en una misma pestaña: selección anónima, retorno tras login/registro, recarga en asientos y recarga con hold en Datos/Pago. Revertir solo el artefacto frontend si la recuperación interfiere con el checkout vigente.

## Open Questions

Ninguna.
