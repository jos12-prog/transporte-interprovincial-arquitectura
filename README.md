# Plataforma Integrada de Reservas y Gestión de Transporte Interprovincial

## 1. Descripción del Proyecto

Proyecto académico orientado al análisis, diseño y documentación formal de la arquitectura de una **Plataforma Integrada de Reservas y Gestión de Transporte Interprovincial** en la región de Ayacucho y sus rutas interregionales.

La plataforma centraliza la oferta de servicios de múltiples empresas y agencias de transporte, permitiendo a los pasajeros consultar rutas, horarios, tarifas y disponibilidad de asientos numerados en tiempo real, adquiriendo pasajes de manera digital, segura y sin fricciones.

La arquitectura aborda escenarios críticos de alta demanda (Semana Santa, Fiestas Patrias, festividades regionales) con el objetivo de diseño de **cero sobreventa**, aislamiento seguro de información entre empresas competidoras y alta mantenibilidad mediante un **Monolito Modular con Clean Architecture**.

* **Caso de estudio:** Plataforma integrada de reservas y gestión de transporte interprovincial en Ayacucho.
* **Curso:** Arquitectura de Software — IS-488.
* **Semestre:** 2026-II.

---

## Guía operativa

### Acceso público

- **Aplicación:** https://rutaandina.me (dominio propio con DNS y CDN de Cloudflare, SSL Full strict).
- **Dirección alternativa de Azure:** https://rutaandina.westus2.cloudapp.azure.com (misma VM; la usa el webhook de Mercado Pago).
- **Infraestructura:** Azure VM + Docker Compose (3 réplicas de la API detrás de un gateway Nginx) + Caddy con Let's Encrypt; despliegue continuo con GitHub Actions. Detalle en [despliegue-produccion.md](docs/02-arquitectura-software/despliegue-produccion.md).
- **Pasajero:** crear una cuenta con "Regístrate gratis".
- **Personal de prueba:** `superadmin@rutaandina.test`, `admin.agencia@andesexpress.test` y `agente@andesexpress.test`. Las contraseñas están solo en el `.env` del servidor y no se publican.
- **Pagos:** Mercado Pago en modo prueba. Tarjeta Visa `4009 1753 3280 6176`, CVV `123`, vencimiento `11/30`, titular `APRO` (aprobado) u `OTHE` (rechazado).

### Arranque local

Requisitos: Docker Desktop, .NET 8 SDK y Node.js 22 (los dos últimos solo para pruebas fuera de Docker).

```powershell
Copy-Item .env.example .env          # completar contraseñas y llaves de prueba
./scripts/generate-dev-jwt-keys.ps1  # par RSA para JWT en .secrets/jwt
docker compose up --build -d
```

| Servicio | Ruta local |
|---|---|
| Web (React + Nginx) | http://localhost:3000 |
| API .NET 8 | http://localhost:8080 |
| Swagger / OpenAPI | http://localhost:8080/swagger |
| Estado de dependencias | http://localhost:8080/health (PostgreSQL, Redis, RabbitMQ y workers de notificación) |
| Consola RabbitMQ | http://localhost:15672 |

### Variables requeridas

Todas están declaradas, sin valores secretos, en [`.env.example`](.env.example). El `.env` real nunca se sube al repositorio.

| Grupo | Variables |
|---|---|
| Base de datos y caché | `POSTGRES_*`, `REDIS_HOST`, `REDIS_PORT` |
| Mensajería | `RABBITMQ_HOST`, `RABBITMQ_PORT`, `RABBITMQ_USER`, `RABBITMQ_PASSWORD` |
| Autenticación | `JWT_*`, `LOGIN_ATTEMPT_HMAC_KEY`, `IDENTITY_SEED_*_PASSWORD` |
| Pagos | `PAYMENTS_PROVIDER` (`Fake` o `MercadoPago`), `MERCADOPAGO_PUBLIC_KEY`, `MERCADOPAGO_ACCESS_TOKEN`, `MERCADOPAGO_WEBHOOK_SECRET` |
| Notificaciones | `WHATSAPP_PROVIDER` (`Fake` o `WhatsApp`), `WHATSAPP_ACCESS_TOKEN`, `WHATSAPP_PHONE_NUMBER_ID`, `WHATSAPP_BUSINESS_ACCOUNT_ID`, `WHATSAPP_TEMPLATE_NAME` |

En desarrollo y CI se usan los proveedores `Fake`. En `Production`, la API no arranca si pagos o WhatsApp siguen en `Fake`.

### Pruebas y verificación

| Tipo | Comando |
|---|---|
| Unitarias y arquitectura | `dotnet test tests/Unit/TransportPlatform.Unit.Tests.csproj` y `dotnet test tests/Architecture/TransportPlatform.Architecture.Tests.csproj` |
| Integración (Testcontainers) | `dotnet test tests/Integration/TransportPlatform.Integration.Tests.csproj -m:1 -nodeReuse:false` |
| Frontend (Jest + cobertura) | `npm --prefix src/frontend test -- --coverage` |
| API (Jest, con Compose encendido) | `npm --prefix tests/api test -- --runInBand` |
| Postman / Newman | ver [`tests/postman/README.md`](tests/postman/README.md) |
| Carga y concurrencia (k6) | ver [`tests/performance/README.md`](tests/performance/README.md) |

