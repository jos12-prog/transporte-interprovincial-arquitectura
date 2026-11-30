# Despliegue en producción — Sprint 3

> Documento técnico del despliegue público de RutaAndina. Sugerencia de ubicación en el repo: `docs/02-arquitectura-software/despliegue-produccion.md`.

## 1. URL pública

**https://rutaandina.westus2.cloudapp.azure.com**

| Recurso | URL |
|---|---|
| Aplicación web (pasajero) | https://rutaandina.westus2.cloudapp.azure.com |
| API (a través del proxy) | https://rutaandina.westus2.cloudapp.azure.com/api/v1/... |
| Webhook Mercado Pago | https://rutaandina.westus2.cloudapp.azure.com/api/v1/payments/mercadopago/webhook |

## 2. Proveedor y recursos

| Elemento | Valor |
|---|---|
| Proveedor | Microsoft Azure — suscripción **Azure for Students** (crédito de 100 USD, sin tarjeta) |
| Grupo de recursos | `rg-rutaandina` |
| Región | West US 2 (la suscripción de estudiante solo permite las regiones de la directiva *Allowed resource deployment regions*) |
| Máquina virtual | `vm-rutaandina`, Standard_B2als_v2 (2 vCPU, 4 GiB RAM, ~27 USD/mes), Ubuntu Server 24.04 LTS x64, disco de 30 GB, 4 GB de swap |
| IP pública | Estática, con etiqueta DNS de Azure `rutaandina` → `rutaandina.westus2.cloudapp.azure.com` |
| Grupo de seguridad de red (NSG) | Entrada permitida solo en 22 (SSH), 80 (HTTP) y 443 (HTTPS) |
| Acceso administrativo | SSH con par de claves RSA (usuario `azureuser`), sin contraseña |
| Certificado TLS | Let's Encrypt, emitido y renovado automáticamente por Caddy |

### 2.1. Plataforma y servicio

- **Proveedor:** Microsoft Azure.
- **Servicio:** Azure Virtual Machines (infraestructura como servicio, IaaS), una VM Linux.
- **Dónde está cada parte:** frontend, backend, PostgreSQL, Redis y RabbitMQ están **en la misma VM**, cada uno en su contenedor Docker, orquestados con Docker Compose.

### 2.2. ¿Por qué Azure VM y no Vercel, Render o Railway?

| Opción | Qué ofrece | Por qué no se eligió |
|---|---|---|
| Vercel | Hosting de frontend estático y funciones serverless | Solo cubriría el frontend; no ejecuta una API .NET de larga duración ni RabbitMQ, PostgreSQL o Redis. Habría que repartir el sistema en varios proveedores. |
| Render / Railway | Servicios web y bases de datos administradas | Los planes gratuitos se apagan por inactividad (la primera petición tarda), PostgreSQL gratis caduca y no ofrecen RabbitMQ administrado; el plan de pago requiere tarjeta. |
| **Azure VM (elegida)** | Una máquina Linux completa | Cubierta por el crédito de Azure for Students sin tarjeta, siempre encendida, ejecuta **el mismo `docker-compose.yml` que desarrollo y CI** (paridad de entornos, ADR-14) y aloja los 5 componentes obligatorios (RC12 Redis, RC13 RabbitMQ) en un solo lugar. |

## 3. Componentes desplegados

Todos los componentes corren como contenedores Docker en la VM, con Docker Compose (`docker-compose.yml` del repositorio) más Caddy como proxy de borde.

