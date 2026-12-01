# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
