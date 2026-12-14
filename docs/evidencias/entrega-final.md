# Evidencias de la entrega final

Este documento reúne lo que se agregó después del Sprint 3 para cerrar la rúbrica final: asistente de viaje con IA, pruebas E2E en navegador, réplicas de la API con balanceador, despliegue continuo y dominio propio con CDN. Las cifras son de ejecuciones reales del **13 y 14 de diciembre de 2026**. Solo se guardan capturas de lo que no se ve en la demostración en vivo; están en [`capturas/`](capturas/) con el prefijo `final-`.

URL pública: **https://rutaandina.me**

## Resumen

| Tema | Criterio de la rúbrica | Resultado | Change OpenSpec |
|---|---|---|---|
| Asistente de viaje con IA | 1, 7 | Consulta en lenguaje natural ("pasado mañana antes del almuerzo") convertida en una búsqueda real. Desplegado con Claude Haiku 5.5 | [add-travel-assistant](../../openspec/changes/archive/2026-12-13-add-travel-assistant/) |
| Pruebas E2E en navegador | 6 | Playwright **12/12** en local y workflow E2E en verde | [add-e2e-tests](../../openspec/changes/archive/2026-12-13-add-e2e-tests/) |
| Réplicas + balanceador + k6 | 8, 13 | 3 réplicas: **2.479 req/s** y p95 **140 ms**, frente a 238 req/s y 1.282 ms con 1 réplica; 0 % de errores | [add-api-replicas](../../openspec/changes/archive/2026-12-13-add-api-replicas/) |
| Despliegue continuo (CD) | 12 | Cada push a `main` con CI verde se despliega solo en la VM, con respaldo, verificación de salud y rollback | [add-continuous-deployment](../../openspec/changes/archive/2026-12-13-add-continuous-deployment/) |
| Escalabilidad de BD | 9 | Con 141.400 viajes y 1,77 millones de asientos, los índices bajan la búsqueda de 19,61 a 0,36 ms y el conteo de asientos de 79,67 a 0,037 ms. Ver [escalabilidad-bd.md](escalabilidad-bd.md) | Script `scripts/db/volumen-explain.sql` |
| Dominio propio + CDN | 10 | `rutaandina.me` con DNS y proxy de Cloudflare, HTTPS de extremo a extremo (Full strict) | Configuración de infraestructura (sin cambio de código) |

Estado de las pruebas en `main` al cierre: Unit **343**, Architecture **2/2**, Integration **54/54**, Jest frontend **325** (cobertura de líneas 89,3 %), E2E **12/12**, `openspec validate --all --strict` **13/13** specs. CI, E2E y CD en verde.

## 1. Asistente de viaje con IA

El pasajero escribe lo que necesita en lenguaje natural y el asistente lo convierte en una búsqueda real del sistema (origen, destino, fecha y franja horaria). Si falta un dato, pregunta solo ese dato. Las preguntas frecuentes (equipaje, mascotas, reembolsos) se responden con textos fijos, no con texto generado.

| Aspecto | Decisión |
|---|---|
| Endpoint | `POST /api/v1/assistant/trip-query`, anónimo |
| Proveedor | `ASSISTANT_PROVIDER=Claude` en producción, `Fake` en desarrollo, CI y E2E |
| Modelo | `claude-haiku-5-5` en la VM (más barato); `claude-opus-5-5` por defecto en el código |
| Salida | JSON estructurado validado con esquema; nunca se muestra texto libre del modelo como resultado |
| Protección | Límite de 10 consultas por minuto por IP; la llave de la API solo existe en el `.env` de la VM |
| Prueba manual en producción | "pasado mañana antes del almuerzo" → búsqueda del 15/12 con salidas hasta las 12:00 |

El asistente se muestra en vivo durante la demostración.

## 2. Pruebas End to End en navegador (Playwright)

La suite `tests/e2e` usa Playwright 1.66 con Chromium contra el frontend de Docker Compose. Pagos y asistente usan proveedores Fake, así que no necesita credenciales externas.

