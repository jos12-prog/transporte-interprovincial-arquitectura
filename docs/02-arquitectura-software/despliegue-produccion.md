# Despliegue en producción — Sprint 3

> Documento técnico del despliegue público de RutaAndina. Actualizado el 14/12/2026 con réplicas, CD, dominio propio y CDN.

## 1. URL pública

**https://rutaandina.me** (dominio propio con Cloudflare desde el 14/12/2026)

| Recurso | URL |
|---|---|
| Aplicación web (pasajero) | https://rutaandina.me (`www.rutaandina.me` redirige aquí) |
| API (a través del proxy) | https://rutaandina.me/api/v1/... |
| Dirección de Azure (sigue activa) | https://rutaandina.westus2.cloudapp.azure.com |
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
| Dominio y CDN | `rutaandina.me` (Namecheap, GitHub Student Pack) con DNS y proxy de Cloudflare Free; SSL/TLS en Full (strict) |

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
| `gateway` | `nginx:1.27-alpine` ([`deploy/nginx/gateway.conf`](../../deploy/nginx/gateway.conf)) | 8080 | Balanceador de carga `least_conn` entre las réplicas de la API |
| `api` ×3 | Build de `src/backend/Host/Dockerfile` (.NET 8 SDK → ASP.NET 8) | 8080 (interno) | Monolito modular ASP.NET Core 8 en 3 réplicas (`API_REPLICAS`); health check en `/health` |
| `postgres` | `postgres:16` | 5432 | Base de datos principal, volumen persistente `postgres-data` |
| `redis` | `redis:7` | 6379 | Caché de búsquedas y catálogos (TTL 60 s) |
| `rabbitmq` | `rabbitmq:3-management` | 5672 | Cola de eventos (Outbox → notificaciones WhatsApp) |

Servicios externos: **Cloudflare** (DNS, CDN y proxy), **Anthropic** (modelo Claude Haiku 5.5 del asistente de viaje), **Mercado Pago** (Checkout API, credenciales de prueba) y **WhatsApp Business Cloud API** (número de prueba de Meta, plantilla `pasaje_confirmado`).

## 4. Diagrama de despliegue

```mermaid
flowchart TB
    U["Navegador (pasajero, agente, administradores)"]
    CF["Cloudflare<br/>DNS + CDN + proxy (rutaandina.me)"]

    subgraph AZ["Azure — West US 2 — rg-rutaandina"]
        NSG["NSG: solo 22 / 80 / 443"]
        subgraph VM["VM vm-rutaandina (Ubuntu 24.04, B2als_v2)"]
            CADDY["Caddy 2<br/>HTTPS Let's Encrypt :443"]
            subgraph DC["Docker Compose"]
                FE["frontend<br/>Nginx + SPA React :3000"]
                GW["gateway<br/>Nginx least_conn :8080"]
                API["api ×3<br/>ASP.NET Core 8"]
                PG[("postgres:16<br/>volumen postgres-data")]
                RD[("redis:7")]
                MQ[["rabbitmq:3"]]
            end
        end
    end

    MP["Mercado Pago API"]
    WA["WhatsApp Cloud API"]

    U -->|"HTTPS"| CF -->|"HTTPS (Full strict)"| NSG --> CADDY
    CADDY -->|"HTTP localhost:3000"| FE
    FE -->|"/api → gateway:8080"| GW --> API
    API --> PG
    API --> RD
    API -->|"AMQP"| MQ
    MQ -->|"consumidor de notificaciones"| API
    API -->|"HTTPS"| MP
    API -->|"HTTPS"| WA
    API -->|"HTTPS"| AN["Anthropic API (asistente)"]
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
| Asistente IA | `ASSISTANT_PROVIDER`, `ASSISTANT_MODEL`, `ANTHROPIC_API_KEY` | `Claude`, `claude-haiku-5-5`; la llave solo está en el `.env` de la VM |
| Puertos | `API_PORT`, `FRONTEND_PORT` | `127.0.0.1:8080` y `127.0.0.1:3000` (solo accesibles desde la propia VM) |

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

**6.4.1. Dominio propio y Cloudflare (14/12/2026)**

1. Reclamar `rutaandina.me` en Namecheap desde la oferta del GitHub Student Pack.
2. En Cloudflare (plan Free) agregar el dominio y crear `A rutaandina.me → 20.230.142.171` y `CNAME www → rutaandina.me`, primero en *DNS only* (nube gris).
3. En Namecheap → Nameservers → Custom DNS: `devin.ns.cloudflare.com` y `kayleigh.ns.cloudflare.com`. Comprobar con `nslookup -type=NS rutaandina.me 1.1.1.1`.
4. Actualizar el Caddyfile para el dominio nuevo, con los rangos de IP de Cloudflare como proxies de confianza (así la API recibe la IP real del usuario para el límite de peticiones):

```bash
cat > ~/caddy/Caddyfile <<'CADDY'
{
    servers {
        trusted_proxies static 173.245.48.0/20 103.21.244.0/22 103.22.200.0/22 103.31.4.0/22 141.101.64.0/18 108.162.192.0/18 190.93.240.0/20 188.114.96.0/20 197.234.240.0/22 198.41.128.0/17 162.158.0.0/15 104.16.0.0/13 104.24.0.0/14 172.64.0.0/13 131.0.72.0/22 2400:cb00::/32 2606:4700::/32 2803:f800::/32 2405:b500::/32 2405:8100::/32 2a06:98c0::/29 2c0f:f248::/32
        client_ip_headers CF-Connecting-IP
    }
}

