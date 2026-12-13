# e2e-testing Specification

## Purpose

Define recorridos de navegador repetibles que verifiquen los flujos críticos de compra, asistencia, ventanilla y acceso de RutaAndina sobre la aplicación completa, tanto localmente como en integración continua.

## Requirements

### Requirement: Verificación de los recorridos críticos de pasajero
La suite E2E SHALL comprobar en navegador los recorridos públicos y autenticados de búsqueda, reserva, pago y consulta de pasajes, incluyendo resultados de éxito y errores recuperables.

#### Scenario: Compra digital aprobada
- **WHEN** un pasajero nuevo busca Ayacucho–Huanta para mañana en hora de Lima, se registra, elige dos asientos libres, completa datos distintos por asiento y simula un pago aprobado
- **THEN** la interfaz vuelve al flujo elegido, emite dos pasajes con sus códigos y QR, descarga un PDF por asiento y muestra la reserva en Mis viajes.

#### Scenario: Pago rechazado y reintento
- **WHEN** el pasajero simula un rechazo y luego un pago aprobado para una retención vigente
- **THEN** la interfaz explica el rechazo en español, permite reintentar y emite los pasajes tras la aprobación.

#### Scenario: Validación de datos de pasajero
- **WHEN** se ingresan un DNI con siete dígitos o un celular no válido
- **THEN** cada error aparece junto al campo en español y la interfaz no presenta mensajes de validación en inglés.

### Requirement: Verificación del asistente y las operaciones presenciales
La suite E2E SHALL recorrer las respuestas del asistente de viajes y la venta autenticada de ventanilla con el proveedor Fake de pagos y el asistente Fake.

#### Scenario: Consulta asistida de viajes y ayuda
- **WHEN** el pasajero pregunta por Huanta mañana, por Lima en una conversación nueva y cómo hacer una reserva
- **THEN** ve resultados para Huanta, la respuesta fija de destino no admitido para Lima y la respuesta de ayuda correspondiente; el asistente se oculta al entrar al checkout.

#### Scenario: Venta de ventanilla
- **WHEN** el agente autenticado abre una salida de Ayacucho a Huanta de mañana y vende un asiento con datos válidos
- **THEN** la aplicación muestra la confirmación de la venta y su pasaje emitido.

### Requirement: Verificación de autenticación y autorización por rol
La suite E2E SHALL comprobar que las rutas protegidas redirigen a una persona sin sesión y que la interfaz aplica los roles definidos para pasajero y personal.

#### Scenario: Rutas privadas y roles incompatibles
- **WHEN** una persona sin sesión abre Mis viajes y un pasajero autenticado intenta abrir rutas de agente o superadministrador
- **THEN** la primera persona llega al inicio de sesión y el pasajero no accede a las rutas de personal.

#### Scenario: Conservar el retorno seguro al registrarse desde una ruta protegida
- **WHEN** una persona sin sesión elige un asiento, abre el registro desde el login y luego inicia sesión tras crear su cuenta
- **THEN** la navegación conserva la ruta interna seleccionada bajo `/pasajero/` a través de ambos enlaces y vuelve al mapa; una URL externa o una ruta de otro rol no se usa como destino.

### Requirement: Datos y secretos aislados en las pruebas E2E
Cada ejecución SHALL usar una fecha futura calculada en `America/Lima`, elegir asientos según disponibilidad real y crear identidades de pasajero únicas; las credenciales de agente SHALL provenir de variables de entorno y ningún secreto SHALL guardarse en el repositorio ni en los artefactos de prueba.

#### Scenario: Ejecución repetible sin colisiones ni credenciales versionadas
- **WHEN** la suite se ejecuta con el seed de desarrollo y la primera salida consultada no tiene suficientes asientos libres
- **THEN** prueba las siguientes salidas de la fecha y, si ninguna tiene disponibilidad suficiente, busca para pasado mañana; elige asientos según el mapa vigente, crea datos únicos por ejecución, no elimina ni recrea volúmenes de datos y omite con una explicación clara la prueba de agente si falta `E2E_AGENT_PASSWORD`.

### Requirement: Ejecución y reporte E2E en integración continua
El workflow E2E SHALL levantar la aplicación con proveedores Fake, ejecutar Chromium de forma secuencial y publicar los reportes incluso cuando una prueba falle.

#### Scenario: Ejecución automatizada en CI
- **WHEN** se ejecuta el workflow E2E en `main` o manualmente
- **THEN** espera la salud del API y frontend, corre la suite y publica un artefacto con el reporte HTML y resultados de Playwright aunque haya fallos.
