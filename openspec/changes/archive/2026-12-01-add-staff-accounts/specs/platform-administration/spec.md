# Spec Delta

## ADDED Requirements

### Requirement: Gestión de administradores de agencia por superadministrador
La API SHALL permitir a `super_admin` consultar y administrar cuentas `agency_admin`, sus datos públicos, empresa, agencias autorizadas y estado, sin permitir asignar agencias de empresas distintas.

#### Scenario: Listar administradores por empresa y rol
- **WHEN** `super_admin` consulta `GET /api/v1/admin/staff-users` con `companyId` o `role=agency_admin`
- **THEN** recibe únicamente cuentas administrativas que coinciden con los filtros, empresa y agencias autorizadas.

#### Scenario: Crear o editar administrador
- **WHEN** `super_admin` crea o edita un administrador con nombres, apellidos, DNI opcional, correo único, celular peruano de nueve dígitos iniciado en 9 y una o más agencias de una sola empresa
- **THEN** la cuenta queda con rol `agency_admin`, la empresa y asignaciones indicadas, y la respuesta usa HTTP 201 al crear o HTTP 200 al editar.

#### Scenario: Agencia de otra empresa o correo duplicado
- **WHEN** se asigna una agencia perteneciente a otra empresa o un correo ya registrado
- **THEN** la API responde HTTP 400 para la agencia de otra empresa o HTTP 409 con `ProblemDetails` y detalle `Ya existe un usuario con ese correo.` para el correo duplicado, sin cambios parciales.

#### Scenario: Estado y restablecimiento de administrador
- **WHEN** `super_admin` activa, desactiva o restablece la contraseña de un administrador
- **THEN** la API actualiza el estado o devuelve una contraseña temporal de un solo uso según el contrato de `identity-access`.

#### Scenario: Solicitud sin rol autorizado
- **WHEN** una solicitud sin token o con un rol distinto de `super_admin` accede a `/api/v1/admin/staff-users`
- **THEN** la API responde HTTP 401 o HTTP 403, respectivamente, con `ProblemDetails`.

### Requirement: Alta de administrador inicial con empresa
La creación de una empresa SHALL permitir opcionalmente crear en la misma operación un administrador inicial de esa empresa, y ambos recursos SHALL confirmarse o revertirse juntos.

#### Scenario: Crear empresa con administrador inicial
- **WHEN** `super_admin` crea una empresa e incluye datos válidos del administrador inicial
- **THEN** la empresa y la cuenta `agency_admin` se crean atómicamente; la cuenta puede iniciar sin agencias asignadas.

#### Scenario: Falla al crear la cuenta inicial
- **WHEN** los datos del administrador inicial son inválidos, duplican un correo o fallan sus restricciones
- **THEN** la operación responde con el error correspondiente y no persiste la empresa ni una cuenta parcial.

#### Scenario: Crear empresa sin administrador inicial
- **WHEN** `super_admin` crea una empresa sin completar la sección opcional de administrador
- **THEN** se crea únicamente la empresa con el contrato y respuesta existentes.

### Requirement: Asignación de agencias nuevas a administradores activos
Al crear una agencia, la plataforma SHALL asignarla automáticamente a todos los administradores `agency_admin` activos de la misma empresa, dentro de la transacción de creación de la agencia.

#### Scenario: Crear agencia para empresa con administradores activos
- **WHEN** `super_admin` crea una agencia para una empresa con uno o más administradores activos
- **THEN** la agencia y las asignaciones de todos esos administradores se confirman atómicamente y la agencia queda en sus ámbitos autorizados.

#### Scenario: Crear agencia para empresa sin administradores activos
- **WHEN** `super_admin` crea una agencia para una empresa sin administradores activos
- **THEN** la agencia se crea sin asignaciones de administrador y no se altera ninguna otra empresa.

#### Scenario: Administrador inicial sin agencias
- **WHEN** una cuenta `agency_admin` de una empresa todavía no tiene agencias autorizadas y accede a su espacio de trabajo
- **THEN** la interfaz muestra `Tu empresa aún no tiene agencias. Pide al superadministrador que registre una.` en lugar de un error de autorización.

### Requirement: Interfaz de usuarios administrativos de plataforma
La interfaz SHALL permitir al superadministrador gestionar administradores de agencia desde el menú de plataforma conforme a la pantalla Stitch correspondiente.

#### Scenario: Consultar y gestionar administradores
- **WHEN** `super_admin` abre `Usuarios administrativos`
- **THEN** ve las columnas Usuario (nombre y correo), Empresa, Agencias autorizadas, Estado y Acciones, y puede crear, editar, activar, desactivar o restablecer cuentas.

#### Scenario: Alta inicial opcional al crear empresa
- **WHEN** `super_admin` registra una empresa con la sección `Administrador de la empresa` completa
- **THEN** se crea el administrador inicial atómicamente y la interfaz revela la contraseña temporal con `Compártela de forma privada. No se volverá a mostrar.` y exige cerrar con `Ya la copié`.
