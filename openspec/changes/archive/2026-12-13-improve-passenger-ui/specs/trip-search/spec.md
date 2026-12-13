# Spec Delta

## ADDED Requirements

### Requirement: Inicio de búsqueda acotado a Ayacucho y sus provincias
La interfaz pública de búsqueda SHALL ofrecer para origen y destino una misma lista de ciudades —Ayacucho, Huanta, San Miguel, Cangallo, Vilcas Huamán, Puquio, Coracora, Huancapi y Querobamba—, de modo que se puedan buscar viajes de ida y de regreso, y MUST NOT presentar Lima como origen ni como destino en selectores, textos, imágenes, rutas populares ni ejemplos. La zona horaria `America/Lima` SHALL seguir usándose para fechas y horas.

#### Scenario: Abrir el inicio del pasajero
- **WHEN** una persona abre `/pasajero` sin parámetros
- **THEN** el buscador muestra Ayacucho como origen y Huanta como destino por defecto, ambos elegidos de la misma lista de ciudades, con la fecha de hoy en hora de Perú, y Lima no aparece en el selector de origen ni en el de destino.

#### Scenario: Intercambiar origen y destino
- **WHEN** con origen Ayacucho y destino Huanta la persona activa el botón intercambiar y busca
- **THEN** el buscador queda con origen Huanta y destino Ayacucho y la búsqueda se envía con esos valores.

#### Scenario: Origen igual a destino
- **WHEN** la persona elige la misma ciudad como origen y destino
- **THEN** la interfaz no envía la búsqueda y muestra en español que el origen y el destino deben ser distintos.

#### Scenario: Consultar rutas populares
- **WHEN** la persona revisa las rutas populares del inicio
- **THEN** ve rutas desde Ayacucho hacia provincias, incluida Ayacucho → Cangallo con el detalle «Salidas diarias», y ninguna tarjeta muestra Lima como destino.

#### Scenario: Elegir una ruta popular
- **WHEN** la persona selecciona una ruta popular
- **THEN** navega a resultados con ese origen y destino y la fecha de hoy, sin cambiar los parámetros del contrato de búsqueda.

### Requirement: Información inicial y resultados claros y adaptables
El inicio SHALL explicar cómo comprar (buscar, elegir asiento, pagar y recibir el pasaje digital), la retención de 10 minutos y el pago seguro, y los resultados SHALL presentarse de forma comparable, accesible y sin desplazamiento horizontal desde 320 px de ancho.

#### Scenario: Leer la información inicial
- **WHEN** la persona se desplaza por el inicio
- **THEN** ve los cuatro pasos de compra, la retención de 10 minutos del canal web, el pago seguro y la entrega del pasaje digital, con texto en español.

#### Scenario: Ver resultados en celular o ventana reducida
- **WHEN** la persona consulta resultados en un ancho de 320 a 1023 px o reduce la ventana del navegador
- **THEN** cada viaje se muestra en una tarjeta de una columna con horario, duración, empresa, vehículo, precio y asientos libres, sin scroll horizontal del documento y con controles táctiles de al menos 44 px.

#### Scenario: Cargar resultados
- **WHEN** la búsqueda está en curso
- **THEN** se muestran esqueletos con las mismas dimensiones que las tarjetas finales, sin saltos de diseño al llegar los datos.

#### Scenario: Búsqueda sin resultados o con error
- **WHEN** la API devuelve una lista vacía o un error
- **THEN** la interfaz muestra un estado vacío o de error con una acción para cambiar la fecha o reintentar, sin exponer detalles técnicos.

#### Scenario: Preferencia de movimiento reducido
- **WHEN** el sistema operativo indica `prefers-reduced-motion: reduce`
- **THEN** las animaciones de entrada y transición se desactivan o se reducen a cambios de opacidad sin desplazamiento.
