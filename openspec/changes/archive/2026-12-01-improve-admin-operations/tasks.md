# Tasks

## 1. Dominio

- [x] 1.1 Agregar normalización de ciudad con capitalización de título y clave de comparación sin acentos/espacios; cubrir mayúsculas, tildes, espacios repetidos y origen igual a destino con pruebas Unit.
- [x] 1.2 Agregar nombre opcional a Fare y exigir nombre no vacío de hasta 60 caracteres para Special; cubrir Base/Special y límites con pruebas Unit.
- [x] 1.3 Crear el generador puro de candidatos recurrentes en hora local de Lima; probar días seleccionados, varias horas, orden, llegada por duración, rango máximo de 62 días y límite de 300 candidatos.

## 2. Aplicación

- [x] 2.1 Actualizar casos de uso de rutas para normalizar nombres y rechazar equivalencias de la misma empresa aunque estén inactivas; probar HTTP-neutral domain errors y edición propia sin falsos duplicados.
- [x] 2.2 Actualizar casos de uso de tarifas para base actual desde hoy Lima, cierre de la base anterior, nombre especial y solapamiento; agregar pruebas Unit para vigencia y precedencia de tarifa.
- [x] 2.3 Definir el contrato/caso de uso de revaloración de viajes; seleccionar solo Scheduled futuros sin asientos Held/Confirmed, resolver tarifa por fecha y conservar snapshot si no queda tarifa aplicable; cubrir con pruebas Unit los casos elegibles y protegidos.
- [x] 2.4 Implementar el caso de uso de lote con `dryRun`, motivos de omisión, validación de fechas/días/horas, tope 300 y confirmación no parcial por candidato; probar preview sin escrituras y límites con Unit.
- [x] 2.5 Implementar en MI06 el caso de uso del dashboard agregando únicamente contratos públicos MI03/MI04/MI05; probar filtros por fechas, promedio de ocupación de asientos confirmados, 8 salidas, alertas de 70 % y aislamiento de empresa/agencia con pruebas Unit.
- [x] 2.6 Implementar el caso de uso de eliminación de modelo condicionado al conteo de vehículos; probar borrado permitido y conflicto con conteo mayor a cero.

## 3. Infraestructura y persistencia

- [x] 3.1 Crear migración nueva de `transport_scheduling` para claves normalizadas de ruta y nombre de tarifa; consolidar sin borrar: canónica = ruta con más viajes, empate = menor UUID, reasignar viajes, desactivar rutas/tarifas duplicadas, normalizar ciudades y crear índice único parcial activo; cubrir el caso Ayacucho/Huanta, backfill e idempotencia con Integration.
- [x] 3.2 Configurar EF e implementar repositorio de claves normalizadas, comparación contra rutas activas/inactivas y protección al reactivar; mantener el índice no único de búsqueda; probar duplicados concurrentes/equivalentes e índice con Integration.
- [x] 3.3 Implementar creación por lote en el coordinador compartido MI03/MI04: bloquear vehículo, revalidar solapes junto con programación individual y persistir cada viaje y sus TripSeat en una transacción; Integration cubre candidatos en conflicto y ausencia de asientos parciales.
- [x] 3.4 Implementar coordinador transaccional para tarifas: bloquear TripSeat, comprobar Held/Confirmed, actualizar tarifa y snapshots elegibles y confirmar antes de invalidar la caché una vez; Integration verifica cambios, snapshots protegidos, rollback y conflicto concurrente de hold.
- [x] 3.5 Exponer desde MI03 el contrato público de salidas próximas con agencia, ruta, vehículo y capacidad, sin acceso directo a tablas desde MI06; probar consulta de ámbito con Integration.
- [x] 3.6 Exponer desde MI04 un contrato público agregado de capacidad y asientos Confirmed por viaje; probar conteos sin datos personales con Integration.
- [x] 3.7 Exponer desde MI05 un contrato público de ventas/pasajes agregados por agencia, canal y fecha, sin pasajeros ni pagos individuales; probar filtros de empresa/agencia y periodos con Integration.
- [x] 3.8 Cambiar el DTO de modelos a `vehicleCount` mediante una consulta agrupada y agregar borrado con bloqueo/constraint segura; Integration verifica 204 sin uso, 409 con cantidad y carrera entre alta de vehículo y borrado.

## 4. API y presentación

