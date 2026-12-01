# Spec Delta

## ADDED Requirements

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
