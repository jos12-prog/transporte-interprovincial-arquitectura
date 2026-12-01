# Design

## Context

MI01 ya persiste `User` y `UserAgencyAssignment` en `identity_access`, valida credenciales con `IPasswordHasher` y emite JWT de 60 minutos con `sub`, `role`, `company_id` y `agency_ids`. Hoy no hay estado de cuenta ni cambio de contraseña obligatorio. La autorización `AgencyScope` usa claims y el contrato público de MI02 para verificar agencias, pero no vuelve a consultar el estado actual del usuario.

MI02 expone la creación de empresas y agencias en `PlatformCompaniesController`; MI01 no tiene endpoints para gestionar cuentas de personal. El Host ya coordina transacciones entre DbContexts de módulos con conexión y transacción compartidas, como en `CounterSaleTransactionCoordinator`. Las interfaces visuales de referencia son `design/stitch/superadmin/04-usuarios-administrativos`, `design/stitch/admin-agencia/07-agentes` y `design/stitch/DESIGN.md`.

## Goals / Non-Goals

**Goals:** cuentas administrativas gestionables en operación normal, alcance organizacional actualizado inmediatamente y cambio seguro de contraseña temporal; alta atómica entre identidad y empresa/agencia.

**Non-Goals:** correo, enlaces de activación, recuperación de contraseña, permisos de venta configurables, auditoría/Outbox, gestión de pasajeros o cambios a reglas de reservas, ventas y pagos.

## Decisions

### Estado y credenciales en MI01

- Agregar `CompanyId` (`Guid?`), `IsActive` y `MustChangePassword` a `User`. `super_admin` y `passenger` tienen `CompanyId=null`; `agency_admin` y `agent` requieren `CompanyId` no vacío. Los defaults de estado son `IsActive=true` y `MustChangePassword=false`; los usuarios de Development conservan `MustChangePassword=false`.
- Persistir `company_id`, `is_active` y `must_change_password` como columnas en la misma migración aditiva nueva de `identity_access.users`. `company_id` es nullable; los flags tienen defaults compatibles con filas existentes. El backfill de `company_id` lee solo `identity_access.user_agency_assignments` y copia el `company_id` existente por `user_id`; no consulta otros esquemas ni migra empresas para cuentas sin asignaciones. No editar migraciones aplicadas.
- Emitir contraseñas temporales aleatorias criptográficamente seguras de 12 caracteres. El hash se guarda en el repositorio; el texto temporal solo se devuelve en la respuesta de creación/restablecimiento y no se vuelve a incluir en listados, detalles, logs ni Postman.
- Extender la emisión/validación del JWT para incluir `pwd_change=1` cuando corresponde. Una validación autenticada consulta el estado persistido para que la desactivación y el cambio obligatorio sean efectivos en la siguiente solicitud, incluso con tokens ya emitidos. Se permite solamente `GET /api/v1/auth/me` y `POST /api/v1/auth/change-password` mientras se exige el cambio. El cambio verifica la contraseña actual, aplica la política del registro existente, persiste el hash nuevo, limpia la bandera y devuelve un token actualizado.
- Alternativa descartada: depender solo del vencimiento de JWT o de sus claims originales; dejaría activas sesiones emitidas antes de una desactivación o un restablecimiento. La consulta de estado evita esa ventana, con una lectura adicional por solicitud autenticada.

### Límites de módulo y transacciones

- MI01 conserva la propiedad de `User`, `CompanyId`, `IsActive`, `MustChangePassword`, hash, rol y `UserAgencyAssignment`. MI02 conserva la propiedad de `Company` y `Agency`. Los listados obtienen nombres de empresa/agencia mediante contratos públicos de MI02; no consultan tablas de otro esquema.
- Exponer contratos de aplicación para crear/listar/editar/desactivar/restablecer cuentas, validar ámbitos y actualizar asignaciones. Los controladores solo traducen request/response y errores.
- Las rutas de personal serán `GET/POST /api/v1/admin/staff-users`, `PUT/PATCH/POST /api/v1/admin/staff-users/{id}[/active|/reset-password]`, y `GET/POST /api/v1/admin/agencies/{agencyId}/agents` con `PUT/PATCH/POST` sobre `/agents/{id}[/active|/reset-password]`. El cambio de contraseña será `POST /api/v1/auth/change-password`.
- Los endpoints globales requieren `SuperAdmin`. Los endpoints de agentes requieren `AgencyCatalogAdmin` más `AgencyScope`; el ID de agencia sale de la ruta y el administrador solo gestiona agentes de esa agencia. Cuentas fuera del ámbito responden 404 para no revelar su existencia; una agencia de empresa distinta al crear un administrador responde 400. Correo duplicado responde 409 con el detalle indicado en las specs.
- La creación opcional de empresa con administrador inicial y la creación de agencia con asignación a todos los administradores activos se coordinan en el Host con una transacción PostgreSQL compartida entre los DbContexts MI01/MI02, siguiendo el patrón de `CounterSaleTransactionCoordinator`. El Host llama contratos públicos; no hay consultas cruzadas de tablas. Un error revierte todos los cambios de cada operación.
- Un administrador inicial puede tener cero agencias únicamente al crearse opcionalmente junto con su empresa, pero siempre conserva `User.CompanyId`. Al crearse una agencia de esa empresa, se agrega la asignación a cada `agency_admin` activo con el mismo `CompanyId` en la misma transacción. El espacio de trabajo con cero agencias muestra el mensaje acordado; no interpreta el caso como autorización denegada.
- El endpoint de alta normal o edición de `agency_admin` exige una o más agencias de una sola empresa. Un `agency_admin` crea agentes para una sola agencia asignada de la empresa del token.

