# Identity Access Specification

## Purpose

Permitir que pasajeros y personal se autentiquen con una identidad verificable y que cada sesión solo acceda a las agencias autorizadas para su rol y empresa.

## Requirements

### Requirement: Registro de pasajeros
La API SHALL permitir registrar pasajeros con nombre, DNI, correo, celular y contraseña; SHALL exigir un DNI de ocho dígitos y contraseña de al menos ocho caracteres, mantener DNI/correo normalizados únicos y nunca guardar la contraseña en texto plano.

#### Scenario: Registro válido
- **WHEN** se envían los datos requeridos con correo y DNI no registrados
- **THEN** se crea una cuenta con rol técnico `passenger`, se almacena el hash de la contraseña y se responde HTTP 201 sin emitir una sesión automáticamente.

#### Scenario: Correo o DNI duplicado
- **WHEN** se intenta registrar un correo o DNI ya asociado a una cuenta
- **THEN** la API responde HTTP 409 con `ProblemDetails` y no crea una segunda cuenta.

#### Scenario: Datos de registro inválidos
- **WHEN** falta un campo requerido, el DNI no tiene ocho dígitos, el correo no es válido o la contraseña tiene menos de ocho caracteres
- **THEN** la API responde HTTP 400 con `ProblemDetails` sin crear la cuenta.

### Requirement: Inicio de sesión y token de acceso
La API SHALL autenticar pasajeros por correo o DNI y personal por correo corporativo; las credenciales válidas SHALL producir un JWT de acceso con vigencia de 60 minutos y SHALL incluir en el objeto `user` la información pública `fullName` y `email`.

#### Scenario: Pasajero inicia sesión
- **WHEN** un pasajero presenta su correo o DNI y contraseña correctos en `POST /api/v1/auth/login`
- **THEN** la API devuelve un token válido por 60 minutos con su identificador y claim `role=passenger`.

#### Scenario: Personal inicia sesión
- **WHEN** un agente, administrador de agencia o superadministrador presenta sus credenciales válidas en `POST /api/v1/auth/login`
- **THEN** la API devuelve un token con identificador y claim `role` igual a `agent`, `agency_admin` o `super_admin`; los roles con ámbito de tenant incluyen `company_id` y `agency_ids` que les corresponden.

#### Scenario: Administrador inicial aún sin agencias
- **WHEN** un `agency_admin` activo de una empresa inicia sesión antes de que se le haya asignado alguna agencia
- **THEN** el JWT incluye su claim `company_id` y un arreglo `agency_ids` vacío.

#### Scenario: Respuesta pública de sesión
- **WHEN** las credenciales de cualquier rol son válidas y el login responde HTTP 200
- **THEN** el objeto `user` incluye `fullName` y `email` además de `id` y `role`, y SHALL omitir contraseña, hash, secretos y datos de otras cuentas.

#### Scenario: Credenciales incorrectas
- **WHEN** el identificador o contraseña no autentica una cuenta
- **THEN** la API responde HTTP 401 con `ProblemDetails` genérico que no revela si el correo o DNI está registrado.

### Requirement: Perfil autenticado
La API SHALL exponer `GET /api/v1/auth/me` protegido por Bearer para devolver únicamente el perfil de la sesión autenticada.

#### Scenario: Consultar perfil con token válido
- **WHEN** el cliente presenta un JWT vigente
- **THEN** la API responde HTTP 200 con el identificador, datos de perfil, rol y ámbito organizacional de esa cuenta, sin hash de contraseña ni datos de otras cuentas.

#### Scenario: Consultar perfil sin autenticación
- **WHEN** el cliente no presenta un JWT válido
- **THEN** la API responde HTTP 401.

### Requirement: Acceso a agencias asignadas
La API SHALL aplicar autorización por los códigos `agent` y `agency_admin` y ámbito mediante `AgencyScope`; sus endpoints de agencias SHALL exponer únicamente agencias incluidas en el `agency_ids` del token. Los nombres legibles de los roles SHALL usarse solo como etiquetas.

#### Scenario: Consultar agencias propias (RF29)
- **WHEN** un agente o administrador autenticado consulta `GET /api/v1/staff/agencies`
- **THEN** recibe HTTP 200 con las agencias asignadas a su sesión y ninguna agencia ajena a su token.

#### Scenario: Consultar una agencia autorizada
- **WHEN** un agente o administrador autenticado consulta `GET /api/v1/staff/agencies/{agencyId}` y el identificador está autorizado en su token y corresponde a su empresa
- **THEN** recibe HTTP 200 con los datos de esa agencia.