GitHub Actions ([`ci.yml`](.github/workflows/ci.yml)) ejecuta todas las suites en cada push. Resultados y capturas: [`docs/evidencias/README.md`](docs/evidencias/README.md).

### Despliegue y recuperación

Procedimiento completo (VM, Docker, `.env`, HTTPS y verificación): [`docs/02-arquitectura-software/despliegue-produccion.md`](docs/02-arquitectura-software/despliegue-produccion.md).

- **Actualizar** tras un merge a `main`: en la VM, `git pull` y luego `docker compose up -d --build`. Los datos de PostgreSQL se conservan en su volumen.
- **Cambiar solo variables del `.env`:** `docker compose up -d api`.
- **Recuperación:** los contenedores tienen la política `unless-stopped` y vuelven a encenderse si la VM se reinicia. Para revisarlos: `docker compose ps` y `docker compose logs api --since 10m`.

### Limitaciones conocidas

- Mercado Pago funciona en modo prueba, solo con tarjetas de prueba.
- WhatsApp usa el número de prueba de Meta: solo envía a números verificados y requiere la plantilla `pasaje_confirmado` aprobada.
- La dirección es un subdominio de Azure; el dominio propio y la CDN (Cloudflare) quedan pendientes.
- Todo corre en una sola VM (sin alta disponibilidad); el escalado horizontal está documentado, pero no desplegado.

---

## 2. Estructura y Navegación de la Documentación

A continuación se detalla la organización de los artefactos técnicos y su correspondencia dentro del repositorio:

| Etapa del Proceso | Propósito | Documento en el Repositorio | Conceptos Clave Implementados |
|---|---|---|---|
| **Necesidad del Negocio** | Definición del problema y contexto | [`00-necesidad-del-negocio.md`](docs/01-analisis-de-sistema/00-necesidad-del-negocio.md) | Problemática del transporte en Ayacucho, centralización de oferta, reducción de sobreventas. |
| **Requisitos y Restricciones** | Alcance funcional y limitaciones | [`01-actores.md`](docs/01-analisis-de-sistema/01-actores.md)<br/>[`02-historias-de-usuario.md`](docs/01-analisis-de-sistema/02-historias-de-usuario.md)<br/>[`03-requisitos-funcionales.md`](docs/01-analisis-de-sistema/03-requisitos-funcionales.md)<br/>[`05-restricciones.md`](docs/01-analisis-de-sistema/05-restricciones.md) | 4 Actores humanos, 2 integraciones externas (Mercado Pago y WhatsApp), HU01–HU44, RF01–RF49, Restricciones RC01–RC15. |
| **Atributos de Calidad** | Requerimientos no funcionales y escenarios | [`04-atributos-de-calidad.md`](docs/01-analisis-de-sistema/04-atributos-de-calidad.md)<br/>[`08-escenarios-atributos-calidad.md`](docs/01-analisis-de-sistema/08-escenarios-atributos-calidad.md) | AC01 a AC10 (Rendimiento, Escalabilidad, Concurrencia, Seguridad, etc.) con escenarios medibles EQ-01 a EQ-10. |
| **Drivers Arquitectónicos** | Factores de mayor impacto técnico | [`06-drivers-arquitectonicos.md`](docs/01-analisis-de-sistema/06-drivers-arquitectonicos.md) | DA01 a DA14 priorizados (concurrencia, prevención de sobreventa, aislamiento multiempresa, reserva temporal). |
| **Decisiones Arquitectónicas** | Registro y justificación técnica | [`07-decisiones-arquitectonicas.md`](docs/01-analisis-de-sistema/07-decisiones-arquitectonicas.md) | ADR-01 a ADR-15 formalizadas (Monolito modular, Clean Architecture, PostgreSQL, Redis, RabbitMQ, Mercado Pago, WhatsApp). |
| **Estilo Arquitectónico** | Estructuración global del backend | [`estilo-arquitectonico.md`](docs/02-arquitectura-software/estilo-arquitectonico.md)<br/>[`arquitectura-inicial.md`](docs/02-arquitectura-software/arquitectura-inicial.md) | Arquitectura en capas + Monolito modular. Organización lógica en capas con unidad de despliegue unificada. |
| **Enfoque Arquitectónico** | Organización interna del código | [`enfoque-arquitectonico.md`](docs/02-arquitectura-software/enfoque-arquitectonico.md) | Clean Architecture por módulo (Dominio, Aplicación, Infraestructura, Presentación) y regla de dependencias. |
| **Tácticas Arquitectónicas** | Técnicas concretas para atributos de calidad | [`tacticas-arquitectonicas.md`](docs/02-arquitectura-software/tacticas-arquitectonicas.md) | Caché Redis (búsquedas y catálogos, TTL 60 s), RabbitMQ, bloqueo por TripSeat, Rate Limiting y Adapter. |
| **Diseño de Componentes** | Módulos del sistema y relaciones | [`componentes-arquitectonicos.md`](docs/02-arquitectura-software/componentes-arquitectonicos.md)<br/>[`Nivel3-Diagrama-de-Componentes.md`](docs/04-modelo-c4/Nivel3-Diagrama-de-Componentes.md) | 7 Módulos de negocio (MI01 a MI07) delimitados con contratos públicos de comunicación. |
| **Diseño Interno (Código)** | Principios SOLID y patrones de diseño | [`principios-de-diseño.md`](docs/03-diseño-de-software/diseño-interno/principios-de-diseño.md)<br/>[`patrones-de-diseño.md`](docs/03-diseño-de-software/diseño-interno/patrones-de-diseño.md)<br/>[`diseño-interno-de-modulos.md`](docs/03-diseño-de-software/diseño-interno/diseño-interno-de-modulos.md)<br/>[`Nivel4-DiagramadeCodigo.md`](docs/04-modelo-c4/Nivel4-DiagramadeCodigo.md) | SOLID, Patrones GoF (Repository, Strategy, Adapter, Factory), casos de uso y agregados en C# (.NET 8). |
| **Tecnologías y Despliegue** | Herramientas y modelo operativo | [`tecnologias-y-despliegue.md`](docs/02-arquitectura-software/tecnologias-y-despliegue.md) | React 18, TypeScript, ASP.NET Core 8, PostgreSQL 16, Redis, RabbitMQ, Nginx, Docker y CI/CD con GitHub Actions. |
| **Modelo C4** | Vistas jerárquicas de arquitectura | [`04-modelo-c4/`](docs/04-modelo-c4/) (Niveles 1 a 4) | Nivel 1 (Contexto), Nivel 2 (Contenedores), Nivel 3 (Componentes) y Nivel 4 (Código y Secuencia). |