### API y validaciones

- Requests de usuario contienen nombres, apellidos, DNI opcional, correo único, celular y (según rol) empresa/agencia(s). No se permiten cambios de rol por los endpoints de edición; estos conservan `agency_admin` o `agent`.
- Aplicar las validaciones de formato existentes del registro para correo, DNI opcional y celular. El claim JWT `company_id` sale siempre de `User.CompanyId`, también si un administrador todavía no tiene agencias; las asignaciones de agencia deben coincidir con ese `CompanyId`. Una referencia a agencia fuera de la empresa al asignar administradores responde 400; un agente/usuario ajeno al alcance responde 404. Las respuestas de autenticación/autorización usan `ProblemDetails` y no filtran cuentas ni ámbitos ajenos.
- En el login una cuenta de personal inactiva no recibe token (403 y mensaje acordado). Una cuenta activa con cambio pendiente recibe un token con `pwd_change=1`; las demás responden como hoy.

### Interfaz

- Superadmin: añadir “Usuarios administrativos” tras Agencias. La tabla muestra Usuario (nombre/correo), Empresa, Agencias autorizadas, Estado y acciones; el drawer de alta/edición y la sección opcional “Administrador de la empresa” respetan la referencia Stitch. La cuenta opcional inicial se crea como parte atómica del alta de empresa.
- Administración de agencia: añadir “Agentes” bajo el grupo “Equipo” después de Tarifas. Tabla Agente (nombre/correo), Agencia, Estado y Acciones. Solo se presentan datos de la agencia activa autorizada.
- Alta y restablecimiento presentan la contraseña temporal una única vez en el modal especificado, con botón copiar y cierre exclusivo mediante “Ya la copié”. No se afirma que se envió correo.
- La pantalla de cambio comparte formulario de contraseña actual, nueva y confirmación para `/personal/cambiar-contrasena` y `/pasajero/cambiar-contrasena`. Tras login con `mustChangePassword`, redirige allí y, al completar, navega al inicio correspondiente al rol. Un `agency_admin` sin agencias ve el mensaje acordado.
- Para las referencias de layout/estilo, usar `design/stitch/superadmin/04-usuarios-administrativos`, `design/stitch/admin-agencia/07-agentes`, `design/stitch/personal/01-login` y `design/stitch/DESIGN.md`; excluir “Último ingreso”, permisos de cancelar/reprogramar y copy de envío de enlace.

## Risks / Trade-offs

- [La lectura de estado del usuario agrega carga a las solicitudes autenticadas] → usar la consulta mínima por `sub` e índice de PK; no cachear el estado para garantizar desactivación inmediata.
- [La coordinación MI01/MI02 puede dejar una empresa o agencia incompleta ante fallos] → compartir conexión/transacción en el Host y probar rollback en Integration.
- [La contraseña temporal se expone en la pantalla al personal administrador] → respuesta de una sola vez, no persistirla en cliente, logs, telemetría ni colección Postman; modal con instrucción de compartirla privadamente.
- [El contrato actual de edición de empresa no contiene usuario inicial] → mantener intactos `PUT /companies/{id}` y añadir los campos opcionales solo al alta; si la sección de administrador se omite por completo, se crea únicamente la empresa. Si se inicia pero queda incompleta o inválida, se rechaza toda la operación y no se crea la empresa.

## Migration Plan

1. Crear una sola migración nueva de `IdentityAccessDbContext` para `company_id`, `is_active` y `must_change_password`; copiar los company_id disponibles desde las asignaciones de MI01 y usar defaults `true` y `false` para los flags.
2. Desplegar aplicación que aplica la migración y mantiene compatibles los usuarios existentes, incluido el seed de Development.
3. Habilitar creación/gestión de cuentas y el guard de estado; las cuentas nuevas requieren cambio en su primer login.
4. Rollback: revertir la migración solo después de volver a una versión que no lea los dos campos; antes de ello, deshabilitar el despliegue nuevo. Los usuarios/cuentas creados por las nuevas rutas requieren decisión operativa antes de retirar el change y no se borran automáticamente.

## Open Questions

Sin preguntas pendientes.

## Decisiones menores durante apply

- La contraseña nueva de los flujos de alta/restablecimiento se pasa por variables de entorno locales de Postman y CI; la colección no incluye contraseñas ni escribe la temporal en variables de colección.
- La edición normal de un administrador conserva su empresa y requiere al menos una agencia válida de esa misma empresa; el caso sin agencias queda limitado al administrador inicial creado junto con la empresa.
- El formulario de cambio usa la política mínima de 8 caracteres ya aplicada al registro y exige confirmar la nueva contraseña antes de llamar a la API.
