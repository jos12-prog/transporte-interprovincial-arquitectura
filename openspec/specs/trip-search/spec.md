# trip-search Specification

## Purpose

Permitir que pasajeros encuentren y comparen viajes interprovinciales públicos por ruta y fecha, con resultados de disponibilidad agregada y tiempos de respuesta verificables.

## Requirements

### Requirement: Búsqueda pública de viajes
La API SHALL exponer `GET /api/v1/trips/search` sin autenticación, con origen, destino y fecha de servicio obligatorios, y filtros opcionales por empresa, agencia, horario y tarifa; SHALL excluir viajes asociados a una empresa o agencia inactiva y viajes cuyo estado sea `Cancelled`.

#### Scenario: Buscar viajes para una fecha válida
- **WHEN** el cliente envía origen, destino y fecha de servicio válidos, con filtros opcionales
- **THEN** la API devuelve HTTP 200 con los viajes que satisfacen los criterios y cuyas empresas y agencias están activas, sin exigir identidad ni sesión.

#### Scenario: Parámetros ausentes o inválidos
- **WHEN** falta un parámetro obligatorio o el origen, destino, fecha o filtro tiene un formato no válido
- **THEN** la API devuelve HTTP 400 con un ProblemDetails que identifica el error de validación sin incluir trazas internas.

#### Scenario: Consultar datos de diferentes empresas
- **WHEN** la búsqueda coincide con servicios públicos de más de una empresa o agencia
- **THEN** la API devuelve únicamente los datos públicos de cada servicio coincidente con empresa y agencia activas, sin aplicar el ámbito de un usuario autenticado ni exponer información administrativa o personal.

#### Scenario: Empresa o agencia inactiva
- **WHEN** un viaje coincidente pertenece a una empresa o agencia desactivada
- **THEN** el viaje no aparece en los resultados de búsqueda pública.

#### Scenario: Viaje cancelado
- **WHEN** un viaje coincidente tiene estado `Cancelled`
- **THEN** el viaje no aparece en los resultados de búsqueda pública, aunque la ruta, vehículo, empresa y agencia continúen activos.

### Requirement: Resultados comparables y disponibilidad agregada
Cada resultado SHALL identificar la empresa, agencia, hora de salida y llegada, nombre del modelo y nombre visible del vehículo, precio y cantidad agregada de asientos libres; una búsqueda sin coincidencias SHALL devolver una lista vacía.

#### Scenario: Mostrar resultados coincidentes
- **WHEN** existen viajes programados para la ruta y fecha solicitadas
- **THEN** cada resultado incluye empresa, agencia, horarios, modelo, nombre visible del vehículo, tarifa y conteo de asientos libres obtenido mediante el contrato público de disponibilidad.

#### Scenario: No hay viajes disponibles
- **WHEN** no existe viaje coincidente o ninguno tiene asientos libres
- **THEN** la API devuelve HTTP 200 con una lista vacía y la interfaz muestra el estado sin resultados.

#### Scenario: El conteo de asientos está desactualizado
- **WHEN** el resultado proviene de una búsqueda cacheada y el estado de asientos cambió después de calcularse
- **THEN** el conteo se identifica como informativo y no autoriza ni confirma una reserva; la disponibilidad transaccional se verifica por el flujo de reserva fuera de este cambio.

### Requirement: Caché limitada a búsquedas
Las respuestas de búsqueda SHALL poder servirse desde Redis con una vigencia máxima de 60 segundos e informar `X-Cache: HIT` o `X-Cache: MISS`; el mapa de asientos y las operaciones de reserva SHALL NOT depender de esa caché.

#### Scenario: Primera búsqueda y repetición
- **WHEN** una consulta válida se realiza por primera vez y luego se repite dentro de su vigencia
- **THEN** la primera respuesta informa `X-Cache: MISS` y la repetición informa `X-Cache: HIT`.

#### Scenario: Expira la entrada de búsqueda
- **WHEN** una consulta se repite después de 60 segundos desde que se almacenó
- **THEN** la API obtiene la respuesta actual desde su fuente de datos, informa `X-Cache: MISS` y renueva la entrada de búsqueda.

#### Scenario: Consultar el mapa de asientos
- **WHEN** un flujo solicita el mapa o una operación transaccional de disponibilidad
- **THEN** obtiene los estados vigentes de la fuente transaccional y no los toma de la caché de resultados.

### Requirement: Rendimiento y efectividad de caché de búsqueda
La búsqueda SHALL cumplir el objetivo EQ-01 de percentil 95 no mayor de 2 segundos y menos de 1 % de errores técnicos durante una prueba con al menos 200 usuarios concurrentes; las consultas repetitivas cacheables SHALL alcanzar al menos 80 % de respuestas atendidas desde caché conforme EQ-08.

#### Scenario: Medir la búsqueda bajo carga
- **WHEN** una prueba progresiva mide búsquedas con 200 o más usuarios concurrentes
- **THEN** el percentil 95 no supera 2 segundos y los errores técnicos permanecen por debajo de 1 % en el tramo sujeto a EQ-01.

#### Scenario: Medir consultas repetitivas
- **WHEN** la carga repite consultas configuradas para caché
- **THEN** al menos 80 % de esas solicitudes se atiende mediante Redis durante la prueba definida en EQ-08.

### Requirement: Invalidación de búsqueda tras cambios administrativos
Las mutaciones de rutas, tarifas, vehículos y viajes que puedan cambiar los resultados SHALL invalidar la caché de búsqueda después de confirmar su transacción.

#### Scenario: Consultar después de una mutación confirmada
- **WHEN** una mutación administrativa que afecta la búsqueda se confirma y se ejecuta una nueva consulta
- **THEN** la API obtiene resultados actualizados, sin depender de una entrada anterior a la mutación.

#### Scenario: Mutación no confirmada
- **WHEN** una mutación falla y su transacción se revierte
- **THEN** la operación no invalida la caché como si el cambio se hubiera confirmado.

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
