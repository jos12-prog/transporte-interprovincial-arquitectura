# Tasks

## 1. Contexto temporal del viaje

- [x] 1.1 Crear `tripContextSession.ts` para guardar, leer y limpiar `TripSearchResult` y búsqueda bajo `ra.trip.<tripId>`, con manejo de `sessionStorage` no disponible; añadir prueba Jest del helper.

## 2. Resultados y selección de asientos

- [x] 2.1 Guardar el contexto al elegir un viaje en `TripResultsPage` antes de navegar; verificar que una navegación a asientos conserva el contexto aunque luego se pierda `location.state`.
- [x] 2.2 En `SeatSelectionPage`, priorizar el estado de navegación y recuperar el contexto por `tripId` como respaldo; probar que, sin state y con contexto, se muestran ruta y total correctos.
- [x] 2.3 Sin state ni contexto, mantener visible el mapa de asientos y ofrecer «Volver a los horarios»; probar que no se presenta `S/ 0.00` como un importe válido.

## 3. Restauración de Datos y Pago

- [x] 3.1 Hacer que Datos del pasajero inicie restauración cuando falte `trip`, incluso si hay `hold` en el state, y combine la reserva de `getMyReservations` con el contexto guardado; probar que restaura el hold y no muestra «No encontramos la retención activa».
- [x] 3.2 Aplicar la misma restauración de reserva y respaldo del viaje a Pago; probar recarga sin state de navegación y conservar el resumen del viaje/precio.

## 4. Limpieza del contexto

- [x] 4.1 Limpiar la clave del viaje al emitir los pasajes y todos los contextos `ra.trip.*` al cerrar sesión; probar limpieza específica y cierre de sesión sin afectar el flujo cuando `sessionStorage` está bloqueado.

## 5. Verificación final

- [x] 5.1 Ejecutar `npm --prefix src/frontend run build`, `npm --prefix src/frontend test -- --coverage` y `openspec validate fix-checkout-trip-context --strict`; confirmar todos los escenarios y cobertura de líneas frontend de al menos 80 %.