#### Scenario: Solicitar agencia fuera del ámbito
- **WHEN** un usuario autenticado solicita `GET /api/v1/staff/agencies/{agencyId}` y el identificador no pertenece a su `agency_ids` o a su `company_id`
- **THEN** la API responde HTTP 403 con `ProblemDetails` y no revela los datos de la agencia.

#### Scenario: Usuario sin sesión solicita agencias
- **WHEN** un cliente sin JWT válido solicita cualquiera de los endpoints `/api/v1/staff/agencies`
- **THEN** la API responde HTTP 401.

#### Scenario: Rol no autorizado solicita agencias de personal
- **WHEN** un pasajero autenticado solicita cualquiera de los endpoints `/api/v1/staff/agencies`
- **THEN** la API responde HTTP 403 con `ProblemDetails`.

### Requirement: Límites de intentos de login
La API SHALL limitar login a veinte solicitudes por minuto por IP y SHALL bloquear temporalmente un identificador después de cinco fallos de autenticación en cinco minutos; cualquier límite excedido SHALL responder HTTP 429 con `ProblemDetails`.

#### Scenario: Superar el límite por IP
- **WHEN** una IP realiza más de veinte solicitudes de login en un minuto
- **THEN** las solicitudes excedentes reciben HTTP 429 con `ProblemDetails`.

#### Scenario: Superar el límite por identificador
- **WHEN** se acumulan cinco fallos de autenticación para el mismo correo o DNI dentro de cinco minutos
- **THEN** los intentos adicionales para ese identificador reciben HTTP 429 con `ProblemDetails` durante el bloqueo temporal.

### Requirement: Cuentas sembradas en Development
El entorno Development SHALL crear de forma idempotente un superadministrador, un administrador de agencia y un agente asociados a los datos semilla existentes; sus contraseñas SHALL provenir de configuración y almacenarse hasheadas.

#### Scenario: Inicializar cuentas de Development
- **WHEN** la API inicia en Development con los valores de configuración requeridos
- **THEN** existe una cuenta de cada rol solicitado ligada a las empresas/agencias sembradas y repetir el inicio no duplica las cuentas.

#### Scenario: Configuración secreta ausente
- **WHEN** falta una contraseña requerida para una cuenta semilla
- **THEN** la aplicación no crea una cuenta con contraseña por defecto ni registra una contraseña en logs.

### Requirement: Experiencia de autenticación y sesión por rol
La aplicación SHALL ofrecer registro y login diferenciados para pasajero y personal, guardar la sesión únicamente en memoria y proteger las rutas privadas conforme al rol autenticado.

#### Scenario: Autenticar y redirigir por rol
- **WHEN** el login responde correctamente para un usuario
- **THEN** la interfaz mantiene su sesión en memoria, muestra etiquetas legibles en español y redirige según los códigos `passenger`, `agent`, `agency_admin` y `super_admin` a búsqueda, `/agente`, `/admin-agencia` y `/superadmin`, respectivamente.

#### Scenario: Proteger rutas de personal
- **WHEN** una persona sin sesión o con un rol distinto abre `/agente`, `/admin-agencia` o `/superadmin`
- **THEN** la ruta no muestra el contenido protegido y redirige a login o al inicio permitido para su rol.

#### Scenario: Cerrar sesión
- **WHEN** el pasajero selecciona cerrar sesión en el menú del avatar o el personal selecciona `Cerrar sesión` en su shell
- **THEN** la sesión en memoria se elimina y la interfaz navega al login correspondiente.

#### Scenario: Reducir movimiento
- **WHEN** el dispositivo tiene `prefers-reduced-motion: reduce`
- **THEN** las pantallas de acceso conservan cambios de estado comprensibles con movimiento reducido, sin parallax, zoom, desplazamientos ni sacudidas; Google no se muestra.

### Requirement: Cerrar la sesión vencida en el cliente
La aplicación SHALL cerrar la sesión activa cuando venza su `expiresAtUtc` o una llamada autenticada reciba HTTP 401.

#### Scenario: Vence el token mientras la aplicación está abierta
- **WHEN** llega el instante `expiresAtUtc` de la sesión activa
- **THEN** la aplicación elimina la sesión y redirige al login correspondiente con `state.from` igual a la ubicación protegida y `reason: 'expired'`.

#### Scenario: Una llamada autenticada responde 401
- **WHEN** una llamada que incluye autenticación responde HTTP 401
- **THEN** la aplicación cierra la sesión, redirige al login correspondiente conservando la ubicación actual en `state.from` y no muestra el mensaje técnico de autenticación.

#### Scenario: Una llamada responde 403
- **WHEN** una llamada responde HTTP 403
- **THEN** la sesión no se cierra y la interfaz informa «No tienes permiso para esta acción.».

