# platform-administration Specification

## Purpose

Permite al superadministrador mantener el catálogo común de empresas, agencias y modelos de vehículos de la plataforma, con autorización central y protección de los datos y planos ya utilizados.

## Requirements

### Requirement: Administración de empresas
La API SHALL permitir al rol técnico `super_admin` registrar, consultar y actualizar empresas de transporte, incluyendo su estado activo.

#### Scenario: Crear una empresa
- **WHEN** un superadministrador envía los datos válidos de una empresa
- **THEN** la API crea la empresa y responde HTTP 201 con su identificador y estado.

#### Scenario: Validación de empresa
- **WHEN** los datos requeridos de una empresa son inválidos o incumplen una restricción de unicidad definida
- **THEN** la API responde HTTP 400 para datos inválidos o HTTP 409 para conflicto, mediante `ProblemDetails`, y no persiste cambios parciales.

#### Scenario: Acceso sin autorización de superadministrador
- **WHEN** una solicitud sin autenticación o con cualquier rol distinto de `super_admin` invoca la administración de empresas
- **THEN** la API responde HTTP 401 o HTTP 403, respectivamente, mediante `ProblemDetails`, sin revelar ni modificar información administrativa.

### Requirement: Administración de agencias por empresa
La API SHALL permitir al rol técnico `super_admin` registrar, consultar y actualizar agencias pertenecientes a una empresa, incluyendo su estado activo.

#### Scenario: Crear agencia asociada
- **WHEN** un superadministrador registra una agencia y referencia una empresa existente
- **THEN** la API crea la agencia asociada únicamente a esa empresa y responde HTTP 201.

#### Scenario: Empresa de referencia inexistente
- **WHEN** la solicitud de agencia referencia una empresa que no existe
- **THEN** la API responde HTTP 404 con `ProblemDetails` y no crea la agencia.

#### Scenario: Datos de agencia inválidos
- **WHEN** faltan datos obligatorios o la empresa asociada está desactivada
- **THEN** la API responde HTTP 400 con `ProblemDetails` y no persiste la agencia.

### Requirement: Activación y desactivación de empresas y agencias
La API SHALL permitir al rol técnico `super_admin` activar o desactivar empresas y agencias sin eliminarlas físicamente.

#### Scenario: Desactivar una empresa o agencia
- **WHEN** el superadministrador cambia el estado de una empresa o agencia activa a inactiva
- **THEN** el registro se conserva y los viajes asociados dejan de aparecer en la búsqueda pública.

#### Scenario: Reactivar un registro
- **WHEN** el superadministrador activa una empresa o agencia previamente desactivada
- **THEN** su estado queda activo y los viajes elegibles pueden volver a aparecer en la búsqueda pública.

#### Scenario: Operación repetida sobre estado ya aplicado
- **WHEN** se solicita activar un registro activo o desactivar uno ya inactivo
- **THEN** la operación responde de forma idempotente con el estado final y no duplica efectos secundarios.

### Requirement: Catálogo global de modelos de vehículo
La API SHALL permitir al rol técnico `super_admin` crear, consultar y actualizar los modelos globales de vehículo, incluyendo nombre visible, capacidad y plano numerado de asientos.

#### Scenario: Crear modelo con plano válido
- **WHEN** un superadministrador registra un modelo cuyo plano contiene asientos numerados con posiciones válidas y únicas
- **THEN** el modelo queda disponible en el catálogo global con capacidad coherente con el número de asientos.

#### Scenario: Plano inválido o capacidad incoherente
- **WHEN** un plano contiene números o posiciones duplicados, o su capacidad no coincide con los asientos definidos
- **THEN** la API responde HTTP 400 con `ProblemDetails` y no crea ni modifica el modelo.

#### Scenario: Modelo usado conserva su plano
- **WHEN** un superadministrador intenta cambiar el plano de un modelo asociado a uno o más vehículos
- **THEN** la API responde HTTP 409 con `ProblemDetails` y conserva el plano existente.

#### Scenario: Modelo sin uso admite edición del plano
- **WHEN** un superadministrador cambia el plano de un modelo que todavía no está asociado a vehículos y el nuevo plano es válido
- **THEN** la API guarda el nuevo plano y su capacidad coherente.

### Requirement: Disponibilidad de modelos para nuevos vehículos
Un modelo de vehículo desactivado SHALL permanecer consultable como referencia histórica y SHALL NOT poder asignarse a vehículos nuevos.

#### Scenario: Intentar usar un modelo desactivado
- **WHEN** una operación de alta de vehículo intenta asignar un modelo desactivado
- **THEN** el backend rechaza la operación con HTTP 409 y no crea el vehículo.

#### Scenario: Consultar catálogo de modelos activos
- **WHEN** se consulta el catálogo para seleccionar un modelo para un vehículo nuevo
- **THEN** la respuesta ofrece solo modelos activos y conserva la consulta administrativa de modelos inactivos para el superadministrador.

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

### Requirement: Eliminar modelos de vehículo sin uso
La API SHALL permitir a `super_admin` eliminar un modelo de vehículo únicamente cuando ningún vehículo esté asociado a él y SHALL comunicar el conteo de uso cuando el borrado no proceda.

#### Scenario: Eliminar un modelo no utilizado
- **WHEN** un superadministrador elimina un modelo sin vehículos asociados
- **THEN** la API responde HTTP 204 y el modelo deja de estar disponible en el catálogo.

#### Scenario: Rechazar borrado de modelo utilizado
- **WHEN** un superadministrador intenta eliminar un modelo asociado a uno o más vehículos
- **THEN** la API responde HTTP 409 con `ProblemDetails`, informa cuántos vehículos lo usan y permite únicamente desactivarlo.

#### Scenario: Borrar modelo sin autorización
- **WHEN** una solicitud carece de token o no pertenece a `super_admin`
- **THEN** la API responde HTTP 401 o HTTP 403 con `ProblemDetails` y no elimina modelos.

### Requirement: Experiencia de formularios de administración de plataforma
La interfaz de superadministración SHALL presentar formularios, estados y acciones coherentes con el sistema de diseño y con las reglas de persistencia de empresas, agencias y modelos.

#### Scenario: Crear o editar empresa o agencia
- **WHEN** `super_admin` abre la creación o edición de una empresa o agencia
- **THEN** el formulario aparece en un panel lateral compartido, con pie fijo de acciones, campos espaciados y mensajes de validación accesibles; bajo RUC informa que se valida el formato y no se consulta SUNAT.

#### Scenario: Crear o editar un modelo de vehículo
- **WHEN** `super_admin` abre el editor de modelos
- **THEN** la interfaz muestra un modal ancho de dos columnas con detalles del modelo, plantilla opcional, conteo de asientos, paleta y plano editable; el cuerpo puede desplazarse y el pie de acciones permanece fijo.

#### Scenario: Consultar uso y acciones de un modelo
- **WHEN** se presenta una tarjeta de modelo
- **THEN** muestra `En uso por N vehículos` cuando el contrato entrega el conteo, y expone acciones consistentes de edición, activación/desactivación y eliminación; eliminar está deshabilitado con motivo visible si N es mayor que cero.

#### Scenario: Confirmar una acción destructiva
- **WHEN** `super_admin` solicita desactivar o eliminar una entidad permitida
- **THEN** la interfaz solicita confirmación antes de llamar a la API y muestra errores de conflicto dentro de la confirmación.
