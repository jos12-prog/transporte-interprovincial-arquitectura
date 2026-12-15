# Tecnologías, Implementación y Despliegue

## 1. Principio rector (Paso 11)

> **La tecnología implementa decisiones: no define por sí sola la arquitectura.**
>
> Las tecnologías seleccionadas son el medio para concretar los estilos, enfoques y tácticas arquitectónicas decididas en fases previas para satisfacer los drivers del sistema. No se elige una arquitectura porque se usa una tecnología; se selecciona la tecnología adecuada para materializar las decisiones de diseño.

---

## 2. Stack tecnológico del sistema

| Capa / Función | Tecnología seleccionada | Justificación arquitectónica | Decisión relacionada |
|---|---|---|:---:|
| **Frontend Web** | React 18 + TypeScript + Vite | Interfaz SPA reactiva con tipado estricto. Vite provee compilación rápida. TypeScript previene errores en la selección de asientos y operaciones multiagencia. | ADR-03 |
| **Estilos e interfaz** | Tailwind CSS | Diseño adaptable y responsive para pasajeros (web) y agentes (ventanilla). | ADR-03 |
| **Backend API** | ASP.NET Core 8 (C#) | Plataforma de alto rendimiento con soporte nativo de Inyección de Dependencias, concurrencia asíncrona y middlewares seguros. | ADR-01, ADR-02, ADR-14 |
| **Acceso a datos** | Entity Framework Core 8 + Npgsql | ORM con un DbContext por módulo, migraciones y consultas SQL nativas con bloqueo pesimista (`FOR UPDATE`). | ADR-04, ADR-05 |
| **Base de datos** | PostgreSQL 16+ | Motor relacional con soporte ACID estricto, índice único parcial sobre el asiento reservado (`status IN ('Held','Confirmed')`) para evitar la sobreventa y bloqueo de filas con `SELECT … FOR UPDATE`. | ADR-04, ADR-07 |
| **Caché** | Redis 7 | Caché de búsqueda de viajes (TTL 60 s) compartida por las réplicas y contadores de rate limiting (`RedisRateLimiting.AspNetCore`). Componente obligatorio desde la primera versión (RC12). | ADR-09 |
| **Cola de mensajería** | RabbitMQ | Cola durable para procesamiento asíncrono de notificaciones y eventos secundarios. Componente obligatorio desde la primera versión (RC13). | ADR-10 |
| **Borde y DNS** | Cloudflare Free + dominio `rutaandina.me` | DNS, CDN y proxy con TLS (SSL Full strict); oculta la IP de la VM. | ADR-14 |
| **Proxy inverso** | Caddy | HTTPS con certificados Let's Encrypt en la VM; toma la IP real del cliente solo de los rangos de Cloudflare. | ADR-06 |
| **Balanceador interno** | nginx 1.27 (`least_conn`) | Reparte las solicitudes entre las 3 réplicas de la API; el contenedor `frontend` (también nginx) sirve la SPA y reenvía `/api/`. | ADR-14 |
| **Servidor** | Azure VM Ubuntu 24.04, B2als_v2 (2 vCPU, 4 GiB) | Cuenta Azure for Students; el grupo de seguridad solo abre 22, 80 y 443. | ADR-14 |
| **Contenedores** | Docker y Docker Compose | Empaquetamiento estándar, reproducible y portable de todos los entornos: desarrollo, pruebas y producción. | ADR-14 |
| **Control de versiones** | Git y GitHub | Repositorio centralizado de código y documentación arquitectónica con control de ramas. | — |
| **Pipeline CI/CD** | GitHub Actions (`ci.yml`, `e2e.yml`, `cd.yml`) | CI: compilación, pruebas unitarias, de arquitectura, integración, frontend y Newman. E2E: Playwright en cada push a `main`. CD: despliegue por SSH a la VM con respaldo, verificación de salud y rollback automático. | ADR-15 |
| **Pruebas** | xUnit, Testcontainers, NetArchTest, Jest, Newman, k6, Playwright | Unitarias, integración con PostgreSQL/Redis/RabbitMQ reales, reglas de arquitectura, API, carga y extremo a extremo. | ADR-15 |
| **Observabilidad** | Serilog + Health Checks | Logs estructurados y endpoint `/health`, que usan Docker, el CD y el gateway para saber si una réplica está sana. | ADR-15 |
| **Pasajes en PDF** | QuestPDF + QRCoder | PDF de los pasajes con código QR. | — |
| **Asistente de viajes** | Anthropic Claude API (SDK `Anthropic`) mediante Adapter | Convierte la frase del pasajero en origen, destino y fecha; la búsqueda la hace el sistema. | — |
| **Pasarela de pagos** | Mercado Pago (mediante Adapter) | Pasarela que opera en Perú con soles y credenciales de prueba, integrada mediante `IPaymentGateway` → `MercadoPagoPaymentAdapter`. | ADR-11 |
| **Notificaciones** | WhatsApp Business Cloud API (mediante Adapter) | Confirmación de compra (plantilla `pasaje_confirmado`) en línea y en ventanilla, con consentimiento. Procesado de forma asíncrona mediante outbox y RabbitMQ. | ADR-10, ADR-12 |

---

## 3. Implementación y despliegue (Paso 12)

### 3.1. Justificación del despliegue monolítico modular

```mermaid
flowchart TD
    subgraph OPCIONES["Estrategias de despliegue evaluadas"]
        M["<b>Monolito Modular</b><br/>(1 solo despliegue)<br/>• Rápido crecimiento<br/>• Menor costo de operación<br/>• Transacciones ACID locales<br/>• Límites modulares claros"]
        MS["<b>Microservicios</b><br/>(Varios despliegues independientes)<br/>• Alta complejidad de red<br/>• Transacciones distribuidas (Saga)<br/>• Alto costo de infraestructura<br/>• No justificado en el alcance inicial"]
    end

    classDef mon fill:#E8F5E9,stroke:#4CAF50,color:#1B5E20
    classDef mic fill:#FFEBEE,stroke:#E57373,color:#B71C1C
    class M mon
    class MS mic
```

Para la Plataforma Integrada de Transporte Interprovincial se selecciona el **Monolito Modular** porque:

- **Despliegue unificado:** todos los módulos funcionales se compilan en un único binario ejecutable alojado en un contenedor Docker.
- **Consistencia garantizada:** las operaciones críticas de reserva y pago se coordinan dentro de la misma transacción PostgreSQL, eliminando la necesidad de consistencia eventual entre servicios.
- **Menor complejidad operacional:** evita la gestión de múltiples tuberías de despliegue y comunicación entre servicios independientes.
- **Evolución posible:** los límites modulares bien definidos permiten extraer un módulo como servicio independiente si el crecimiento futuro lo justifica.

---

### 3.2. Diagrama de despliegue físico

![Despliegue en producción](../../img/c4/contenedores.png)

*Figura. Despliegue real en producción (diciembre de 2026): Cloudflare → Caddy en la VM de Azure → Docker Compose con `frontend`, `gateway`, 3 réplicas de `api`, `postgres`, `redis` y `rabbitmq`. Fuente Mermaid: [`img/c4/contenedores.mmd`](../../img/c4/contenedores.mmd). El procedimiento completo está en [despliegue-produccion.md](despliegue-produccion.md).*

---

## 4. Alcance de despliegue

La versión entregada incluye navegador web responsive, API sin estado con 3 réplicas, PostgreSQL, Redis y RabbitMQ, publicada en https://rutaandina.me. No incluye réplica de lectura ni aplicación móvil nativa; ambas son evolución futura. Redis se limita a búsquedas de viajes y catálogos con TTL de 60 segundos.

## 5. Pipeline de CI/CD y flujo operativo

```mermaid
sequenceDiagram
    autonumber
    actor Dev as Desarrollador
    participant GH as GitHub (main)
    participant CI as CI (ci.yml)
    participant E2E as E2E (e2e.yml)
    participant CD as CD (cd.yml)
    participant VM as VM Azure

    Dev->>GH: git push a main
    GH->>CI: Dispara CI
    CI->>CI: Build, unitarias, arquitectura, integración (Testcontainers), frontend, Newman
    GH->>E2E: Dispara E2E (Playwright, 12 pruebas)
    CI-->>CD: CI en verde (workflow_run)
    CD->>VM: SSH: deploy-vm.sh <sha>
    VM->>VM: flock, pg_dump de respaldo, git merge --ff-only
    VM->>VM: docker compose up --build (3 réplicas)
    VM->>VM: /health y 3 réplicas sanas
    alt falla la verificación
        VM->>VM: Rollback al commit anterior
    end
    CD->>CD: Prueba de humo pública contra https://rutaandina.me
```

1. **Código en GitHub:** todo cambio de código y documentación se versiona en `main`; cada funcionalidad se desarrolla en una rama con su change de OpenSpec.
2. **Integración continua:** `ci.yml` compila backend y frontend y ejecuta pruebas unitarias, de arquitectura, de integración, de frontend y la colección de Newman. Si una falla, no se despliega.
3. **Pruebas extremo a extremo:** `e2e.yml` levanta el sistema y ejecuta Playwright sobre los flujos de pasajero, ventanilla y acceso.
4. **Despliegue continuo:** `cd.yml` se dispara cuando CI termina en verde (o a mano desde `main`) y entra por SSH a la VM. El script respalda la base, actualiza el código, reconstruye las imágenes y exige 3 réplicas sanas; si algo falla, vuelve al commit anterior.
5. **Operación:** el despliegue deja los contenedores con reinicio automático (`docker update --restart unless-stopped`); logs de Serilog y `/health` para diagnóstico.

---

## 6. Relación tecnologías — decisiones arquitectónicas

| Tecnología | Táctica que implementa | Decisión arquitectónica |
|---|---|---|
| PostgreSQL 16 | Bloqueo pesimista sobre TripSeat y transacciones ACID | ADR-07, ADR-08 |
| Redis | Búsquedas de viajes y catálogos (TTL 60 s) | ADR-09 |
| RabbitMQ | Colas y procesamiento asíncrono | ADR-12 |
| ASP.NET Core 8 (circuito propio en `RedisTripSearchCache`) | Circuit breaker de Redis (30 s) y reintentos exponenciales de notificaciones | ADR-09, ADR-10 |
| ASP.NET Core 8 + JWT | Autenticación y autorización RBAC | ADR-05, ADR-06 |
| ASP.NET Core 8 + Rate Limiting | Rate Limiting | ADR-06 |
| Cloudflare + Caddy | Terminación TLS y IP real del cliente | ADR-06 |
| nginx (gateway) | Balanceo `least_conn` entre réplicas | ADR-14 |
| Anthropic Claude (ClaudeTravelAssistantGateway) | Patrón Adapter para el asistente | — |
| Mercado Pago (MercadoPagoPaymentAdapter) | Patrón Adapter para pagos | ADR-11 |
| WhatsApp Business Cloud API (WhatsAppNotificationAdapter) | Patrón Adapter para notificaciones | ADR-12 |
| Serilog | Logs estructurados | ADR-15 |
| Docker + Docker Compose | Despliegue reproducible del monolito | ADR-01 |
| GitHub Actions | CI, E2E y CD con rollback | ADR-15 |