rutaandina.me, rutaandina.westus2.cloudapp.azure.com {
    encode gzip
    reverse_proxy localhost:3000 {
        header_up X-Forwarded-For {client_ip}
    }
}

www.rutaandina.me {
    redir https://rutaandina.me{uri} permanent
}
CADDY
docker exec caddy caddy reload --config /etc/caddy/Caddyfile
```

5. Con los certificados emitidos, en Cloudflare poner SSL/TLS en **Full (strict)** y después activar el proxy (nube naranja) en los dos registros.
6. Verificar con `curl.exe -sI https://rutaandina.me`: `200`, `Server: cloudflare` y `via: 1.1 Caddy`.
7. En GitHub → Settings → Environments → `production`, variable `PUBLIC_URL=https://rutaandina.me` para el smoke test del CD.

**6.5. Actualizar a una nueva versión**

Desde el 13/12/2026 es automático: cada push a `main` con CI verde dispara [`cd.yml`](../../.github/workflows/cd.yml), que despliega por SSH con respaldo de la base, verificación de las 3 réplicas y rollback si algo falla. Detalle en [entrega-final.md](../evidencias/entrega-final.md#4-despliegue-continuo-cd). El procedimiento manual queda como respaldo:

```bash
cd ~/transporte-interprovincial-arquitectura
git pull
docker compose up -d --build
docker update --restart unless-stopped $(docker ps -q)
```

## 7. Verificación

| Prueba | Resultado esperado |
|---|---|
| `docker compose ps` | 3 réplicas de api, gateway, frontend, postgres, redis y rabbitmq en estado *healthy* |
| `docker logs caddy` | `certificate obtained successfully` para `rutaandina.westus2.cloudapp.azure.com` |
| Abrir la URL pública | Página de inicio con candado HTTPS válido |
| `curl.exe -sI https://rutaandina.me` | `200`, `Server: cloudflare`, `via: 1.1 Caddy` |
| Buscar Ayacucho → San Miguel | Resultados con empresas, horarios, vehículo y asientos libres |
| Registro e inicio de sesión de pasajero | Acceso a selección de asientos |
| Compra con tarjeta de prueba de Mercado Pago | Pago aprobado y pasaje confirmado |
| Notificación | Mensaje WhatsApp `pasaje_confirmado` en el celular del pasajero de prueba |

## 8. Decisiones y limitaciones conocidas

- **Caddy en lugar de Nginx como proxy de borde:** obtiene y renueva el certificado Let's Encrypt automáticamente. Nginx se mantiene dentro del contenedor frontend para servir la SPA y reenviar `/api`.
- **Réplicas en una sola VM:** desde el 13/12/2026 corren 3 réplicas de la API detrás del gateway Nginx (1,4 GB de RAM usados de 4 GiB). Reparten la carga y toleran la caída de una réplica, pero no la caída de la VM; para eso harían falta varias VMs.
- **`ASPNETCORE_ENVIRONMENT=Development`:** las migraciones y los usuarios semilla solo se aplican en ese entorno (`Program.cs`). Pendiente: migrador separado para ejecutar en `Production` (lo que también oculta Swagger).
- **IP real del usuario:** la API confía en los encabezados reenviados solo desde la red interna de Compose (`FORWARDED_TRUSTED_NETWORKS`), y Caddy solo desde los rangos de Cloudflare. Así el límite de peticiones por IP ve al usuario y no al proxy.
- **Puertos internos** (5432, 6379, 5672, 15672, 8080) publicados por Compose en la VM pero bloqueados desde internet por el NSG.
- **Dominio propio y CDN:** `rutaandina.me` con Cloudflare desde el 14/12/2026. La dirección de Azure se mantiene porque el webhook de Mercado Pago apunta a ella. El dominio gratuito dura un año (vence el 14/12/2027, sin renovación automática).
- **CD:** automático con GitHub Actions por SSH desde el 13/12/2026.
- **Costo:** ~27 USD/mes de VM más disco e IP, cubierto por el crédito de Azure for Students.