---

## 3. Conteo y alcance reconciliados

El corpus mantiene **14 drivers (DA01–DA14) y 15 decisiones (ADR-01–ADR-15)**. La v1 es web responsive; usa asientos numerados, venta presencial directa por agentes y pagos Mercado Pago reconciliados. Choferes, réplica de lectura y app móvil nativa quedan como evolución futura. Las reglas comerciales de cancelación/reprogramación permanecen pendientes de validar.

**Cero sobreventa** es un objetivo de diseño garantizado por los mecanismos de ADR-07 y verificado mediante EQ-02.

## 4. Modelo de Representación y Documentación

El sistema utiliza tres instrumentos complementarios para comunicar y documentar la arquitectura:

```mermaid
flowchart LR
    subgraph C4["<b>1. C4 Model (Vistas)</b>"]
        C4_DESC["<b>Vista general y estructura del sistema</b><br/>• Nivel 1: Contexto<br/>• Nivel 2: Contenedores<br/>• Nivel 3: Componentes<br/>• Nivel 4: Código"]
    end

    subgraph UML["<b>2. UML (Diagramas)</b>"]
        UML_DESC["<b>Diseño detallado</b><br/>• Diagrama de Clases<br/>• Diagrama de Secuencia<br/>• Diagrama de Componentes<br/>• Diagrama de Despliegue"]
    end

    subgraph ADR["<b>3. ADRs (Decisiones)</b>"]
        ADR_DESC["<b>Decisiones arquitectónicas y justificación</b><br/>• Contexto y problema<br/>• Alternativas evaluadas<br/>• Decisión adoptada<br/>• Consecuencias y trade-offs"]
    end

    classDef c4 fill:#E1F5FE,stroke:#03A9F4,color:#01579B
    classDef uml fill:#F3E5F5,stroke:#AB47BC,color:#4A148C
    classDef adr fill:#FFF3E0,stroke:#FF9800,color:#E65100
    class C4,C4_DESC c4
    class UML,UML_DESC uml
    class ADR,ADR_DESC adr
```


## 5. Diagramas pendientes de regenerar

Los siguientes artefactos bajo `img/` contienen o representan etiquetas, IDs o conceptos previos a la línea base normalizada. Se conservan los archivos binarios y SVG sin edición; quedan **pendiente de regenerar**:

- `arquitectura-inicial.svg` — IDs/contenido de arquitectura y límites v1.
- `componentes-arquitectonicos.svg` — contratos, nombres de componentes y persistencia.
- `diagrama-codigo-c4.svg` — interfaces, métodos, estados y patrones anteriores.
- `diagrama-componentes-c4.svg` — nombres/relaciones de componentes y alcance.
- `diagrama-contenedores-c4.svg` — IDs de decisiones, cliente y persistencia.
- `diagrama-contexto-c4.svg` — selección por asiento y alcance del cliente.
- `diagrama-secuencia-c4.svg` — flujo anterior de reserva y pago.
- `enfoque-arquitectonico.svg` — nombres/capas e IDs previos.
- `estilo-arquitectonico.svg` — vocabulario y límites de arquitectura previos.
- `estructura-interna-reservas.png` — clases y contratos previos.
- `patron-strategy-disponibilidad.png` — Strategy de disponibilidad/cupos, reemplazado por `ICancellationPolicy`.
- `secuencia-crear-reserva.png` — flujo y términos previos de reserva/asignación.