### Requirement: Volver a la ubicación protegida después de expirar
La interfaz SHALL informar la expiración de sesión y SHALL permitir volver a la ubicación protegida después de un login correcto.

#### Scenario: Reautenticarse después de expirar
- **WHEN** el usuario llega al login con `reason: 'expired'` y se autentica correctamente
- **THEN** ve el aviso «Tu sesión expiró. Vuelve a iniciar sesión.» y regresa a `state.from` si la ruta es interna y corresponde a su rol; en otro caso, navega a la página inicial permitida para su rol.

### Requirement: Estado y acceso de las cuentas de personal
Las cuentas de personal SHALL almacenar `IsActive` (predeterminado true) y `MustChangePassword` (predeterminado false); los usuarios de semilla SHALL conservar `MustChangePassword=false`.

#### Scenario: Inicio de sesión de cuenta inactiva
- **WHEN** una cuenta de personal con `IsActive=false` intenta iniciar sesión
- **THEN** la API responde HTTP 403 con `ProblemDetails` cuyo mensaje es `Tu cuenta está desactivada. Contacta a tu administrador.` y no emite un token.

#### Scenario: Desactivación durante una sesión
- **WHEN** una cuenta de personal que ya tiene un JWT vigente queda inactiva y solicita cualquier API autenticada
- **THEN** la API deniega la solicitud inmediatamente con HTTP 403 sin esperar la expiración del token.

### Requirement: Contraseña temporal y cambio obligatorio
La API SHALL generar contraseñas temporales aleatorias seguras de 12 caracteres al crear o restablecer una cuenta de personal, guardar solo su hash y revelar la contraseña una sola vez en la respuesta de esa operación.

#### Scenario: Cuenta creada o restablecida
- **WHEN** un administrador autorizado crea una cuenta o restablece su contraseña
- **THEN** la respuesta revela una contraseña temporal de 12 caracteres una sola vez, la cuenta queda con `MustChangePassword=true` y la contraseña nunca aparece en logs.

#### Scenario: Iniciar sesión con contraseña temporal
- **WHEN** una cuenta autenticada tiene `MustChangePassword=true`
- **THEN** el JWT incluye `pwd_change=1` y toda API responde HTTP 403 con código `PASSWORD_CHANGE_REQUIRED`, excepto `POST /api/v1/auth/change-password` y `GET /api/v1/auth/me`.

#### Scenario: Cambiar contraseña temporal
- **WHEN** el usuario envía su contraseña actual válida y una nueva contraseña que cumple la política de registro a `POST /api/v1/auth/change-password`
- **THEN** la API guarda únicamente el hash nuevo, limpia `MustChangePassword`, emite un token sin `pwd_change=1` y responde correctamente.

#### Scenario: Contraseña actual o nueva inválida
- **WHEN** la contraseña actual no coincide, la nueva no cumple la política o la confirmación del cliente no coincide
- **THEN** la API responde HTTP 400 con `ProblemDetails` y mantiene `MustChangePassword=true`.

### Requirement: Interfaz de cambio obligatorio de contraseña
La aplicación SHALL guiar a cualquier usuario autenticado con `MustChangePassword=true` a cambiar su contraseña antes de usar el resto de la plataforma.

#### Scenario: Login con contraseña temporal
- **WHEN** un agente, administrador de agencia o superadministrador inicia sesión con una contraseña temporal
- **THEN** la aplicación redirige a `/personal/cambiar-contrasena` y permite continuar al inicio de su rol solo después de un cambio exitoso.

#### Scenario: Cuenta de pasajero marcada para cambio
- **WHEN** una cuenta de pasajero llega a una sesión con `MustChangePassword=true`
- **THEN** la aplicación permite cambiarla en `/pasajero/cambiar-contrasena` y solo después navega al inicio de pasajero.

#### Scenario: Login de personal desactivado
- **WHEN** el servidor rechaza el login de personal por cuenta desactivada
- **THEN** la pantalla muestra `Tu cuenta está desactivada. Contacta a tu administrador.` sin presentar un error técnico.

### Requirement: Control accesible de visibilidad de contraseña
Los formularios de autenticación SHALL permitir mostrar u ocultar la contraseña con un control accesible que conserve el valor y el foco del campo.

#### Scenario: Mostrar y ocultar contraseña
- **WHEN** una persona activa el control de visibilidad en login, registro o cambio de contraseña
- **THEN** el campo alterna entre texto y contraseña sin borrar su valor, y el control anuncia su acción mediante nombre accesible y estado presionado.

#### Scenario: Navegar el control con teclado
- **WHEN** la persona llega al control de visibilidad mediante teclado y lo activa
- **THEN** puede alternar la visibilidad con teclado y conserva un indicador de foco visible sin enviar el formulario.
