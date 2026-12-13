# Design

## Context

Ver `proposal.md` y `specs/trip-search/spec.md`. MI06 ya implementa la búsqueda pública con `ISearchTripsUseCase`; MI03 es dueño de las rutas y el catálogo del pasajero está en `src/frontend/src/lib/passengerCatalog.ts`. El módulo QueriesReports ya referencia el paquete Anthropic 13.20.0 mediante `src/backend/Directory.Packages.props`. No se agregan entidades ni persistencia transaccional.

## Goals / Non-Goals

**Goals:** interpretar lenguaje natural en español de forma intercambiable; restringir los criterios a ciudades permitidas y filtros válidos; resolver todos los viajes, precios y disponibilidad desde la búsqueda pública existente; ofrecer un panel accesible para pasajero.

**Non-Goals:** agente con herramientas, itinerarios generados, nuevas consultas directas a tablas de MI03 desde MI06, retenciones, reservas, pagos, autenticación del endpoint, conversación persistida o redacción de la respuesta final por el modelo.

## Decisions

### Límites modulares y flujo

- MI06 QueriesReports tendrá `ITravelAssistantGateway` en Application, `AskTravelAssistantUseCase`, DTOs HTTP y el endpoint en Presentation. Application depende de Domain y abstracciones; los SDKs y HTTP permanecen en Infrastructure.
- MI03 expondrá `GetActiveRouteCitiesAsync()` en su contrato público. Como el estado de las empresas pertenece a MI02 y el contrato actual solo puede leer agencias, MI02 añadirá a `ICompaniesAgenciesApi` una consulta pública de estados de empresa por IDs; MI03 combinará esos estados con sus rutas activas y devolverá ciudades distintas y ordenadas. MI06 no consulta tablas ni DbContext de MI03/MI02.
- MI06 mantendrá el catálogo permitido como constante alineada con `CITIES`: Ayacucho, Huanta, San Miguel, Cangallo, Vilcas Huamán, Puquio, Coracora, Huancapi y Querobamba. La lista enviada al gateway es la intersección de ese catálogo con la respuesta activa de MI03. Se cacheará en memoria diez minutos.
- `AskTravelAssistantUseCase` valida longitud, obtiene hoy en America/Lima, llama al gateway, vuelve a validar y normaliza origen/destino, usa Ayacucho y hoy cuando falten, y rechaza fechas pasadas o a más de 60 días. Una referencia a día de semana se interpreta como la próxima ocurrencia de ese día; si coincide con hoy, se usa hoy. Si falta el destino o no hay interpretación segura, devuelve una aclaración sin buscar.
- Cuando hay destino y fecha, el caso de uso llama a `ISearchTripsUseCase` existente con horario y precio máximo. El resultado se ordena por salida y se limita a cinco. El backend arma `reply` con plantillas y `TripSearchResult`; el modelo nunca redacta el resultado ni aporta precio, asiento o viaje.

### Contrato y conversión de hora

- `TripQueryIntent` contiene `string? Origin`, `string? Destination`, `DateOnly? Date`, `TimeOnly? DepartureFrom`, `TimeOnly? DepartureTo`, `decimal? MaxPrice` y `string? ClarificationQuestion`.
- La interfaz `ITravelAssistantGateway.InterpretAsync` recibe el mensaje, `DateOnly todayLima`, ciudades conocidas y cancellation token.
- `POST /api/v1/assistant/trip-query` recibe `{ message }`. La respuesta contiene `reply`, `interpretation`, `trips`, `clarificationQuestion` y `aiGenerated: true`. La fecha JSON usa el formato DateOnly del sistema (`yyyy-MM-dd`); las horas de la interpretación se exponen como `HH:mm` para no depender de la lectura de `TimeOnly` de System.Text.Json 8. La capa de aplicación convierte las cadenas a `TimeOnly` con formato invariable.
- El controller documenta 200/400/429/503 con textos españoles y errores a través de `Problem(...)` o `ValidationProblem(...)`; nunca devuelve `exception.Message`.

### Proveedores de interpretación

