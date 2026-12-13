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

### Requirement: Interpretación asistida de consultas de viaje
El asistente SHALL convertir mensajes de 3 a 300 caracteres en filtros de viaje válidos dentro del catálogo permitido (HU45, RF50).

#### Scenario: Interpretar destino, fecha, franja y precio
- **WHEN** el pasajero solicita un destino conocido, una fecha o franja horaria y un precio máximo
- **THEN** el sistema devuelve esos criterios normalizados para usarlos en la búsqueda, incluyendo hora local de Lima.

#### Scenario: Usar valores predeterminados
- **WHEN** el mensaje incluye un destino válido pero no menciona origen ni fecha
- **THEN** el sistema usa Ayacucho como origen y el día actual en America/Lima como fecha.

#### Scenario: Aclarar destino ausente o petición ajena a viajes
- **WHEN** el mensaje no incluye destino o no trata de buscar viajes
- **THEN** el sistema no ejecuta una búsqueda y devuelve una pregunta corta de aclaración en español.

#### Scenario: Rechazar destino fuera del catálogo
- **WHEN** el mensaje solicita Lima u otra ciudad que no está en el catálogo permitido
- **THEN** el asistente devuelve «Por ahora solo viajes entre Ayacucho y sus provincias.» y no ejecuta una búsqueda para esa ciudad.

#### Scenario: Fecha fuera del horizonte de búsqueda
- **WHEN** la interpretación produce una fecha pasada o posterior a 60 días desde hoy en Lima
- **THEN** el sistema no busca viajes y devuelve una pregunta de aclaración en español.

#### Scenario: Continuar una búsqueda con contexto conversacional
- **WHEN** el cliente envía `context` con la última interpretación válida y el nuevo mensaje solo cambia algunos filtros
- **THEN** el caso de uso combina los campos explícitos del nuevo mensaje con los campos ausentes del contexto, valida ambos contra el catálogo y el horizonte permitido, y no envía el contexto al proveedor externo.

#### Scenario: Corregir un error de tipeo de ciudad sin ambigüedad
- **WHEN** la ciudad interpretada o escrita en el mensaje no coincide exactamente, pero una única ciudad permitida está a distancia de Levenshtein ≤ 2 tras normalizar tildes y mayúsculas
- **THEN** el asistente usa la ciudad permitida correspondiente.

#### Scenario: Pedir aclaración ante una corrección ambigua
- **WHEN** dos o más ciudades permitidas quedan a la misma distancia mínima de Levenshtein ≤ 2
- **THEN** el asistente no selecciona una ciudad y pregunta cuál destino quiso decir el pasajero.

#### Scenario: Responder preguntas frecuentes sin buscar viajes
- **WHEN** el mensaje trata sobre cómo reservar, métodos de pago, retención, descarga de pasajes, cuenta requerida o documentos para abordar, y no incluye un destino de viaje
- **THEN** el gateway devuelve el `faqTopic` correspondiente del enum estricto y el backend responde con el texto fijo en español de ese tema, sin buscar viajes ni usar texto generado por el modelo.

#### Scenario: Responder una consulta ajena a viajes y preguntas frecuentes
- **WHEN** el mensaje no trata de viajes ni de uno de los temas FAQ admitidos
- **THEN** el asistente responde «Puedo ayudarte a buscar viajes y con dudas sobre reservas, pagos y pasajes.» sin buscar viajes.

### Requirement: Resultados asistidos basados en viajes reales
El asistente SHALL usar los criterios interpretados con la búsqueda pública existente; SHALL NOT inventar, reservar, retener ni pagar viajes.

#### Scenario: Encontrar viajes reales
- **WHEN** la consulta interpretada contiene destino y fecha permitidos
- **THEN** el sistema busca mediante el mismo origen de datos y filtros públicos, devuelve como máximo cinco resultados ordenados por salida y construye `reply` en español desde una plantilla.

#### Scenario: No hay viajes coincidentes
- **WHEN** la búsqueda pública no encuentra viajes para los criterios interpretados
- **THEN** el sistema busca hasta siete fechas siguientes con los mismos filtros dentro del horizonte de 60 días; si encuentra viajes, informa la próxima fecha y devuelve esos resultados, y si no, informa en español que no hay viajes y sugiere probar otra fecha.

#### Scenario: Verificar precios y disponibilidad
- **WHEN** el asistente presenta una tarjeta o resultado
- **THEN** el precio, los horarios, el vehículo y los asientos libres coinciden con el DTO público de búsqueda y no se presentan como una reserva.

### Requirement: Endpoint público de consulta asistida
La API SHALL exponer `POST /api/v1/assistant/trip-query` de forma anónima con respuesta JSON estable y errores ProblemDetails en español.

#### Scenario: Consulta válida
- **WHEN** el cliente envía `{ "message": "..." }` con un mensaje válido
- **THEN** la API responde HTTP 200 con `reply`, `interpretation`, `trips`, `clarificationQuestion` y `aiGenerated`; las horas de `interpretation` usan `HH:mm`.

#### Scenario: Mensaje ausente, demasiado corto o demasiado largo
- **WHEN** `message` está ausente o tiene menos de 3 o más de 300 caracteres
- **THEN** la API responde HTTP 400 con ValidationProblemDetails en español.

