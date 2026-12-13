# Design

## Context

See `proposal.md` for motivation and `specs/e2e-testing/spec.md` for the behavior contract. La UI expone campos etiquetados en `src/frontend/src/components/passenger/SearchForm.tsx` y `src/frontend/src/pages/auth/RegisterPage.tsx`; el mapa presenta cada asiento como botón `Asiento N, Libre` en `src/frontend/src/components/seats/SeatLayoutView.tsx`. `PassengerCheckoutPages.tsx` publica los botones Fake «Simular pago aprobado» y «Simular rechazo», la confirmación y las descargas. `AssistantPanel.tsx` expone un diálogo y una región `log`. `CounterSalesPages.tsx` nombra la acción de venta por destino. `RequireRole.tsx` y `App.tsx` definen redirección y rutas protegidas.

El servicio de desarrollo usa `DevelopmentDataSeeder.cs` con salidas diarias desde Ayacucho a Huanta a las 06:00, 09:00 y 14:00 y viajes a Cangallo. El registro (`RegisterPage.tsx`) termina en `/pasajero/login`; el test inicia sesión con la cuenta recién creada y sigue el `returnTo` seguro al mapa. Compose ya tiene `PAYMENTS_PROVIDER=Fake` y `ASSISTANT_PROVIDER=Fake` por defecto, y el workflow `ci.yml` contiene el patrón actual para generar llaves temporales y credenciales.

Para conservar el destino de selección mientras el pasajero elige «Regístrate gratis», `LoginPage` pasa únicamente el valor normalizado por `safePassengerReturnTo`. `RegisterPage` ya conserva ese valor en el enlace «Inicia sesión» y en el estado de navegación posterior al registro. Solo rutas internas válidas bajo `/pasajero/` se aceptan; URL externas, `//`, barras invertidas, login/registro y rutas de otros roles se descartan.

## Goals / Non-Goals

**Goals:**

- Aislar las pruebas de navegador en `tests/e2e/`, sin acoplar la suite a Jest del frontend o API.
- Hacer repetibles los flujos aunque cambie el día local, el inventario de asientos o se ejecute más de una vez.
- Mantener una demo visible del flujo principal, utilizable desde PowerShell y CI en Ubuntu.
- Obtener un informe HTML y resultados brutos aun cuando falle un test.

**Non-Goals:**

- Cambiar UI, APIs, reglas de negocio, semillas ni configuración general de `ci.yml`.
- Probar Mercado Pago real, Anthropic real, WhatsApp real, concurrencia o carga.
- Incluir Firefox/WebKit, capturas de evidencia para el curso o automatizar la regeneración de documentación.

## Decisions

### Proyecto aislado y dependencias fijadas

