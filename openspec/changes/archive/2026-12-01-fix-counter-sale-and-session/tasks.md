# Tasks

## 1. Respuesta de salidas de ventanilla

- [x] 1.1 Agregar `origin` a `CounterDeparture`, mapearlo desde `Trip.OriginCitySnapshot` y actualizar el tipo `CounterDeparture` de TypeScript; verificar que las salidas existentes conservan sus campos y el nuevo campo compila.
- [x] 1.2 Agregar una aserción Integration en `CounterSalesWorkflowApiTests` para que GET departures devuelva el origen real de la ruta; verificar con Testcontainers.

## 2. Fecha y estado de la venta en ventanilla

- [x] 2.1 Incluir `?fecha=YYYY-MM-DD` al navegar desde «Vender» y F2 usando la fecha seleccionada en el dashboard; probar ambas navegaciones con Jest/RTL.
- [x] 2.2 Leer `fecha` en `CounterSalePage` (hoy Lima si falta) y buscar la salida para esa fecha; presentar origen–destino reales. Probar la venta de otra fecha y que muestra su precio y permite cobrar.
- [x] 2.3 Cuando no se encuentre la salida, mostrar el mensaje y enlace a ventanilla, retirar los importes cero sin explicación y deshabilitar Cobrar con motivo visible; probar que no se crea una venta.

## 3. Expiración y recuperación de sesión

- [x] 3.1 Centralizar las llamadas autenticadas del frontend y ante 401 emitir el evento de sesión expirada; excluir login/registro sin Bearer y preservar el comportamiento de 403 («No tienes permiso para esta acción.») y 429. Añadir pruebas Jest del helper.
- [x] 3.2 Conectar el evento a la navegación global: cerrar sesión y redirigir al login correcto con la ubicación actual en `state.from` y `reason: 'expired'`; mostrar el aviso y, tras autenticar, volver solo a una ruta interna permitida para el rol. Probar 401, 403, aviso y retorno con Jest/RTL.
- [x] 3.3 Programar en `AuthContext` el cierre de sesión en `expiresAtUtc`, limpiar el temporizador al cambiar sesión/desmontar y cubrir el vencimiento con fake timers.

## 4. Fecha y hora del checkout

- [x] 4.1 Usar `formatLimaTripDateTime` para las fechas/horas de viaje visibles en las pantallas 05, 06, 07 y 08; añadir pruebas Jest/RTL del mismo formato y verificar la cobertura requerida.

## 5. Verificación final

- [x] 5.1 Ejecutar `dotnet build`, `dotnet test tests/Unit/TransportPlatform.Unit.Tests.csproj`, `npm --prefix src/frontend run build`, `npm --prefix src/frontend test -- --coverage` y `openspec validate fix-counter-sale-and-session --strict`; confirmar cobertura de líneas frontend de al menos 80 %.

## Verificación Integration pendiente del usuario

- `dotnet test tests/Integration/TransportPlatform.Integration.Tests.csproj --no-restore --filter "FullyQualifiedName~CounterSalesWorkflowApiTests" -m:1 -nodeReuse:false`
