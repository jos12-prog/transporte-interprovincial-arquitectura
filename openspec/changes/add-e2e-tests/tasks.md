# Tasks

## 1. Estructura y configuración

- [x] 1.1 Crear `tests/e2e/package.json`, fijar versiones exactas de `@playwright/test`, TypeScript, `@types/node` y `cross-env`, agregar scripts `test`, `test:headed`, `demo` y `report`, y generar `package-lock.json`; verificar instalación limpia con `npm ci`.
- [x] 1.2 Crear `playwright.config.ts` con Chromium, base URL por entorno, ejecución secuencial, retries/trace/capturas, locale es-PE, zona Lima, timeout de 60 s y reportes `list` + HTML; crear `.gitignore` para `node_modules/`, `test-results/`, `playwright-report/` y `.auth/`; verificar configuración y exclusiones.
- [x] 1.3 Escribir `tests/e2e/README.md` con los comandos locales indicados en el design, variable `E2E_AGENT_PASSWORD`, proveedores Fake y fallback de disponibilidad; no recomendar borrar/recrear volúmenes y comprobar que no incluye contraseñas.

## 2. Helpers y datos de prueba

- [x] 2.1 Implementar `support/dates.ts` para obtener mañana calendario en Lima con UTC−05:00 fijo; verificar límites de cambio de día con pruebas Unit del helper.
- [x] 2.2 Implementar `support/passenger.ts` con correo, DNI, celular y contraseña únicos generados en memoria; verificar formatos y unicidad en pruebas Unit sin persistir secretos.
- [x] 2.3 Implementar `support/env.ts` para cargar `E2E_AGENT_PASSWORD` y omitir con explicación la prueba de agente cuando no está definida; verificar ambos casos sin emitir la contraseña.
- [x] 2.4 En `LoginPage`, pasar al enlace «Regístrate gratis» solo el `returnTo` aceptado por `safePassengerReturnTo`; conservarlo en el salto de `RegisterPage` a login y probar con Jest ambos enlaces y el rechazo de destinos externos.

## 3. Recorridos E2E

- [x] 3.1 Crear `specs/compra-pasajero.spec.ts`: búsqueda Ayacucho–Huanta para mañana, registro y login con retorno al mapa, escoger dos asientos libres, pasajeros distintos, pago aprobado, códigos/QR, dos descargas PDF y reserva en Mis viajes; probar siguientes salidas y luego pasado mañana si no hay asientos suficientes, sin borrar datos locales.
- [x] 3.2 Crear `specs/pago-rechazado.spec.ts`: una retención de un asiento disponible según mapa, rechazo con mensaje en español y reintento aprobado; verificar que el flujo termina con pasaje emitido.
- [x] 3.3 Crear `specs/validaciones.spec.ts`: comprobar errores en español para DNI de siete dígitos y celular inválido, y ausencia de `required`, `invalid` y `must` en la página; verificar que no se completa la solicitud inválida.
- [x] 3.4 Crear `specs/asistente.spec.ts`: resultado para Huanta mañana, respuesta fija para Lima y FAQ de reserva; verificar que el asistente deja de mostrarse al entrar al mapa/checkout.
- [x] 3.5 Crear `specs/ventanilla-agente.spec.ts`: iniciar sesión con el agente sembrado, encontrar una salida Huanta con asientos libres (mañana y, si hace falta, pasado mañana), vender un asiento y ver la confirmación; comprobar `test.skip` informativo cuando falta la variable de entorno.
- [x] 3.6 Crear `specs/acceso.spec.ts`: redirección de `/pasajero/pasajes` sin sesión y rechazo de rutas `/agente` y `/superadmin` para pasajero autenticado; verificar los destinos/estados de acceso.
- [x] 3.7 Ejecutar los seis specs en secuencia contra el stack local, revisar que toda navegación usa roles, etiquetas o texto visible y que la selección del asiento es dinámica; cualquier `data-testid` imprescindible debe justificarse aquí y limitarse al componente afectado.

## 4. Integración continua

- [x] 4.1 Crear `.github/workflows/e2e.yml` para push a `main` y `workflow_dispatch`, generar credenciales efímeras y JWT como el job API existente, usar proveedores Fake y arrancar Compose; verificar sintaxis YAML y que `ci.yml` no cambia.
- [ ] 4.2 Agregar esperas de salud de API y frontend, instalación Node 22.20.0/`npm ci`/Chromium, ejecución Playwright y subida `if: always()` del artefacto `e2e-report`; agregar cleanup `if: always()` con `docker compose down --remove-orphans` (sin borrar volúmenes) y borrado de llaves temporales; verificar ejecución satisfactoria del workflow.

## 5. Verificación local y cierre

- [x] 5.1 El usuario ejecuta la verificación local descrita en README: `docker compose up -d --build`, `npm ci`, instalación Chromium, `npm test`, `npm run demo` y `npm run report`; registrar el resultado y mantener pendiente cualquier flujo que falle. (Ejecución a cargo del usuario.)
- [x] 5.2 Validar `openspec validate add-e2e-tests --strict` y confirmar que los artefactos de Playwright no contienen contraseñas, tokens ni datos personales reales.
