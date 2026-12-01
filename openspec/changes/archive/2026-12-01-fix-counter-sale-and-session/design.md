# Design

## Context

Ver `proposal.md` y las deltas de `counter-sales` e `identity-access`. El dashboard de ventanilla guarda la fecha en estado, pero la navegación actual a venta solo incluye `tripId`; `CounterSalePage` consulta salidas para hoy y busca allí. `CounterDeparture` entrega destino y datos de vehículo, pero no origen. Las APIs frontend llaman `fetch` directamente en distintos módulos. `AuthProvider` lee la expiración al montar y `RequireRole` ya conserva la ubicación como `state.from`.

## Goals / Non-Goals

**Goals:** fijar la fecha consultada al viaje desde ventanilla hasta el cobro; incluir el origen en el resumen sin consulta entre módulos; unificar el tratamiento de expiración y respuestas 401 autenticadas; homogeneizar las fechas de las pantallas 05–08.

**Non-Goals:** cambiar la lógica de dominio/venta, alterar permisos o límites 403/429, renovar JWT, agregar endpoints, crear migraciones, tocar documentación externa o cambiar el comportamiento de credenciales incorrectas de login.

## Decisions

### Llevar la fecha del dashboard a la venta

Al pulsar «Vender» o F2, construir `/agente/venta/<tripId>?fecha=<YYYY-MM-DD>` con la fecha seleccionada en el dashboard. La pantalla de venta lee `fecha`; si no existe, usa `limaToday()`. La misma fecha se pasa a `getCounterDepartures`, junto con el mapa de asientos existente. Si la búsqueda no contiene el viaje, la UI presenta el estado de no encontrado, enlace a ventanilla y motivo visible; no ofrece un importe de cero ni permite confirmar el cobro. Se conserva compatibilidad con enlaces antiguos sin query al usar hoy como fecha.

### Respuesta de salidas con origen aditivo

Agregar `Origin` al record de aplicación `CounterDeparture`, mapearlo desde `Trip.OriginCitySnapshot` en `EfCounterSaleQueries` y serializarlo como `origin`. Ese snapshot guarda el origen de la ruta al programar el viaje y evita consultar otra tabla/módulo o cambiar datos históricos de un viaje. El contrato TypeScript recibe `origin` y la cabecera presenta `origin – destination`. La prueba de integración valida el valor desde el endpoint real.

### Manejo común de autenticación expirada

Centralizar las solicitudes con Bearer en un helper de frontend usado por todos los clientes API autenticados. Si la respuesta es 401 y el request tenía `Authorization`, el helper emite un evento interno de sesión expirada; no intercepta las llamadas públicas de login/registro. Un boundary montado dentro de `BrowserRouter` escucha el evento, cierra sesión y navega al login de pasajero o personal con la ubicación actual completa (`pathname`, `search`, `hash`) en `state.from` y `reason: 'expired'`. Un 403 conserva la sesión y el mensaje «No tienes permiso para esta acción.»; 429 mantiene el tratamiento actual.

`AuthProvider` programa un temporizador desde `expiresAtUtc`. Cuando vence, emite el mismo evento; el boundary cierra la sesión en esa ejecución y conserva el destino. El login muestra el aviso de expiración. Después de autenticar, solo acepta una ruta `from` interna correspondiente al área y rol autenticados; rutas inválidas o de otro rol llevan al inicio permitido. Para pasajero se reutiliza la validación segura existente y se añade el retorno equivalente para personal.

### Formato único de fecha y hora de viaje

Usar `formatLimaTripDateTime` en las etiquetas de fecha/hora del viaje en selección (05), pasajeros (06), pago (07) y pasaje emitido (08), conservando la zona `America/Lima` y la forma `lun 30 nov · 16:00`. El formato se limita a la fecha/hora del viaje y no cambia fechas de emisión, vencimientos ni formatos de reporte.

### Pruebas

Jest/RTL cubre selección y venta de fecha distinta, ausencia del viaje y bloqueo de cobro, respuesta 401 con sign-out/redirección/aviso/retorno, expiración con temporizadores falsos, preservación del mensaje 403 y formato homogéneo de fecha en pantallas 05–08. La prueba de integración comprueba `origin` en GET departures. Mantener cobertura de líneas frontend en al menos 80 %.

## Risks / Trade-offs

- [Una llamada simultánea podría recibir varios 401] → El boundary hace el cierre/redirección idempotente una vez que no hay sesión activa.
- [Un temporizador puede ejecutarse tarde si el navegador suspende la pestaña] → Revalidar `expiresAtUtc` al recuperar visibilidad y al procesar una respuesta autenticada; el JWT sigue siendo rechazado por backend una vez expirado.
- [Clientes actuales podrían depender de la forma de las salidas] → `origin` es un campo JSON nuevo y aditivo; conservar nombres y tipos existentes.
- [El origen snapshot puede diferir de una ruta editada posteriormente] → Los viajes conservan la ruta/origen con que fueron programados, consistente con los datos snapshot ya usados para destino y venta.

## Migration Plan

No hay migración de base de datos. Desplegar API y frontend; los consumidores antiguos ignoran `origin`. Verificar la fecha en el flujo ventanilla, cobrar una salida de otro día, comprobar expiración y retorno de sesión, y revisar fechas en checkout. El rollback del frontend restaura clientes anteriores sin afectar almacenamiento; el campo adicional de API puede permanecer.

## Open Questions

Ninguna.