#### Scenario: Exceso del límite por IP
- **WHEN** una IP supera diez solicitudes al endpoint durante un minuto
- **THEN** la API responde HTTP 429 con ProblemDetails y el encabezado `Retry-After`.

#### Scenario: Aplicar límites con la IP recibida desde un proxy confiable
- **WHEN** una solicitud llega desde la red/proxy configurado como confiable y contiene `X-Forwarded-For` y `X-Forwarded-Proto`
- **THEN** el Host acepta esas cabeceras antes de aplicar rate limiting y las políticas `login-by-ip`, `mercadopago-webhook` y `assistant-by-ip` particionan por la IP real del cliente; dos IP reenviadas distintas mantienen límites independientes.

#### Scenario: Ignorar cabeceras reenviadas desde un emisor no confiable
- **WHEN** una solicitud llega desde una IP que no pertenece a `FORWARDED_TRUSTED_NETWORKS` y envía `X-Forwarded-For` falsificado
- **THEN** el Host ignora la cabecera y el rate limiter usa la IP de conexión observada por el Host.

#### Scenario: Proveedor de IA no disponible
- **WHEN** el proveedor Claude está seleccionado y no se puede completar la interpretación, incluida la ausencia de clave
- **THEN** la API responde HTTP 503 con el título «El asistente no está disponible. Usa el buscador.» y ProblemDetails, sin mostrar excepciones internas.

### Requirement: Interpretación externa controlada y privada
La interpretación SHALL validar todo criterio contra la lista permitida y SHALL evitar que una respuesta del proveedor se use como respuesta final o como fuente de viajes.

#### Scenario: Usar ciudades activas y permitidas
- **WHEN** MI06 prepara la interpretación
- **THEN** solo envía la intersección de ciudades de rutas activas reportadas por MI03 y las nueve ciudades del catálogo del pasajero.

#### Scenario: Respuesta estructurada inválida o insegura
- **WHEN** la salida del proveedor contiene JSON inválido, una ciudad desconocida, una fecha inválida, una hora que no cumple `HH:mm`, un precio no positivo, rechazo de seguridad o límite de tokens
- **THEN** el sistema descarta los campos no válidos y no los usa para consultar viajes; si no puede interpretar, solicita aclaración sin inventar resultados.

#### Scenario: Proteger información y credenciales
- **WHEN** se envía un mensaje al proveedor externo o se registra una operación
- **THEN** solo se comparten el texto, la fecha actual en Lima, las ciudades permitidas y las instrucciones; tokens, datos de sesión y datos personales no se envían ni registran y el texto completo del pasajero no aparece en logs.

#### Scenario: Ejecutar CI y desarrollo sin conexión externa
- **WHEN** el proveedor configurado es Fake
- **THEN** la interpretación es determinista, no accede a Internet y permite que las pruebas se ejecuten sin Anthropic.

### Requirement: Panel conversacional para pasajeros
La interfaz del pasajero SHALL permitir abrir un asistente accesible y consultar viajes reales desde el inicio y resultados, sin interrumpir el flujo de checkout.

#### Scenario: Abrir y usar el asistente
- **WHEN** el pasajero abre «Asistente» en inicio o resultados, elige un ejemplo o envía un mensaje
- **THEN** se muestra el historial conversacional, el estado «Buscando viajes…» y las tarjetas con empresa, salida y llegada en hora de Lima, vehículo, asientos libres y precio.

#### Scenario: Continuar hacia una búsqueda o asientos
- **WHEN** el pasajero elige un viaje o «Ver todos en resultados»
- **THEN** navega al flujo existente de asientos o a los resultados con los mismos filtros, respectivamente.

#### Scenario: Consultar desde un flujo de checkout
- **WHEN** el pasajero se encuentra en selección de asientos, datos, pago o confirmación
- **THEN** el botón flotante del asistente permanece oculto.

#### Scenario: Mostrar avisos y fallos controlados
- **WHEN** el asistente está abierto o la API devuelve 429 o 503
- **THEN** se muestra el aviso de interpretación con IA, los mensajes de error en español y el enlace al buscador para el error 503, sin mostrar detalles técnicos.

#### Scenario: Mostrar aclaraciones y ausencia de viajes en el hilo
- **WHEN** el asistente necesita aclarar la consulta o no encuentra viajes en la fecha pedida
- **THEN** presenta una burbuja compacta con el mensaje y un ícono pequeño; en ausencia de viajes ofrece «Probar mañana» y «Ver otra ruta» sin usar un estado vacío grande.

#### Scenario: Mostrar respuesta FAQ y ejemplo de reserva
- **WHEN** el asistente responde una pregunta frecuente
- **THEN** presenta una burbuja compacta con enlace «Ver ayuda» a `/pasajero/ayuda` y ofrece «¿Cómo hago la reserva?» como ejemplo clicable.

#### Scenario: Respetar accesibilidad y movimiento reducido
- **WHEN** el pasajero usa el panel con teclado, en móvil o con `prefers-reduced-motion`
- **THEN** puede cerrar con Escape, el foco permanece dentro mientras está abierto, el botón de cierre tiene nombre accesible, el panel móvil se adapta a pantalla completa y las animaciones respetan la preferencia del sistema.
