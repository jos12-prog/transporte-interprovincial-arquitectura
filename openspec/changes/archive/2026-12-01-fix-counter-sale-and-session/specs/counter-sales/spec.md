# Spec Delta

## ADDED Requirements

### Requirement: Conservar la fecha de la salida al iniciar una venta
La interfaz de ventanilla SHALL abrir y cargar la venta usando la fecha local de Lima de la salida seleccionada.

#### Scenario: Vender una salida de otra fecha
- **WHEN** un agente elige «Vender» o usa F2 con una fecha seleccionada distinta de hoy
- **THEN** la ruta de venta conserva esa fecha como `fecha`, carga la salida de esa fecha y muestra su precio y disponibilidad para permitir el cobro.

#### Scenario: La salida no está disponible para la fecha
- **WHEN** la salida no aparece al consultarla en la fecha de la ruta o de la query
- **THEN** la pantalla informa «No encontramos esta salida. Vuelve a la ventanilla.», ofrece el enlace a ventanilla y mantiene Cobrar deshabilitado con el motivo visible, sin presentar `S/ 0.00` como un importe válido.

### Requirement: Incluir el origen en las salidas de ventanilla
La respuesta de salidas SHALL incluir el origen de cada viaje junto con su destino.

#### Scenario: Consultar origen y destino
- **WHEN** el personal consulta las salidas de una agencia para una fecha
- **THEN** cada salida incluye `origin` con el origen de la ruta asociada al viaje y la interfaz presenta la ruta como «Origen – Destino».