| Archivo | Flujo probado |
|---|---|
| `compra-pasajero.spec.ts` | Compra de dos pasajes con registro, regreso al mapa de asientos, pago aprobado y descarga de pasajes |
| `pago-rechazado.spec.ts` | Pago rechazado con mensaje en español y reintento del pago |
| `validaciones.spec.ts` | Validación de DNI y celular sin enviar datos inválidos |
| `asistente.spec.ts` | Consulta de viajes, ciudad no admitida y preguntas frecuentes; el asistente se oculta en el pago |
| `ventanilla-agente.spec.ts` | El agente vende un asiento disponible y ve la confirmación |
| `acceso.spec.ts` | Redirección sin sesión y bloqueo de rutas de personal para un pasajero |
| `unit/*.spec.ts` | Pruebas de los helpers de la suite (fechas de Lima, variables de entorno, datos del pasajero) |

- Resultado: **12/12** (6 flujos en navegador y 6 pruebas de los helpers) en local con 3 réplicas de la API.
- Workflow [`e2e.yml`](../../.github/workflows/e2e.yml): corre en cada push a `main` y a pedido; en verde.
- Demostración en vivo: `npm run demo` dentro de `tests/e2e` abre el navegador y ejecuta la compra paso a paso.

Captura: [final-03 — CI, E2E y CD en verde en GitHub Actions](capturas/final-03-actions-ci-e2e-cd.png).

## 3. Escalabilidad horizontal: réplicas, balanceador y k6

**Diseño.** La API corre en 3 réplicas (`API_REPLICAS`) detrás de un gateway Nginx 1.27 ([`deploy/nginx/gateway.conf`](../../deploy/nginx/gateway.conf)) con balanceo `least_conn` y resolución dinámica de las réplicas. Para que las réplicas no tengan estado propio:

- El límite de peticiones por IP se guarda en Redis (RedisRateLimiting.AspNetCore), compartido por todas las réplicas.
- La caché de búsquedas está en Redis; cada réplica solo guarda 2 s la "generación" de la caché.
- Las migraciones usan un bloqueo consultivo de PostgreSQL, así que solo una réplica migra al arrancar.
- Pool de 40 conexiones por réplica y `max_connections=200` en PostgreSQL.
- Con `EXPOSE_INSTANCE_ID` la respuesta trae la cabecera `X-Instance`, que muestra qué réplica atendió.

**Prueba.** [`scripts/scaling-benchmark.ps1`](../../scripts/scaling-benchmark.ps1) ejecuta [`tests/performance/replicas-search.js`](../../tests/performance/replicas-search.js) (200 usuarios virtuales constantes durante 60 s contra la búsqueda) primero con 1 réplica y luego con 3. Cada réplica se limita a **1 CPU** con [`deploy/benchmark/api-cpu-limit.yml`](../../deploy/benchmark/api-cpu-limit.yml) para simular máquinas separadas. Sin ese límite, las réplicas compartían los 16 núcleos de la laptop y la comparación no tenía sentido (1 réplica daba más que 3).

| Métrica (200 VUs, 60 s) | 1 réplica | 3 réplicas | Diferencia |
|---|---:|---:|---:|
| Solicitudes por segundo | 237,71 | **2.479,47** | 10,4× más |
| Solicitudes totales | 14.346 | 148.914 | |
| p95 | 1.281,95 ms | **140,11 ms** | 9,1× más rápido |
| Mediana | 1.000,09 ms | 80,03 ms | |
| Errores HTTP | 0 % | 0 % | |
| Checks | 43.038/43.038 | 446.742/446.742 | |

Reparto entre réplicas con 3 instancias: 50.900, 50.134 y 47.880 solicitudes (33,7 %, 33,7 % y 32,2 %).

La mejora es mayor que 3× porque con 1 CPU una sola réplica se satura: las peticiones hacen cola y la latencia sube a más de 1 s, lo que a su vez baja el número de solicitudes que cada usuario virtual completa. Con 3 réplicas la cola desaparece.

**En producción** (VM de 2 vCPU y 4 GiB): 3 réplicas y el gateway en estado *healthy*, 1,4 GB de RAM usados. La cabecera `X-Instance` va cambiando entre réplicas en `https://rutaandina.me`.

Capturas: [final-01 — benchmark k6, 1 frente a 3 réplicas](capturas/final-01-benchmark-replicas.png) y [final-02 — `X-Instance` rotando entre las 3 réplicas en producción](capturas/final-02-x-instance.png).

## 4. Despliegue continuo (CD)

