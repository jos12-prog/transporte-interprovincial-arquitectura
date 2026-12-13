# Proposal

## Why

Se incorporará una forma conversacional de iniciar una búsqueda para pasajeros que no conocen los filtros o nombres exactos de las ciudades. La IA solo traducirá el texto a criterios; la plataforma mantendrá la autoridad sobre rutas, fechas, precios, disponibilidad y resultados.

## What Changes

- Agregar en MI06 un caso de uso que interprete consultas en español, normalice los criterios y reutilice la búsqueda pública existente.
- Incorporar proveedores intercambiables Fake y Claude, con salida estructurada validada, límites de privacidad y errores controlados.
- Exponer `POST /api/v1/assistant/trip-query` de forma anónima, con límites por IP y respuestas ProblemDetails.
- Añadir un panel conversacional al inicio y resultados del pasajero, con tarjetas de viajes reales y acciones hacia los flujos de búsqueda y selección de asientos existentes.
- Cubrir el comportamiento con pruebas Unit, Integration, Jest/API y Postman; CI usará Fake y nunca llamará a Anthropic.

## Capabilities

### New Capabilities

Ninguna. El asistente extiende la búsqueda pública de viajes existente.

### Modified Capabilities

- `trip-search`: añadir la interpretación asistida de consultas, su endpoint, el panel de pasajero, sus respuestas de aclaración y los límites de seguridad y disponibilidad.

## Impact

- **Módulo:** MI06 Consultas y Reportes, con un contrato público añadido en MI03 Transporte y Programación para recuperar las ciudades de rutas activas; el Host configura proveedores, endpoint y rate limiting.
- **Frontend:** `PassengerLayout`, un nuevo `AssistantPanel` y componentes reutilizables de viaje en `src/frontend`.
- **Dependencia:** usar el paquete `Anthropic` 13.20.0 ya presente en Central Package Management; no se propone añadir otra dependencia.
- **Trazabilidad propuesta:** HU45 y RF50 (siguientes identificadores tras HU44/RF49), RC15, EQ-01 y EQ-03, y ADR-16 (nueva decisión de integración con IA, a documentar posteriormente en `docs/`). El cambio no edita esos documentos.
- **Fuera de alcance:** reservar, retener, pagar o elegir asientos desde la IA; generar itinerarios o viajes; modificar precios o disponibilidad; usar herramientas/agentes; responder con texto redactado por el modelo; autenticación del endpoint; destinos fuera del catálogo de nueve ciudades; y cambios a documentación fuera de los artefactos de este change.
