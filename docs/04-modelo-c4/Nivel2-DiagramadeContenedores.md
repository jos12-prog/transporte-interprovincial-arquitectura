# Modelo C4 — Nivel 2: Diagrama de Contenedores

## 1. Propósito

Este nivel abre la caja de RutaAndina y muestra sus unidades ejecutables y de datos, la tecnología de cada una y cómo se comunican. Corresponde al despliegue real de producción: una VM de Azure detrás de Cloudflare, con todo el sistema en Docker Compose y la API escalada a 3 réplicas.

---

## 2. Diagrama de contenedores

![Diagrama de contenedores (C4, nivel 2)](../../img/c4/contenedores.png)

*Figura 1. Diagrama de contenedores (C4, nivel 2). Fuente Mermaid: [`img/c4/contenedores.mmd`](../../img/c4/contenedores.mmd).*

---

## 3. Contenedores

| Contenedor | Tecnología | Responsabilidad |
|---|---|---|
| **Cloudflare** (borde, externo) | DNS, CDN y proxy con TLS, modo SSL Full (strict) | Publica `rutaandina.me`, oculta la IP de la VM y cifra el tramo navegador–borde y borde–origen. |
| **Caddy** | Caddy en contenedor con `--network host`, fuera de Compose | Proxy inverso de la VM: certificados Let's Encrypt para `rutaandina.me` y la URL de Azure, confía solo en los rangos de Cloudflare para tomar la IP real (`CF-Connecting-IP`) y reenvía a `localhost:3000`. |
| **frontend** | nginx + SPA React 18, TypeScript, Vite, Tailwind CSS, lucide-react | Sirve la SPA y reenvía `/api/` al gateway. Interfaz para pasajero, ventanilla, administrador de agencia y superadministrador. |
| **gateway** | nginx 1.27-alpine, `least_conn` | Balanceador interno entre las réplicas de la API; en el benchmark expone la cabecera `X-Instance` para ver qué réplica respondió. |
| **api × 3** | ASP.NET Core 8 (C#), monolito modular con Clean Architecture | Los 7 módulos de negocio, API REST `/api/v1`, autenticación JWT Bearer, rate limiting, y los procesos en segundo plano (expiración de retenciones, despacho del outbox, consumidor de notificaciones). Las migraciones se aplican al arrancar con un advisory lock de PostgreSQL para que solo una réplica migre. |
| **postgres** | PostgreSQL 16, `max_connections=200` | Fuente única de verdad. Un esquema por módulo; transacciones ACID y bloqueo de filas para los asientos. |
| **redis** | Redis 7 | Caché de búsqueda de viajes (TTL 60 s) compartida por las réplicas, y contadores de rate limiting distribuido. |
| **rabbitmq** | RabbitMQ 3 | Exchange `transport.events` para los eventos `OnlineSaleConfirmed`, `CounterSaleWhatsappRequested` y `CounterSaleCompleted`, con cola de reintento y cola de mensajes muertos para las notificaciones. |

---

## 4. Detalle

### 4.1. frontend (SPA)
* Se descarga como recursos estáticos y corre en el navegador.
* Mapa de asientos por piso, formulario de pasajeros y Card Payment Brick de Mercado Pago.
* Ventanilla del agente, paneles de administración con acciones de fila visibles y el asistente de viajes.
* La sesión (token JWT) se guarda en el almacenamiento del navegador y se envía como `Authorization: Bearer`.

### 4.2. api (monolito modular, 3 réplicas)
* Siete módulos: IdentityAccess, CompaniesAgencies, TransportScheduling, Reservations, SalesPayments, QueriesReports y AuditNotifications. Cada uno tiene capas Domain, Application, Infrastructure y Presentation, y las reglas de dependencia se verifican con NetArchTest.
* El token lleva `role`, `company_id` y `agency_ids`. Las rutas de personal incluyen `{agencyId}` y el `AgencyScopeAuthorizationHandler` comprueba que esa agencia esté entre las asignadas y pertenezca a la empresa del usuario.
* Las réplicas no guardan estado en memoria: la caché y el rate limiting viven en Redis, y los procesos en segundo plano usan `FOR UPDATE SKIP LOCKED` para no procesar dos veces lo mismo.

### 4.3. postgres
* Esquemas `identity_access`, `companies_agencies`, `transport_scheduling`, `reservations`, `sales_payments`, `audit_notifications` y `queries_reports`, cada uno con su DbContext.
* La reserva de asientos bloquea las filas con `SELECT … FOR UPDATE` en orden de id (evita interbloqueos) y un índice único parcial sobre el asiento con `status IN ('Held','Confirmed')` hace imposible la sobreventa aunque falle la lógica de aplicación.
* Índices compuestos para la búsqueda de viajes y el conteo de asientos (ver [escalabilidad-bd.md](../evidencias/escalabilidad-bd.md)).

### 4.4. redis
* Solo guarda resultados de búsqueda (60 s) y contadores de rate limiting. Nunca mapas de asientos ni reservas.
* Si Redis falla, la búsqueda sigue yendo a PostgreSQL (circuito abierto 30 s); los endpoints con rate limiting responden 503 en lugar de quedar sin protección.

### 4.5. rabbitmq
* La venta en línea escribe `OnlineSaleConfirmed` y la de ventanilla `CounterSaleWhatsappRequested` en la tabla outbox, dentro de la misma transacción de la venta; un worker los publica con confirmaciones del publicador.
* AuditNotifications consume, envía el WhatsApp y registra la entrega de forma idempotente; los fallos transitorios pasan por la cola de reintento y, agotados, a la de mensajes muertos.

---

## 5. Comunicación y seguridad

| Tramo | Protocolo | Controles |
|---|---|---|
| Navegador → Cloudflare → Caddy | HTTPS (TLS de Cloudflare y certificado Let's Encrypt en el origen) | SSL Full (strict); `www` redirige 301 al dominio principal. |
| Caddy → frontend → gateway → api | HTTP dentro de la VM | Puertos internos enlazados a `127.0.0.1`; el grupo de seguridad de Azure solo abre 22, 80 y 443. Cabecera `X-Forwarded-For` con la IP real del cliente. |
| SPA → api | REST JSON sobre HTTPS | JWT Bearer; mismo origen (la SPA llama a `/api/` en su propio dominio, sin CORS); rate limiting en Redis: login 20/min, webhook 30/min y asistente 10/min por IP. |
| api → PostgreSQL | Npgsql | Pool de 40 conexiones por réplica (3 × 40 < 200); credenciales solo en `.env` de la VM. |
| api → Mercado Pago | HTTPS | `Authorization: Bearer`, `X-Idempotency-Key`. |
| Mercado Pago → api (webhook) | HTTPS a la URL de Azure | Firma HMAC SHA-256 (`x-signature`, `x-request-id`), cuerpo máximo 32 KiB, consulta de la orden antes de actuar. |
| api → WhatsApp / Anthropic | HTTPS | Tokens solo en `.env` de la VM; implementaciones falsas en desarrollo y CI. |

---

## 6. Decisiones relacionadas

* **ADR-01** Monolito modular, **ADR-02** Clean Architecture, **ADR-03** API REST, **ADR-04** PostgreSQL.
* **ADR-05** Base compartida con esquema por módulo y aislamiento por empresa y agencia; **ADR-06** RBAC con ámbito de agencia.
* **ADR-07** Bloqueo por asiento e índice único parcial contra la sobreventa; **ADR-08** retención de 10 minutos con expiración distribuida.
* **ADR-09** Redis para caché de lectura (60 s); **ADR-10** RabbitMQ para procesamiento asíncrono con outbox.
* **ADR-11** Mercado Pago mediante Adapter; **ADR-12** WhatsApp Cloud API asíncrono.
* **ADR-14** Escalamiento horizontal: 3 réplicas detrás de nginx `least_conn`; evidencia en [entrega-final.md](../evidencias/entrega-final.md).

---

## 7. Alcance de la versión entregada

Aplicación web responsive. Quedan fuera: app móvil nativa, módulo de choferes, réplica de lectura de PostgreSQL y orquestación con Kubernetes. Estados implementados: reserva `Held`, `Confirmed`, `Cancelled`, `Expired`, `Rescheduled`; asiento de viaje `Available`, `Held`, `Confirmed`; pago `Pending`, `Approved`, `Rejected`, `Error`, `Refunded`; pasaje `Issued`.
