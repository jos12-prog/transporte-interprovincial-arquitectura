# Proposal

## Why

Las cuentas administrativas solo existen hoy por semilla de Development, por lo que la operación real no puede incorporar administradores de agencia ni agentes con su propio ámbito. Este change habilita su alta y ciclo de vida desde las pantallas de superadministración y administración de agencia, con contraseña temporal y cambio obligatorio para reducir el riesgo de credenciales permanentes compartidas.

## What Changes

- MI01 Identidad y Acceso: agregar estado activo, cambio obligatorio de contraseña, emisión única de contraseñas temporales, endpoints de cambio de contraseña y control de acceso inmediato para cuentas desactivadas.
- MI01: permitir al superadministrador administrar administradores de agencia y al administrador de agencia administrar agentes exclusivamente dentro de sus ámbitos autorizados.
- MI02 Empresas y Agencias + MI01: permitir que el formulario de alta de empresa incluya opcionalmente un administrador inicial; la creación de ambos recursos será atómica (todo o nada). El administrador puede iniciar sin agencias y toda agencia nueva se asigna atómicamente a los administradores activos de su empresa.
- Frontend: agregar las pantallas de usuarios administrativos y agentes, formularios laterales, acciones de ciclo de vida y revelación única de la contraseña temporal conforme a Stitch.
- Incorporar pruebas unitarias, de integración, Jest/RTL y Newman para creación, ámbito, estado de cuenta y cambio obligatorio de contraseña.
- Fuera de alcance: correo o enlaces de activación, “Último ingreso”, permisos de cancelar/reprogramar, creación de roles, gestión de pasajeros, recuperación de contraseña, renovación de JWT, auditoría/Outbox y cambios a reglas de venta.

## Capabilities

### New Capabilities

- Ninguna. El cambio amplía comportamientos ya descritos por las capacidades existentes.

### Modified Capabilities

- `identity-access`: ciclo de vida de cuentas de personal, cambio obligatorio de contraseña, rechazo inmediato de cuentas inactivas y cambio de contraseña autenticado.
- `platform-administration`: gestión de administradores de agencia por superadministrador y alta opcional atómica de administrador al crear empresa.
- `agency-catalog-administration`: gestión de agentes por administrador de agencia dentro de agencias autorizadas.

## Impact

- Módulos: MI01 Identidad y Acceso (principal) y MI02 Empresas y Agencias (alta de administrador junto con empresa; se justifica el cruce por el requisito de guardar ambos recursos atómicamente). Host para coordinar la operación multi-módulo y la autorización; frontend superadmin y agencia.
- Persistencia: tabla `identity_access.users` y asignaciones existentes; una migración aditiva para `company_id`, `is_active` y `must_change_password`, con backfill de empresa solo desde asignaciones de MI01. La coordinación de altas de empresa/agencia y asignaciones abarcará MI01 y MI02 sin consultar tablas de otro módulo.
- API: gestión de usuarios administrativos y agentes, cambio de contraseña, y ampliación opcional del contrato de creación de empresa.
- Referencias de análisis: HU27, HU33, HU35 y HU39; RF34, RF39 y RF41; AC04 Seguridad; RC02 y RC03 (aislamiento organizacional y autorización); EQ-03 (pruebas de aislamiento); ADR-05 y ADR-06 (persistencia multiempresa, RBAC y ámbito organizacional).
- Referencias visuales: `design/stitch/superadmin/04-usuarios-administrativos`, `design/stitch/admin-agencia/07-agentes` y `design/stitch/DESIGN.md`.