- [x] 4.1 Agregar `POST /api/v1/admin/agencies/{agencyId}/trips/batch`, DTOs y documentación Swagger en español para preview/confirmación; probar 400 por rango o límite, 403 por agencia ajena, omisiones y resultado de creación con Integration.
- [x] 4.2 Agregar `GET /api/v1/admin/agencies/{agencyId}/dashboard` en MI06 con `AgencyScope`, ProblemDetails y Swagger; Integration verifica 200 en agencia asignada, 401 sin token, 403 fuera de alcance y ausencia de datos ajenos.
- [x] 4.3 Extender los contratos HTTP de tarifas con `name`/`vehicleCountOfTripsToReprice` o equivalente y modelar respuesta de viajes que se actualizarán; probar validación 400, solapamiento 409 y respuesta de revaloración con Integration.
- [x] 4.4 Agregar `DELETE /api/v1/admin/vehicle-models/{id}` con respuestas Swagger 204/404/409 y detalle `vehicleCount`; probar ambos resultados y autorización con Integration.
- [x] 4.5 Completar respuestas de rutas para exponer ciudades normalizadas y conflicto 409 `Esta ruta ya existe.`; probar creación/edición, duplicado inactivo y activación en Integration.
- [x] 4.6 En `PlatformCompaniesController.cs` y `PlatformVehicleModelsController.cs`, reemplazar `NotFound(Problem(statusCode: 404, title: ...))` por `Problem(statusCode: 404, title: ...)`; verificar `application/problem+json` en Integration.

## 5. Frontend

- [x] 5.1 Extraer `SidePanel` accesible (foco atrapado/restaurado, Escape, body 24 px, espacios de campo, footer fijo) y usarlo en formularios de agencia, agentes, empresa, agencia y usuarios administrativos; alinear labels/selects/checkboxes, ayuda de RUC y pruebas Jest/RTL por panel.
- [x] 5.2 Crear `PasswordInput` con Eye/EyeOff, nombre accesible, `aria-pressed` y foco; usarlo en login pasajero/personal, registro y los tres campos del cambio de contraseña; probar alternancia/retención de valor/foco en Jest/RTL.
- [x] 5.3 Extender `src/frontend/src/lib/format.ts` con fecha/hora y rango Lima y moneda PEN; aplicarlo al dashboard, catálogo, ventanilla, ventas y operaciones, incluidas las pantallas de superadmin (empresas, agencias, cuentas de personal y modelos); no dejar fechas ISO ni segundos en ninguna pantalla del personal; probar los formatos exactos con Jest.
- [x] 5.4 Unificar acciones visibles, estados con punto de 8 px sin fondo y origen/destino en columnas separadas; quitar los indicadores duplicados de Rutas y dejar solo el estado con punto y la acción Activar/Desactivar; quitar las flechas `→` de toda la UI del personal; el reset de contraseña usa `KeyRound` en `AgencyAgentsPage` y `StaffAccountsPage`; dar estilo propio a los checkboxes de “Agencias autorizadas”, con alineación y área clicable completa; cubrir estados y acciones con Jest/RTL.
- [x] 5.5 Crear dashboard en `/admin-agencia` con cuatro KPI, 8 salidas, alertas y gráfica SVG de 14 días por canal; mantener estados loading/error/empty y probar cifras, umbral 70 %, formato local y selector de agencia con Jest/RTL.
- [x] 5.6 Ampliar el drawer de viajes con `Una salida` y `Horario recurrente`, weekdays L–D, atajos exactos `Todos` y `Lun–Vie`, periodos `Esta semana`, `Este mes` y `Próximo mes`, horarios múltiples, duración, preview de incluidos/omitidos y confirmación; probar preview, conflictos, límites y zona Lima con Jest/RTL.
- [x] 5.7 Rediseñar Tarifas por ruta con precio base y chips especiales nombrados, sin selección previa; permitir alta/edición/retiro y mostrar advertencia con N viajes elegibles; probar flujo y errores 400/409 con Jest/RTL.
- [x] 5.8 Rediseñar el editor de modelos como modal ancho de dos columnas, lienzo inicial 3×4, plantillas/copiar modelo, edición de filas/columnas/pisos y acciones de borrar/desactivar según `vehicleCount`; probar scroll, plano, confirmación y conflicto 409 con Jest/RTL.

## 6. Verificación integrada

- [x] 6.1 Completar Integration de migración, dashboard (aislamiento EQ-03), batch preview/commit, tarifa y viajes con holds/ventas, ruta duplicada y borrado de modelo; ejecutar la suite Integration con PostgreSQL Testcontainers.
- [x] 6.2 Actualizar Jest API y `tests/postman/RutaAndina-Sprint2.postman_collection.json` para dashboard, lote dryRun/creación, tarifas nombradas, duplicados normalizados y eliminación 204/409; validar JSON, ejecutar Jest API y Newman.
- [x] 6.3 Verificar que CI ejecute las pruebas nuevas y publique los reportes de cobertura, sin agregar umbrales que hagan fallar CI, y confirmar los jobs relevantes en verde.
- [x] 6.4 Ejecutar `dotnet build`, Unit, Architecture e Integration, `npm run lint`, `npm run build`, Jest frontend con cobertura, Jest API, Newman y `openspec validate --all --strict`; resolver fallos antes de cerrar el change.
