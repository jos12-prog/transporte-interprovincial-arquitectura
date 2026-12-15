# Modelo C4 — Nivel 1: Diagrama de Contexto del Sistema

## 1. Propósito

El diagrama de contexto muestra a **RutaAndina**, la plataforma de reservas de transporte interprovincial desde Ayacucho (Huamanga) hacia sus provincias, como una sola caja: quién la usa y con qué sistemas externos conversa. Refleja el sistema tal como está desplegado en https://rutaandina.me (diciembre de 2026).

---

## 2. Diagrama de contexto

![Diagrama de contexto del sistema (C4, nivel 1)](../../img/c4/contexto.png)

*Figura 1. Diagrama de contexto (C4, nivel 1). Fuente Mermaid: [`img/c4/contexto.mmd`](../../img/c4/contexto.mmd).*

---

## 3. Actores

| ID | Actor | Qué hace en el sistema |
|---|---|---|
| **ACT01** | **Pasajero** | Busca viajes (también con el asistente en lenguaje natural), elige asientos en el mapa, los retiene 10 minutos, registra a los pasajeros, paga con tarjeta y descarga sus pasajes en PDF desde "Mis viajes". |
| **ACT02** | **Agente de ventanilla** | Vende pasajes presenciales de su agencia: elige viaje y asientos, registra pasajeros (celular, nombres y apellidos obligatorios; DNI opcional) y cobra en efectivo, Yape/Plin o POS. |
| **ACT03** | **Administrador de agencia** | Gestiona rutas, tarifas, vehículos y programación de viajes (individual o por lote), reprecia viajes futuros, administra las cuentas de los agentes de su agencia y revisa su tablero. |
| **ACT04** | **Superadministrador** | Registra empresas y agencias, las activa o desactiva, administra modelos de vehículo y crea y gestiona las cuentas del personal de las empresas. |

---

## 4. Sistema central

**RutaAndina** concentra:

* **Búsqueda y asistente:** búsqueda de salidas por origen, destino y fecha, con caché de 60 s; un asistente de viajes que interpreta frases como "quiero ir a Huanta mañana".
* **Reservas sin sobreventa:** retención digital de asientos por 10 minutos (máximo 10 asientos), bloqueo de filas en PostgreSQL e índice único parcial que impide dos reservas activas sobre el mismo asiento.
* **Ventas y pagos:** pago en línea con Mercado Pago (Card Payment Brick) y venta en ventanilla; ambos emiten pasajes con código y PDF.
* **Multiempresa y multiagencia:** cada usuario del personal solo opera las agencias asignadas en su token (`company_id`, `agency_ids`).

---

## 5. Sistemas externos

| Sistema externo | Para qué se usa | Cómo se integra |
|---|---|---|
| **Mercado Pago** (EXT01) | Cobro con tarjeta en modo de prueba, consulta de órdenes y reembolsos. | `IPaymentGateway` → `MercadoPagoPaymentAdapter`. Salida HTTPS con `X-Idempotency-Key`; entrada por webhook firmado (HMAC SHA-256, `x-signature`), con reconciliación idempotente. |
| **WhatsApp Cloud API (Meta)** (EXT02) | Aviso de compra confirmada al celular del pasajero (plantilla `pasaje_confirmado`), tanto en la compra en línea como en la venta de ventanilla, solo con consentimiento. | `INotificationGateway` → `WhatsAppNotificationAdapter`, despachado de forma asíncrona por RabbitMQ. |
| **Anthropic Claude API** (EXT03) | Extraer origen, destino y fecha de la consulta escrita por el pasajero. | `ITravelAssistantGateway` → `ClaudeTravelAssistantGateway`. La búsqueda real la hace siempre el sistema; el modelo no inventa horarios ni precios. |

Cada adaptador tiene su implementación falsa (`FakePaymentGateway`, `FakeNotificationGateway`, `FakeTravelAssistantGateway`) para desarrollo y pruebas automatizadas.

---

## 6. Interacciones

1. **Pasajero → RutaAndina:** desde el navegador (escritorio o móvil) busca, reserva, paga y descarga pasajes.
2. **Agente → RutaAndina:** usa la pantalla de ventanilla de su agencia para vender y emitir pasajes.
3. **Administrador de agencia → RutaAndina:** configura el catálogo y la programación, y consulta el tablero.
4. **Superadministrador → RutaAndina:** configura empresas, agencias, modelos de vehículo y personal.
5. **RutaAndina ↔ Mercado Pago:** crea la orden con el token de la tarjeta; Mercado Pago avisa cambios por webhook. Si la aprobación llega después de vencer la retención, se confirma solo si los asientos siguen libres; si no, se reembolsa.
6. **RutaAndina → WhatsApp:** tras confirmar una venta (en línea o en ventanilla), un mensaje del outbox llega a RabbitMQ y el consumidor envía la plantilla.
7. **RutaAndina → Anthropic:** el asistente envía la frase del pasajero y recibe una intención estructurada (origen, destino, fecha).