- `FakeTravelAssistantGateway` es determinista y no usa red. Detecta ciudades sin distinguir mayúsculas ni tildes, expresiones hoy/mañana/pasado mañana y días de semana, franjas mañana `05:00–11:59`, tarde `12:00–17:59`, noche `18:00–23:59`, y «máximo N soles». Ante destino ausente o frase ajena a viajes devuelve aclaración.
- `ClaudeTravelAssistantGateway` usa el SDK oficial fijado en 13.20.0 y `new AnthropicClient()`, que lee `ANTHROPIC_API_KEY` del entorno. Hace una llamada Messages API con salida estructurada JSON Schema, `additionalProperties: false`, `ASSISTANT_MODEL` (default `claude-opus-5-5`), Effort Low y MaxTokens 1024. Envía beta `server-side-fallback-2026-07-01` con fallback estándar; no envía Thinking ni usa herramientas. Si la versión concreta del SDK nombra distinto sus tipos beta, la implementación debe respetar el contrato del SDK restaurado y quedar cubierta por pruebas sin red.
- Antes de leer contenido, trata `refusal` o `max_tokens` como salida no interpretable. `System.Text.Json` parsea el JSON y el código valida cada campo: ciudades dentro de `knownCities`, fecha en rango, horas `HH:mm` y precio positivo. Descarta campo inválido; nunca confía en el JSON por venir de un modelo.
- Solo se envían texto ingresado, hoy en Lima, ciudades permitidas e instrucciones del sistema. El prompt, en español, define el asistente como intérprete de búsquedas interprovinciales desde Ayacucho; si falta destino o el texto no trata de viajes, pide aclaración breve. No se envían tokens, datos de sesión ni datos de otras tablas. Logs limitados a longitud del mensaje y resultado, nunca texto completo ni clave.
- El cliente tiene timeout de 15 segundos. Errores del SDK se traducen a `TravelAssistantUnavailableException`. Si `ASSISTANT_PROVIDER=Claude` y falta la clave, la aplicación arranca, registra una advertencia una sola vez y el endpoint responde 503. `ASSISTANT_PROVIDER=Fake` es el default de desarrollo, pruebas y CI; `.env.example` deja `ANTHROPIC_API_KEY` vacío.
- La configuración del proveedor vive en MI06 Infrastructure; el Host configura `ASSISTANT_PROVIDER`, `ASSISTANT_MODEL`, `ANTHROPIC_API_KEY` y policy `assistant-by-ip` (10 solicitudes por minuto). Compose pasa los valores del entorno sin versionar secretos.
- El Host habilita `X-Forwarded-For` y `X-Forwarded-Proto` con `ForwardedHeadersOptions`; `FORWARDED_TRUSTED_NETWORKS` admite una lista separada por comas de CIDR e IPs (CIDRs en `KnownNetworks`, IPs en `KnownProxies`). Compose usará una red privada explícita `172.29.0.0/24`, que será el default de confianza. El proxy Nginx `frontend` ya reenvía ambas cabeceras; peticiones directas al puerto API no pueden suplantar al cliente con una cabecera si el par no pertenece a redes/proxies confiables. `UseForwardedHeaders` se coloca antes de `UseRateLimiter`, de manera que login, webhook de Mercado Pago y asistente particionan por el cliente real.

### Interfaz de pasajero

- `PassengerLayout` presenta el botón Sparkles «Asistente» en inicio y resultados. Se oculta con la misma condición `checkoutFlow` que quita navegación inferior en asientos, datos, pago y emitido.
- `AssistantPanel` es lateral derecho en escritorio y hoja inferior/pantalla completa en celular; mantiene el foco, cierra con Escape y soporta movimiento reducido. En móvil el botón queda por encima de la navegación inferior con `bottom: calc(5.5rem + env(safe-area-inset-bottom))` y no tapa el resumen/footer.
- Reutiliza `CITIES`, `TripCard` o tarjeta compacta, `EmptyState`, `ErrorState` y `userFacingError.ts`. Presenta contador 0/300, ejemplos, burbujas, carga y aviso fijo de IA. Los errores 429/503 tienen mensajes definidos y 503 ofrece enlace al buscador.
- «Elegir asiento» navega al flujo existente `/pasajero/viajes/:tripId/asientos`; si requiere login, deja actuar al guard existente. «Ver todos en resultados» construye los filtros interpretados como query string en `/pasajero/resultados`.
- Las referencias visuales son `design/stitch/DESIGN.md` y el inicio/resultados del pasajero. La implementación reutiliza componentes React existentes, no copia HTML.

### Trazabilidad y pruebas

- Trazabilidad planeada: HU45/RF50 como siguientes IDs tras los documentos actuales HU44/RF49; RC15 (monolito modular y Clean Architecture), EQ-01 (rendimiento de búsqueda), EQ-03 (privacidad/aislamiento) y ADR-16 como decisión de integración de IA que se documentará posteriormente. Este change solo modifica `openspec/changes`; no edita `docs/` ni `AGENTS.md`.
- Unit cubre parsers Fake, validación de la salida Claude simulada y caso de uso. Integration usa proveedor Fake y comprueba endpoint, seed real, validación, rate limit y gateway que falla. Jest/RTL cubre panel y errores; Jest API y Postman verifican 200/400. Ninguna prueba de CI llama a Anthropic.
- No hay tablas, migraciones ni eventos Outbox: la petición es una consulta síncrona y pública y no altera estado de negocio.

## Risks / Trade-offs

- [El modelo puede interpretar una frase de forma incorrecta] → validar todos los campos, limitar ciudades y fechas, y utilizar aclaración cuando la interpretación no sea segura.
- [Anthropic puede estar lento o no disponible] → timeout de 15 s, excepción traducida y alternativa visible al buscador; Fake mantiene pruebas independientes de red.
- [La llamada externa recibe el texto del usuario] → no enviar datos de sesión ni información de dominio adicional, no almacenar mensajes y excluir texto completo de logs.
- [La policy de diez solicitudes por IP puede agrupar usuarios detrás de una IP compartida] → limitar a esta ruta y comunicar `Retry-After`; el buscador ordinario permanece disponible.
- [Evolución del SDK beta o de su esquema] → mantener paquete/versiones centralizados y una prueba unitaria del JSON Schema/parser simulado sin credenciales.

## Migration Plan

No se requiere migración de base de datos. Configurar `ASSISTANT_PROVIDER=Fake` en Development/CI; para habilitar Claude, establecer `ASSISTANT_PROVIDER=Claude`, `ANTHROPIC_API_KEY` y opcionalmente `ASSISTANT_MODEL`. Despliegue gradual a nivel de configuración. Rollback: volver a `Fake` o retirar el acceso a la ruta, sin afectar la búsqueda pública.

## Open Questions

No hay preguntas de alcance pendientes. Los nombres concretos de tipos beta del SDK se comprobarán durante implementación contra la versión 13.20.0 restaurada.