| Contenedor | Imagen | Puerto interno | Función |
|---|---|---|---|
| `caddy` | `caddy:2` (red del host) | 80, 443 | Proxy inverso de borde: HTTPS (Let's Encrypt), redirección HTTP→HTTPS, compresión gzip |
| `frontend` | Build de `src/frontend/Dockerfile` (Node 22 → Nginx 1.27) | 3000→80 | Sirve la SPA React y reenvía `/api` a la API |
| `api` | Build de `src/backend/Host/Dockerfile` (.NET 8 SDK → ASP.NET 8) | 8080 | Monolito modular ASP.NET Core 8; health check en `/health` |
| `postgres` | `postgres:16` | 5432 | Base de datos principal, volumen persistente `postgres-data` |
| `redis` | `redis:7` | 6379 | Caché de búsquedas y catálogos (TTL 60 s) |
| `rabbitmq` | `rabbitmq:3-management` | 5672 | Cola de eventos (Outbox → notificaciones WhatsApp) |

Servicios externos: **Mercado Pago** (Checkout API, credenciales de prueba) y **WhatsApp Business Cloud API** (número de prueba de Meta, plantilla `pasaje_confirmado`).

## 4. Diagrama de despliegue

```mermaid
flowchart TB
    U["Navegador (pasajero, agente, administradores)"]

    subgraph AZ["Azure — West US 2 — rg-rutaandina"]
        NSG["NSG: solo 22 / 80 / 443"]
        subgraph VM["VM vm-rutaandina (Ubuntu 24.04, B2als_v2)"]
            CADDY["Caddy 2<br/>HTTPS Let's Encrypt :443"]
            subgraph DC["Docker Compose"]
                FE["frontend<br/>Nginx + SPA React :3000"]
                API["api<br/>ASP.NET Core 8 :8080"]
                PG[("postgres:16<br/>volumen postgres-data")]
                RD[("redis:7")]
                MQ[["rabbitmq:3"]]
            end
        end
    end

    MP["Mercado Pago API"]
    WA["WhatsApp Cloud API"]

    U -->|"HTTPS"| NSG --> CADDY
    CADDY -->|"HTTP localhost:3000"| FE
    FE -->|"/api → api:8080"| API
    API --> PG
    API --> RD
    API -->|"AMQP"| MQ
    MQ -->|"consumidor de notificaciones"| API
    API -->|"HTTPS"| MP
    API -->|"HTTPS"| WA
    MP -.->|"webhook HTTPS"| CADDY
```

## 5. Configuración

La configuración se inyecta por variables de entorno desde el archivo `.env` de la VM (nunca se sube al repositorio). Plantilla: `.env.example`.

| Grupo | Variables | Valor en producción |
|---|---|---|
| Base de datos | `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | Contraseña aleatoria generada en la VM (`openssl rand -hex 20`) |
| Mensajería | `RABBITMQ_USER`, `RABBITMQ_PASSWORD` | Contraseña aleatoria generada en la VM |
| Autenticación | `JWT_ISSUER`, `JWT_KEYS_DIRECTORY`, `JWT_SIGNING_PRIVATE_KEY_PATH`, `JWT_SIGNING_PUBLIC_KEY_PATH` | Par RSA 2048 generado en la VM con `scripts/generate-dev-jwt-keys.sh`, montado en solo lectura |
| Seguridad | `LOGIN_ATTEMPT_HMAC_KEY` | Clave aleatoria de 40 caracteres hex |
| Usuarios semilla | `IDENTITY_SEED_SUPER_ADMIN_PASSWORD`, `IDENTITY_SEED_AGENCY_ADMIN_PASSWORD`, `IDENTITY_SEED_AGENT_PASSWORD` | Aleatorias, distintas a las de desarrollo |
| Pagos | `PAYMENTS_PROVIDER`, `MERCADOPAGO_BASE_URL`, `MERCADOPAGO_PUBLIC_KEY`, `MERCADOPAGO_ACCESS_TOKEN`, `MERCADOPAGO_WEBHOOK_SECRET` | `MercadoPago` con credenciales de prueba |
| Notificaciones | `WHATSAPP_PROVIDER`, `WHATSAPP_ACCESS_TOKEN`, `WHATSAPP_PHONE_NUMBER_ID`, `WHATSAPP_BUSINESS_ACCOUNT_ID`, `WHATSAPP_API_VERSION`, `WHATSAPP_TEMPLATE_NAME`, `WHATSAPP_TEMPLATE_LANGUAGE` | `WhatsApp`, token permanente de usuario del sistema, plantilla `pasaje_confirmado` (`es`) |
| Frontend | `FRONTEND_PORT` | `3000` (por defecto) |

Los secretos se escribieron en la VM sin mostrarse en pantalla (`read -rsp` + `sed`), para que no queden en el historial ni en capturas.

## 6. Procedimiento de despliegue

**6.1. Infraestructura (portal de Azure)**
1. Crear la VM: Ubuntu Server 24.04 LTS x64, región permitida por la suscripción, tamaño B2als_v2, sin redundancia, autenticación por clave SSH, puertos 22/80/443.
2. Descargar la clave privada (`vm-rutaandina_key.pem`) y guardarla en `%USERPROFILE%\.ssh\`.
3. En la IP pública → Configuración → etiqueta DNS `rutaandina`. Comprobar: `nslookup rutaandina.westus2.cloudapp.azure.com`.

**6.2. Servidor (por SSH)**
```bash
ssh -i "$env:USERPROFILE\.ssh\vm-rutaandina_key.pem" azureuser@rutaandina.westus2.cloudapp.azure.com

sudo apt-get update && sudo DEBIAN_FRONTEND=noninteractive apt-get -y upgrade
sudo fallocate -l 4G /swapfile && sudo chmod 600 /swapfile && sudo mkswap /swapfile && sudo swapon /swapfile
echo '/swapfile none swap sw 0 0' | sudo tee -a /etc/fstab
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker $USER   # salir y volver a entrar
```

**6.3. Aplicación**
```bash
git clone https://github.com/jos12-prog/transporte-interprovincial-arquitectura.git
cd transporte-interprovincial-arquitectura
cp .env.example .env
sh scripts/generate-dev-jwt-keys.sh
# Contraseñas aleatorias para todos los secretos internos
for k in POSTGRES_PASSWORD RABBITMQ_PASSWORD LOGIN_ATTEMPT_HMAC_KEY \
         IDENTITY_SEED_SUPER_ADMIN_PASSWORD IDENTITY_SEED_AGENCY_ADMIN_PASSWORD IDENTITY_SEED_AGENT_PASSWORD; do
  v=$(openssl rand -hex 20); sed -i "s|^$k=.*|$k=$v|" .env
done
sed -i "s|local-development-only|$(grep ^POSTGRES_PASSWORD= .env | cut -d= -f2)|" .env
sed -i "s|^PAYMENTS_PROVIDER=.*|PAYMENTS_PROVIDER=MercadoPago|" .env
# Credenciales externas sin mostrarlas
for k in MERCADOPAGO_PUBLIC_KEY MERCADOPAGO_ACCESS_TOKEN MERCADOPAGO_WEBHOOK_SECRET; do
  read -rsp "$k: " v; echo; sed -i "s|^$k=.*|$k=$v|" .env
done
docker compose up -d --build
docker compose ps        # los 5 servicios deben quedar (healthy)
```

**6.4. HTTPS con Caddy**
```bash
mkdir -p ~/caddy
cat > ~/caddy/Caddyfile <<'EOF'
rutaandina.westus2.cloudapp.azure.com {
    encode gzip
    reverse_proxy localhost:3000
}
EOF
docker run -d --name caddy --restart unless-stopped --network host \
  -v ~/caddy/Caddyfile:/etc/caddy/Caddyfile -v caddy_data:/data -v caddy_config:/config caddy:2
docker logs caddy | grep "certificate obtained"
```

**6.5. Actualizar a una nueva versión**
```bash
cd ~/transporte-interprovincial-arquitectura
git pull
docker compose up -d --build
```

## 7. Verificación

| Prueba | Resultado esperado |
|---|---|
| `docker compose ps` | api, frontend, postgres, redis y rabbitmq en estado *healthy* |
| `docker logs caddy` | `certificate obtained successfully` para `rutaandina.westus2.cloudapp.azure.com` |
| Abrir la URL pública | Página de inicio con candado HTTPS válido |
| Buscar Ayacucho → San Miguel | Resultados con empresas, horarios, vehículo y asientos libres |
| Registro e inicio de sesión de pasajero | Acceso a selección de asientos |
| Compra con tarjeta de prueba de Mercado Pago | Pago aprobado y pasaje confirmado |
| Notificación | Mensaje WhatsApp `pasaje_confirmado` en el celular del pasajero de prueba |

## 8. Decisiones y limitaciones conocidas

- **Caddy en lugar de Nginx como proxy de borde:** obtiene y renueva el certificado Let's Encrypt automáticamente. Nginx se mantiene dentro del contenedor frontend para servir la SPA y reenviar `/api`.
- **Una sola instancia de API:** el diagrama objetivo contempla varias réplicas detrás del balanceador; en este despliegue corre una (VM de 4 GiB). Escalar es `docker compose up -d --scale api=N` con un balanceador delante.
- **`ASPNETCORE_ENVIRONMENT=Development`:** las migraciones y los usuarios semilla solo se aplican en ese entorno (`Program.cs`). Pendiente: migrador separado para ejecutar en `Production` (lo que también oculta Swagger).
- **Sin `UseForwardedHeaders`:** detrás del proxy, el rate limiting por IP ve la IP del proxy. Pendiente de código.
- **Puertos internos** (5432, 6379, 5672, 15672, 8080) publicados por Compose en la VM pero bloqueados desde internet por el NSG.
- **Dominio propio y CDN:** se agregará un dominio del GitHub Student Pack con Cloudflare (DNS + CDN) apuntando a la misma IP, sin volver a desplegar.
- **CD:** el despliegue de nuevas versiones es manual (`git pull` + `docker compose up -d --build`); el siguiente paso es un workflow de GitHub Actions que lo haga por SSH.
- **Costo:** ~27 USD/mes de VM más disco e IP, cubierto por el crédito de Azure for Students.