[`cd.yml`](../../.github/workflows/cd.yml) se dispara cuando el CI termina en verde en `main`, o a mano desde `main`. Se conecta a la VM por SSH con una llave dedicada y ejecuta [`scripts/deploy/deploy-vm.sh`](../../scripts/deploy/deploy-vm.sh):

1. Toma un candado (`flock`) para que no corran dos despliegues a la vez.
2. Respalda la base con `pg_dump` en `~/respaldos` (guarda los 7 últimos).
3. Verifica que el commit pertenezca a `main` y avanza con `merge --ff-only`.
4. Reconstruye con `docker compose up -d --build`.
5. Espera a que la API responda `/health` y que las 3 réplicas estén sanas.
6. Si algo falla, vuelve al commit anterior y reconstruye (rollback).
7. Desde GitHub, prueba la URL pública (página de inicio y búsqueda de mañana) y publica un resumen.

Los datos de acceso (`VM_HOST`, `VM_USER`, `VM_SSH_KEY`, `VM_KNOWN_HOSTS`) están como secretos del entorno `production` de GitHub. La URL pública es la variable `PUBLIC_URL`.

| Ejecución | Qué demuestra | Resultado |
|---|---|---|
| CD #1 (automático tras el CI) | Despliegue completo | ✅ 3 réplicas sanas, smoke público correcto |
| CD #2 (manual, `simulate_health_failure`) | Rollback ante un fallo de salud | ❌ esperado: "fallo simulado, rollback ejecutado"; la app siguió en línea con 3 réplicas |
| CD #3 (automático) | Despliegue tras el archivo del change | ✅ |
| CD #4 (manual, 14/12) | Despliegue verificado contra el dominio propio | ✅ 3 réplicas, smoke `true` en `https://rutaandina.me`, 20 s en total |

Capturas: [final-04 — CD #2 con rollback](capturas/final-04-cd-rollback.png) y [final-05 — CD #4 contra `https://rutaandina.me`](capturas/final-05-cd-dominio.png).

## 5. Dominio propio y CDN (Cloudflare)

| Elemento | Valor |
|---|---|
| Dominio | `rutaandina.me`, gratis por un año con Namecheap (GitHub Student Developer Pack) |
| DNS | Cloudflare Free; nameservers `devin.ns.cloudflare.com` y `kayleigh.ns.cloudflare.com` |
| Registros | `A rutaandina.me → 20.230.142.171` y `CNAME www → rutaandina.me`, ambos con proxy (nube naranja) |
| CDN | Red de Cloudflare: caché de archivos estáticos, compresión, HTTP/3 y protección DDoS |
| Cifrado | SSL/TLS **Full (strict)**: HTTPS del navegador a Cloudflare y de Cloudflare a la VM, con el certificado Let's Encrypt de Caddy validado |
| `www` | Redirección permanente (301) a `https://rutaandina.me` |
| IP real del usuario | Caddy solo confía en los rangos de IP de Cloudflare y toma la IP del usuario de `CF-Connecting-IP`, así el límite de peticiones por IP sigue funcionando |

La dirección de Azure (`rutaandina.westus2.cloudapp.azure.com`) sigue activa porque el webhook de Mercado Pago apunta a ella.

Verificación desde la laptop de desarrollo (14/12/2026):

```text
> nslookup -type=NS rutaandina.me 1.1.1.1
rutaandina.me   nameserver = devin.ns.cloudflare.com
rutaandina.me   nameserver = kayleigh.ns.cloudflare.com

> curl.exe -sI https://rutaandina.me
HTTP/1.1 200 OK
Server: cloudflare
via: 1.1 Caddy
cf-cache-status: DYNAMIC
CF-RAY: a69b8764ad431eb0-EZE
```

`Server: cloudflare` y `CF-RAY` muestran que la respuesta pasó por el nodo de Cloudflare en Buenos Aires (EZE); `via: 1.1 Caddy` muestra que llegó al servidor de origen. La página HTML se marca `DYNAMIC` (no se guarda en caché, para que cada despliegue se vea al instante). Los archivos estáticos (JS, CSS e imágenes) sí los guarda Cloudflare en caché por defecto.

Capturas: [final-06 — SSL/TLS en Full (strict)](capturas/final-06-cloudflare-ssl.png) y [final-07 — registros DNS con proxy de Cloudflare](capturas/final-07-cloudflare-dns.png).
