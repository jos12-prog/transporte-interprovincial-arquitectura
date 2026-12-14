# Proposal

## Why

Hoy la publicación en la VM de Azure requiere operaciones manuales de respaldo, actualización del checkout, recreación de servicios y comprobación de salud. Este cambio hace repetible y auditable la entrega después de CI exitoso, y cubre el criterio 12 (CI/CD) de la rúbrica.

## What Changes

- Agregar un workflow `cd.yml` que despliegue automáticamente solo después de un CI exitoso por `push` a `main`, y permita un despacho manual.
- Crear `scripts/deploy/deploy-vm.sh` para serializar despliegues, exigir un estado versionado limpio y `.env`, respaldar PostgreSQL antes de actualizar, avanzar únicamente al SHA verificado, aplicar Compose, verificar todas las réplicas y revertir el código ante una falla de salud.
- Ejecutar una comprobación pública de frontend y búsqueda de viajes desde el runner, y resumir SHA, duración, smoke test y réplicas saludables sin secretos.
- Usar únicamente `ssh`/`bash` del runner y llaves dedicadas guardadas en el environment `production`; conservar verificación estricta de host SSH.
- No modificar `ci.yml`, `e2e.yml`, el código de la aplicación, Caddy ni los datos de la VM durante la preparación de estos artefactos.

## Capabilities

### New Capabilities

- `continuous-deployment`: despliegue continuo protegido de la aplicación en la VM, con respaldo, promoción exacta de SHA, verificación de salud y recuperación automática del código.

### Modified Capabilities

Ninguna. `service-health`, `horizontal-scaling` y `e2e-testing` conservan sus contratos; el workflow E2E seguirá ejecutándose en paralelo y no bloqueará la publicación.

## Impact

- Nuevos archivos previstos: `.github/workflows/cd.yml`, `scripts/deploy/deploy-vm.sh` y la delta spec `specs/continuous-deployment/spec.md`.
- Afecta la automatización de GitHub Actions y la operación de Docker Compose en Azure; no afecta módulos MI01–MI07 ni los contratos de la aplicación.
- IDs funcionales HU/RF/RC/EQ y ADR: no aplican porque no cambia el comportamiento funcional del producto. Se cubre el criterio 12 de CI/CD.
- El usuario configurará la llave SSH y los secrets/variables del environment `production`; el change no los crea ni despliega por sí mismo.