Crear `tests/e2e/package.json` como proyecto privado TypeScript con versiones exactas sin rangos: `@playwright/test` **1.66.0**, `typescript` **5.7.2** y `@types/node` **22.10.1** (las dos últimas ya se usan en `tests/api/package.json`), y `cross-env` **10.1.0**. Versionar el `package-lock.json` generado. Se elige el runner oficial para mantener navegador y aserciones integrados; los pins evitan que una instalación limpia cambie el comportamiento. La versión estable de Playwright se verificó en el registro de npm al preparar la propuesta ([@playwright/test en npm](https://www.npmjs.com/package/%40playwright/test?activeTab=versions)); `cross-env` permite la demo sin sintaxis exclusiva de shell ([cross-env en npm](https://www.npmjs.com/package/cross-env?activeTab=versions)). Node 22.20.0 es el runtime fijado por el workflow frontend/API actual.

Scripts: `test` ejecuta `playwright test`; `test:headed` corre toda la suite con `--headed`; `demo` corre solo `specs/compra-pasajero.spec.ts` con `--headed` y `E2E_SLOW_MO=600`; `report` abre `playwright-report` con `playwright show-report`. La configuración usa Chromium, `baseURL = E2E_BASE_URL ?? http://localhost:3000`, un worker y `fullyParallel: false`, retry 1 solo en CI, trace `on-first-retry`, screenshot `only-on-failure`, video `off`, locale `es-PE`, timezone `America/Lima`, reporters `list` + `html` en `playwright-report` con `open: never`, y timeout de 60 s.

### Selectores accesibles y fixtures aislados

Preferir `getByRole`, `getByLabel` y texto visible, acotando a una tarjeta, diálogo o sección cuando haya acciones repetidas. Para asientos, seleccionar el primer botón cuyo nombre accesible coincida con `Asiento N, Libre`; no fijar número de asiento. El resultado tiene una acción «Elegir asiento», el asistente se abre por «Asistente», su conversación usa `role=log`, y los pagos Fake se identifican por sus nombres visibles. El test de venta usa la acción accesible `Vender viaje a Huanta` y rellena campos por etiqueta. No se planifica `data-testid`: la inspección no halló un selector necesario que no pudiera expresarse por rol, etiqueta o texto.

`support/dates.ts` produce mañana como fecha calendario Lima usando desplazamiento UTC−05:00 fijo, según la instrucción del proyecto de evitar que los viajes de hoy ya hayan partido. Los escenarios de búsqueda usan Ayacucho–Huanta y el seed diario; Cangallo se usa cuando el flujo del asistente requiere esa ciudad o se valida contra la ruta sembrada. Cada test crea correo `e2e+<timestamp>@rutaandina.test`, DNI de ocho dígitos derivado del timestamp, celular válido `9` + ocho dígitos y una contraseña fuerte generada solo en memoria. La prueba de agente lee `E2E_AGENT_PASSWORD`; si está ausente, se marca `test.skip` con motivo, sin usar una contraseña por defecto.

Cada archivo que requiera sesión crea su pasajero una sola vez y reutiliza su sesión Playwright/storageState bajo `tests/e2e/.auth/`, excluido de Git. La prueba de agente reutiliza `agente@andesexpress.test` y no inicia sesión repetidamente, para respetar los límites por IP de login/asistente. La selección dinámica del primer asiento libre y los datos únicos reducen colisiones entre ejecuciones. Las pruebas consultan el mapa antes de seleccionar: dentro de la fecha elegida prueban las salidas en orden y, si no hay asientos suficientes, repiten la búsqueda para pasado mañana. No requieren borrar ni recrear volúmenes ni alteran los datos locales del usuario. El runner de GitHub Actions es efímero; su limpieza baja únicamente los servicios Compose y borra las llaves temporales de ese job.

### Organización de los seis recorridos

Un archivo por flujo: `compra-pasajero.spec.ts`, `pago-rechazado.spec.ts`, `validaciones.spec.ts`, `asistente.spec.ts`, `ventanilla-agente.spec.ts` y `acceso.spec.ts`. La compra aprobada registra al pasajero, inicia sesión tras el alta, reanuda el mapa, elige dos asientos disponibles, completa datos distintos, simula aprobación, espera un QR por asiento, captura dos eventos de descarga PDF y verifica la reserva en Mis viajes. Si una salida no tiene suficientes asientos, el helper comprueba la siguiente salida de la misma fecha y luego pasado mañana; nunca borra datos persistidos. El rechazo usa una retención de un asiento y luego aprueba. Validaciones verifican DNI de siete dígitos y celular inválido y comprueban que no haya términos de validación en inglés. El asistente cubre viaje permitido, ciudad no soportada y FAQ fija; acceso al mapa oculta el asistente. Ventanilla inicia sesión con la cuenta sembrada, busca una salida con asientos disponibles y confirma una venta. Acceso comprueba la redirección sin sesión y los roles incompatibles.

### Workflow E2E independiente

Crear solo `.github/workflows/e2e.yml`, sin editar `ci.yml`. Se ejecuta en push a `main` y `workflow_dispatch`; `contents: read`; `WHATSAPP_PROVIDER=Fake`. Copia del job `api` la generación efímera de llaves, contraseña del agente y demás variables de entorno de prueba, con el mismo `IDENTITY_SEED_AGENT_PASSWORD=CI-agent-password-2026` que `E2E_AGENT_PASSWORD`. Arranca `docker compose up --build -d`, espera con hasta 60 intentos a `http://localhost:8080/health` y después `http://localhost:3000/`, instala Node 22.20.0 con caché para `tests/e2e/package-lock.json`, corre `npm ci`, `npx playwright install --with-deps chromium` y `npm test` con `CI=true` y `E2E_BASE_URL`. Un paso `if: always()` sube `playwright-report/**` y `test-results/**` como `e2e-report`; otro cleanup `if: always()` ejecuta `docker compose down --remove-orphans` y elimina `.secrets/jwt`.

## Risks / Trade-offs

- [Los flujos confirmados consumen asientos del seed] → los helpers inspeccionan la disponibilidad real, prueban las otras salidas de la fecha y usan pasado mañana como fallback; no se borra ni recrea el volumen local.
- [Los tiempos de arranque del Compose pueden variar] → esperar salud del API y frontend con el patrón de 60 intentos ya usado por CI, y permitir hasta 60 s por test.
- [Un proveedor Fake puede no representar fallos de un proveedor externo real] → esta suite verifica integración de interfaz y contratos en modo Fake; los flujos reales quedan fuera de alcance.
- [El proveedor Fake del asistente depende de configuración de entorno] → fijar `ASSISTANT_PROVIDER=Fake` en Compose/CI para no depender de una clave Anthropic.

## Migration Plan

No hay migración de aplicación ni de datos. Para desarrollo local: levantar Compose, instalar los paquetes de `tests/e2e` con `npm ci`, instalar Chromium y correr `npm test`; usar `npm run demo` para la compra visible. En CI, el workflow construye y destruye un stack y volumen aislados. Rollback: eliminar `tests/e2e/` y `.github/workflows/e2e.yml`; no requiere cambios sobre datos ni contratos.

## Open Questions

Ninguna pendiente para esta propuesta.
