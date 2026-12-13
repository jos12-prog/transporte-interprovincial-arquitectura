# Spec Delta

## ADDED Requirements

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
