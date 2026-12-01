# Spec Delta

## ADDED Requirements

### Requirement: Control accesible de visibilidad de contraseña
Los formularios de autenticación SHALL permitir mostrar u ocultar la contraseña con un control accesible que conserve el valor y el foco del campo.

#### Scenario: Mostrar y ocultar contraseña
- **WHEN** una persona activa el control de visibilidad en login, registro o cambio de contraseña
- **THEN** el campo alterna entre texto y contraseña sin borrar su valor, y el control anuncia su acción mediante nombre accesible y estado presionado.

#### Scenario: Navegar el control con teclado
- **WHEN** la persona llega al control de visibilidad mediante teclado y lo activa
- **THEN** puede alternar la visibilidad con teclado y conserva un indicador de foco visible sin enviar el formulario.
