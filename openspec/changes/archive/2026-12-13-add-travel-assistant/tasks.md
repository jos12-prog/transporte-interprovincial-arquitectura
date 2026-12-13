# Tasks

## 1. Contrato de ciudades en MI03

- [x] 1.1 Añadir `GetActiveRouteCitiesAsync()` al contrato público de MI03 y un contrato MI02 para consultar estado público de empresas; combinar rutas activas con empresas activas y devolver ciudades distintas y ordenadas; verificar con Unit/Architecture y añadir prueba Integration que se ejecuta en 6.1.

## 2. Application de MI06

- [x] 2.1 Definir `ITravelAssistantGateway`, `TripQueryIntent`, resultado de consulta y `TravelAssistantUnavailableException` en Application; verificar compilación y pruebas unitarias de los contratos.
- [x] 2.2 Implementar `AskTravelAssistantUseCase`: validar longitud, obtener catálogo permitido desde MI03 con caché de 10 minutos, normalizar criterios, defaults, límite de fechas, llamar a `ISearchTripsUseCase`, ordenar/limitar cinco viajes y construir respuestas templadas; verificar cada rama con Unit.

## 3. Infraestructura de proveedores

- [x] 3.1 Implementar `FakeTravelAssistantGateway` determinista para ciudades con/sin tildes, fechas relativas/días de semana, franjas y precio máximo; verificar casos positivos, texto no relacionado y destino ausente con Unit sin red.
- [x] 3.2 Implementar `ClaudeTravelAssistantGateway` para Messages API, JSON Schema estricto, beta, timeout 15 s, parsing y validación de cada campo, y conversión de errores; probar JSON válido/inválido, campos desconocidos y StopReason refusal/max_tokens con respuestas simuladas sin credenciales.
- [x] 3.3 Registrar `ASSISTANT_PROVIDER`, `ASSISTANT_MODEL` y `ANTHROPIC_API_KEY` en Infrastructure, Host, Docker Compose y `.env.example`; asegurar Fake en Development/CI, arranque sin clave en modo Claude y advertencia única; verificar `dotnet build --no-restore` y prueba de configuración.

## 4. Endpoint y protección de solicitudes

- [x] 4.1 Añadir el contrato HTTP, controller anónimo `POST /api/v1/assistant/trip-query`, documentación Swagger en español y conversión validada `HH:mm` ↔ `TimeOnly`; verificar 200, 400, 503 y que no se expongan excepciones.
- [x] 4.2 Añadir la policy `assistant-by-ip` de diez solicitudes por minuto con `Retry-After` y ProblemDetails; verificar que la solicitud 11 recibe 429 en Integration y que el límite no afecta la búsqueda pública.
- [x] 4.3 Configurar `ForwardedHeaders` del Host para `X-Forwarded-For` y `X-Forwarded-Proto`, confiando solo en `KnownNetworks`/`KnownProxies` de `FORWARDED_TRUSTED_NETWORKS` (default igual a la subred privada explícita de Compose); invocar `UseForwardedHeaders` antes de `UseRateLimiter` para particionar `login-by-ip`, `mercadopago-webhook` y `assistant-by-ip` por la IP real; pasar la variable por Compose y `.env.example`; verificar con Integration que dos IPs reenviadas desde proxy confiable tienen límites independientes y que un emisor no confiable no puede cambiar la IP.

## 5. Interfaz del pasajero

- [x] 5.1 Añadir el botón flotante Sparkles «Asistente» a `PassengerLayout`, visible solo fuera de `checkoutFlow`, elevado sobre la navegación móvil y enlazado al panel; verificar visibilidad responsive y exclusión en asientos/datos/pago/emitido con RTL.
- [x] 5.2 Crear `AssistantPanel` con drawer desktop y hoja móvil, cierre Escape, foco atrapado, contador, ejemplos, conversación, estado de carga y aviso de IA; verificar navegación por teclado y reduced-motion con RTL.
- [x] 5.3 Conectar el panel a `POST /api/v1/assistant/trip-query`, reutilizar catálogo/componentes/errores existentes, presentar hasta cinco viajes y enlazar a asientos/resultados con los mismos filtros; probar tarjeta, ejemplo, 429, 503, sin resultados y mensajes no técnicos con RTL.

## 6. Verificación de integración y entrega

- [x] 6.1 Añadir y compilar Integration con proveedor Fake para respuesta con viajes de seed, aclaración, 400, 429 en la solicitud 11 y 503 con gateway fallido; dejar el comando filtrado en el resumen si Testcontainers requiere Docker.
- [x] 6.2 Añadir Jest API y solicitud Postman para 200 y 400; verificar assertions, JSON válido y que los scripts no requieren sesión ni cambian contadores globales de login.
- [x] 6.3 Ejecutar Unit, Architecture, Jest frontend y Jest API; revisar cobertura de líneas de backend y frontend y agregar pruebas si cualquiera queda bajo 80 %, sin introducir umbrales nuevos que hagan fallar CI.
- [x] 6.4 Ejecutar `dotnet build --no-restore`, `dotnet test` (Unit, Architecture e Integration), builds frontend, Jest con cobertura y `openspec validate add-travel-assistant --strict` y `openspec validate --all --strict`; registrar pruebas que dependan de Docker/Anthropic como pendientes, nunca usar credenciales reales en CI.

## 7. Ajustes de conversación y resultados

- [x] 7.1 Aceptar `context` opcional con la última interpretación válida; validar sus campos como la salida del proveedor y completar solo los campos ausentes de la nueva interpretación; no enviar contexto al proveedor. Cubrir con Unit e Integration.
- [x] 7.2 Resolver en Application y Fake ciudades con errores de tipeo mediante Levenshtein ≤ 2 sobre texto normalizado, aceptando solo una candidata única; el Fake analiza palabras y bigramas. Probar «cnagallo», «canglllo» y una coincidencia ambigua con Unit.
- [x] 7.3 Si la fecha consultada no tiene viajes, buscar hasta siete fechas siguientes con los mismos filtros y horizonte máximo de 60 días; devolver la próxima salida y sus viajes, o conservar el mensaje actual si no hay resultados. Cubrir con Unit.
- [x] 7.4 Mostrar aclaraciones y búsquedas sin resultados como burbujas compactas; en esta última incluir «Probar mañana» y «Ver otra ruta». Cubrir con Jest/RTL.
- [x] 7.5 Incorporar `faqTopic` como enum estricto en ambos gateways; responder con textos fijos del backend y enlace a `/pasajero/ayuda` cuando sea una FAQ sin destino; dar respuesta fija general a consultas fuera de viajes y FAQ; agregar ejemplo clicable y pruebas Unit, Integration y RTL (Integration compila; ejecutar con Docker).
