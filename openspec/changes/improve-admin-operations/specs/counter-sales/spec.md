# Spec Delta

## ADDED Requirements

### Requirement: Formatos locales en pantallas operativas del personal
Las pantallas de ventanilla y operaciones SHALL presentar fechas y horas en `America/Lima`, rangos de fechas de forma breve y montos PEN con un formato local consistente.

#### Scenario: Mostrar fecha y hora de operación
- **WHEN** el personal consulta una salida, venta u operación con fecha y hora
- **THEN** la interfaz la muestra en hora de Lima con el formato `lun 01 dic · 07:00`, sin exponer cadenas ISO ni segundos.

#### Scenario: Mostrar rango o monto
- **WHEN** una pantalla operativa presenta un rango de fechas o importe
- **THEN** el rango usa un formato compacto como `24–26 dic` y el monto PEN usa el formato `S/ 1 250.00`.

#### Scenario: Mostrar el estado de una operación
- **WHEN** el personal consulta una venta, pasaje o salida en una pantalla operativa
- **THEN** el estado aparece con su etiqueta en español y un punto de color de 8 px, sin fondo de pastilla; los pasajes emitidos se muestran como `Emitido`.
