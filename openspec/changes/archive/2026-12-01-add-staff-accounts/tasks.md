# Tasks

## 1. Domain — MI01 Identidad y Acceso

- [x] 1.1 Agregar `IsActive` y `MustChangePassword` a `User` con defaults especificados y métodos de dominio para estado, contraseña y asignaciones; cubrir defaults y transiciones con Unit.
- [x] 1.2 Agregar `User.CompanyId` nullable, exigirlo para `agency_admin` y `agent`, mantenerlo null para `super_admin` y `passenger` y validar que todas las asignaciones coincidan; cubrir invariante, asignación válida, repetida y rol inválido con Unit.

## 2. Application — MI01

- [x] 2.1 Definir requests, resultados y validadores públicos para cuentas de personal (correo normalizado único, DNI opcional, celular, CompanyId, rol inmutable y ámbitos permitidos); probar casos válidos e inválidos con Unit.
- [x] 2.2 Implementar casos de uso `CreateStaffAccountUseCase`, `UpdateStaffAccountUseCase`, `SetStaffAccountActiveUseCase`, `ResetStaffPasswordUseCase` y listados por rol/empresa/agencia; cubrir éxito, validación, duplicado y aislamiento con Unit.
- [x] 2.3 Implementar el caso de uso de cambio de contraseña actual validada y política de registro; cubrir contraseña actual incorrecta, política inválida, hash nuevo y limpieza del flag con Unit.
- [x] 2.4 Definir contratos/servicios de autorización para comprobar estado persistido y `MustChangePassword` en solicitudes autenticadas; probar las excepciones de `/auth/me` y `/auth/change-password` y el bloqueo del resto con Unit.

## 3. Infrastructure — MI01/MI02 y Host

- [x] 3.1 Mapear `company_id`, `is_active` y `must_change_password` en `identity_access.users` y crear una sola migración aditiva nueva de `IdentityAccessDbContext`; backfill de `company_id` solo desde `user_agency_assignments` de MI01 y defaults `IsActive=true`, `MustChangePassword=false`; comprobar modelo/snapshot.
- [x] 3.2 Implementar persistencia de altas, edición, estado, reset y asignaciones de usuarios; verificar filtros por empresa/agencia y búsqueda del estado vigente en pruebas del repositorio.
- [x] 3.3 Implementar el generador criptográfico de contraseñas temporales de 12 caracteres y probar longitud, alfabeto permitido y variación sin registrar el secreto.
- [x] 3.4 Extender emisión y validación de JWT para `pwd_change=1` solo cuando corresponde; cubrir tokens de usuario normal, cambio pendiente y token actualizado con Unit.
- [x] 3.5 Coordinar en el Host, con transacción compartida y contratos públicos, (a) creación de empresa más administrador inicial y (b) creación de agencia más asignación a administradores activos de esa empresa; probar commit, rollback y exclusión de otras empresas con Integration.

## 4. Presentation — MI01, MI02 y Host

- [x] 4.1 Exponer y documentar en Swagger los endpoints de cuentas globales, agentes por agencia y cambio de contraseña, con `ProblemDetails`, códigos 400/401/403/404/409 y políticas `SuperAdmin`, `AgencyCatalogAdmin` y `AgencyScope`; verificar autorización y contratos con Integration.
- [x] 4.2 Extender login para denegar personal inactivo con 403 y mensaje acordado, emitir claim de cambio obligatorio y bloquear inmediatamente tokens vigentes de cuentas inactivas o con cambio pendiente, salvo las dos rutas permitidas; verificar flujo completo con Integration.
- [x] 4.3 Extender el alta de empresa con administrador inicial opcional y validar atomicidad; asignar agencias nuevas a todos los administradores activos de la empresa en la misma transacción; probar alta sin admin, alta válida, correo duplicado, sección incompleta y rollback con Integration.
- [x] 4.4 Verificar que cuenta fuera del ámbito responda 404, agencia de otra empresa al asignar admin responda 400, correo duplicado 409, y que las respuestas/listados nunca expongan hashes ni vuelvan a revelar contraseñas temporales con Integration.

## 5. Frontend — superadmin, agencia y autenticación

- [x] 5.1 Añadir “Usuarios administrativos” al menú de superadmin después de Agencias, con ruta protegida, carga de empresas/agencias y estado vacío/error; cubrir navegación y protección con Jest/RTL.
- [x] 5.2 Implementar tabla y drawer de administradores de agencia según `design/stitch/superadmin/04-usuarios-administrativos`, incluyendo empresa, agencias autorizadas, estado y acciones; añadir el bloque opcional de administrador inicial al alta de empresa y cubrir creación/edición con Jest/RTL.
- [x] 5.3 Añadir “Agentes” al grupo “Equipo” después de Tarifas y crear tabla/drawer según `design/stitch/admin-agencia/07-agentes`, limitado a la agencia activa; cubrir carga, lista, formularios y aislamiento de navegación con Jest/RTL.
- [x] 5.4 Implementar modal de contraseña temporal para altas y resets, con copiar, cierre exclusivo mediante “Ya la copié” y el texto de privacidad exacto; probar revelación única, copiar y cierre con Jest/RTL.
- [x] 5.5 Implementar `/personal/cambiar-contrasena` y `/pasajero/cambiar-contrasena`, redirección tras login con cambio pendiente y retorno al inicio del rol tras éxito; mostrar el mensaje de cuenta desactivada y el aviso para empresa sin agencias, con cobertura Jest/RTL.

## 6. Pruebas de contrato y cierre

- [x] 6.1 Agregar Jest API para crear/listar/editar/desactivar/restablecer usuarios, cambio obligatorio, usuario inactivo, 401/403/404/409 y no filtración entre agencias; verificar las pruebas contra API real.
- [x] 6.2 Agregar casos Newman a la colección existente para alta de administrador/agente, cambio de contraseña, estados y aislamiento; usar variables de entorno para contraseñas y verificar JSON válido sin secretos.
- [x] 6.3 Actualizar CI si se agregan variables o pasos de login: reiniciar API antes de suites posteriores a pruebas de límite, esperar `/health`, ejecutar Jest API/Newman sin exportar contraseñas y conservar los artefactos de pruebas.
- [x] 6.4 Ejecutar verificación final: `dotnet build`, Unit, Architecture e Integration, `npm --prefix src/frontend run build`, `npm --prefix src/frontend test -- --coverage`, Jest API, Newman y `openspec validate add-staff-accounts --strict`; corregir fallos y registrar resultados antes de completar la tarea.
