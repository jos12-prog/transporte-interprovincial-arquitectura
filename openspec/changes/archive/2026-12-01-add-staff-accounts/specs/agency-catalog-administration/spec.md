# Spec Delta

## ADDED Requirements

### Requirement: Gestión de agentes por administrador de agencia
La API SHALL permitir a `agency_admin` administrar cuentas `agent` únicamente para una agencia activa asignada al administrador y perteneciente a la empresa de su token.

#### Scenario: Listar agentes de una agencia autorizada
- **WHEN** `agency_admin` consulta `GET /api/v1/admin/agencies/{agencyId}/agents` para una agencia asignada
- **THEN** recibe solo los agentes asociados a esa agencia, sin usuarios de otras agencias o empresas.

#### Scenario: Crear agente de su ámbito
- **WHEN** `agency_admin` crea un agente con nombres, apellidos, correo único, celular peruano de nueve dígitos iniciado en 9 y DNI opcional, para una agencia activa asignada de su empresa
- **THEN** la API crea una cuenta `agent` asignada a esa única agencia, devuelve HTTP 201 y una contraseña temporal de un solo uso conforme a `identity-access`.

#### Scenario: Intentar crear o editar agente fuera del ámbito
- **WHEN** `agency_admin` envía una agencia no asignada o perteneciente a otra empresa, o intenta editar un agente ajeno a su agencia
- **THEN** la API responde HTTP 404 con `ProblemDetails` para recursos fuera del ámbito y no revela ni cambia sus datos.

#### Scenario: Editar, activar o desactivar agente propio
- **WHEN** `agency_admin` actualiza datos de un agente propio o cambia su estado
- **THEN** la API conserva el rol `agent`, mantiene la asignación dentro de la agencia autorizada y responde con el recurso actualizado.

#### Scenario: Restablecer contraseña de agente propio
- **WHEN** `agency_admin` restablece la contraseña de un agente de su agencia
- **THEN** la API devuelve una contraseña temporal de un solo uso y requiere que el agente la cambie en su próximo acceso.

#### Scenario: Rol incorrecto o falta de sesión
- **WHEN** un cliente sin token o con un rol distinto de `agency_admin` accede a los endpoints de agentes
- **THEN** la API responde HTTP 401 o HTTP 403, respectivamente, con `ProblemDetails`.

### Requirement: Interfaz de administración de agentes
La interfaz SHALL ofrecer a `agency_admin` la gestión de agentes de la agencia activa y SHALL revelar contraseñas temporales solo en el momento de su creación o restablecimiento.

#### Scenario: Consultar y administrar el equipo
- **WHEN** `agency_admin` abre la opción `Agentes` del grupo `Equipo`
- **THEN** ve la tabla `Agente (nombre + correo) | Agencia | Estado | Acciones` y puede abrir el formulario lateral `Nuevo agente` o editar, activar, desactivar y restablecer contraseña de un agente autorizado.

#### Scenario: Compartir una contraseña temporal
- **WHEN** se crea o restablece un agente correctamente
- **THEN** la interfaz muestra una sola vez el modal `Contraseña temporal`, permite copiarla e informa `Compártela de forma privada. No se volverá a mostrar.`; el modal solo se cierra con `Ya la copié`.

#### Scenario: Administrador sin agencias asignadas
- **WHEN** `agency_admin` todavía no tiene una agencia autorizada
- **THEN** se muestra el mensaje definido en `platform-administration` sin presentar error ni datos de otra empresa.
