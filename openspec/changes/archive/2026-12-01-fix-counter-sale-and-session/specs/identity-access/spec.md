# Spec Delta

## ADDED Requirements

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
