# Proposal

## Why

La plataforma ya tiene los flujos de compra digital, asistente de viajes, ventanilla y autorización implementados, pero no una verificación de extremo a extremo que recorra la aplicación levantada como en una entrega real. Esta propuesta agrega una suite reproducible con Playwright y un workflow independiente para cubrir el criterio 6 de la rúbrica sin cambiar el comportamiento de la aplicación.

## What Changes

- Crear `tests/e2e/` con Playwright + TypeScript, configuración exclusiva de Chromium, helpers para fechas de Lima y datos de pasajero únicos, README y seis flujos E2E.
- Cubrir compra aprobada y rechazada, validación de datos, asistente, venta de ventanilla y control de acceso por rol.
- Añadir `.github/workflows/e2e.yml`, que levanta Docker Compose con proveedores Fake, espera la salud de API y frontend, ejecuta las pruebas y publica los reportes.
- Mantener secretos fuera del repositorio y de los reportes; tomar la contraseña del agente desde `E2E_AGENT_PASSWORD`.

## Capabilities

### New Capabilities

- `e2e-testing`: recorridos automatizados de los flujos críticos de pasajero, asistente, agente y autorización, con datos de prueba aislados y ejecución reproducible en CI.

### Modified Capabilities

Ninguna. La aplicación y sus contratos no cambian; se agrega una capacidad de verificación de calidad.

## Impact

- Nuevo proyecto de pruebas en `tests/e2e/`, configuración y dependencia de desarrollo Playwright fijada a una versión exacta.
- Nuevo workflow `.github/workflows/e2e.yml`; `ci.yml` permanece intacto.
- Flujos ya existentes de MI01 Identidad y Acceso, MI03 Transporte y Programación, MI04 Reservas y Pasajes, MI05 Ventas y Pagos, y el asistente de búsqueda. No se añaden endpoints ni reglas de negocio.
- Referencias funcionales: HU01–HU09, HU15, HU17–HU18, HU39 y HU45; RF01, RF05–RF10, RF14, RF18–RF25 y RF50; atributos EQ-02 y EQ-03 para los límites de consistencia y acceso ejercitados. Decisiones de arquitectura relacionadas: ADR-03 (API REST), ADR-06 (RBAC y ámbito), ADR-07 (concurrencia), ADR-08 (retención) y ADR-11 (Mercado Pago; en E2E se usa Fake). El change no modifica esas decisiones ni la especificación funcional.
- Fuera de alcance: pruebas de rendimiento/carga, navegador distinto de Chromium, cambios en `docs/`, `docs/evidencias/`, `AGENTS.md`, capturas de evidencia y cambios al comportamiento de la aplicación.
