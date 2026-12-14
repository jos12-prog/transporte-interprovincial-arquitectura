# Design

## Context

Ver [proposal.md](proposal.md) para la motivación. La API y frontend ya se publican mediante Docker Compose en una VM Ubuntu 24.04; el API usa tres réplicas detrás del gateway. Caddy se ejecuta fuera de Compose y continúa publicando frontend y gateway por los puertos 3000 y 8080. El `.env` productivo existe solo en la VM. El workflow `CI` se ejecuta en push y pull request; `E2E` se dispara en `main` y no debe bloquear CD.

## Goals / Non-Goals

**Goals:**

- Desplegar únicamente un SHA que haya pasado CI para un push a `main`, o un SHA iniciado manualmente.
- Proteger el acceso remoto, respaldar la base y comprobar el frontend público y todas las réplicas API.
- Revertir el código automáticamente si Compose o la verificación local de salud falla.

**Non-Goals:**

- No modificar CI, E2E, código de aplicación, Caddy, `.env` productivo ni volúmenes.
- No construir/publicar imágenes en GHCR ni instalar un runner permanente en la VM.
- No ofrecer despliegue sin interrupción: Compose puede recrear los servicios durante `up`.
- No revertir automáticamente migraciones PostgreSQL ni probar CD desde pull requests.

## Decisions

### Workflow y SHA fuente

Crear `.github/workflows/cd.yml` con `workflow_run` para el workflow cuyo nombre actual es `CI`, `types: [completed]` y `branches: [main]`, además de `workflow_dispatch`. El evento manual incluye `simulate_health_failure` booleano, default `false`. Un job de preflight falla con un mensaje claro cuando el despacho manual no viene de `refs/heads/main`; el job de despliegue solo corre desde `main` o si `workflow_run.conclusion == 'success'` y `workflow_run.event == 'push'`. El filtro de rama y esa condición evitan desplegar pull requests. El `checkout` usa `workflow_run.head_sha` para el evento encadenado y `github.sha` para el despacho manual.

Se elige `workflow_run` en vez de agregar un job de producción a `ci.yml`: CI conserva sus verificaciones actuales y CD solo recibe el resultado final de CI. E2E corre en paralelo; no se agrega una dependencia entre ambos workflows. `concurrency.group` será `deploy-production` con `cancel-in-progress: false`, de modo que una publicación no cancele otra que ya empezó. El job de despliegue tendrá `timeout-minutes: 30` para permitir el build remoto.

El job declara el environment `production`, URL pública por defecto y permisos `contents: read`. `vars.PUBLIC_URL`, si existe, reemplaza el default `https://rutaandina.westus2.cloudapp.azure.com`.

### SSH sin acción de terceros

Usar solo `actions/checkout@v4` y utilidades `ssh`, `ssh-keygen`/`chmod` del runner. Validar que cada secret `VM_HOST`, `VM_USER`, `VM_SSH_KEY` y `VM_KNOWN_HOSTS` exista; el error menciona el nombre faltante, nunca su valor. Guardar la llave privada en `~/.ssh` con modo 600 y `known_hosts` desde el secret del environment. Conectar con `IdentitiesOnly=yes`, `BatchMode=yes`, archivo de known hosts explícito y `StrictHostKeyChecking=yes`; no usar `ssh-keyscan` dinámicamente ni desactivar la comprobación.

La llave es una credencial Ed25519 dedicada y revocable. No usar `set -x`, `echo` de valores secretos, salida de `.env` ni `docker compose config`. La conexión incluye `ServerAliveInterval=30` y `ServerAliveCountMax=6` porque la compilación en la VM tarda varios minutos. El script remoto no necesita secretos: Compose lee el `.env` que ya existe en la VM.

### Script remoto entregado con el commit

El runner envía `scripts/deploy/deploy-vm.sh` desde el checkout del SHA mediante `ssh ... 'bash -s' -- "<sha>" "<simulate_health_failure>" < scripts/deploy/deploy-vm.sh`. Así no se depende de una copia remota del script. El archivo exige un argumento SHA de 40 caracteres hexadecimales, un segundo argumento `true`/`false` (default `false`), usa `set -euo pipefail` y toma `DEPLOY_PATH` o, por defecto, `~/transporte-interprovincial-arquitectura`.

El script adquiere `flock` en `$HOME/.rutaandina-deploy.lock` para serializar también despachos que lleguen desde distintas ejecuciones de Actions. Antes de respaldar exige checkout sin cambios versionados (`git status --porcelain --untracked-files=no`) y `.env` presente. No imprime las variables del entorno ni lee o muestra el contenido de `.env`.

### Respaldo y retención

Antes de fetch, merge o Compose, crear `~/respaldos` con permisos restrictivos y ejecutar el dump de PostgreSQL mediante `docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB"'`. Escribir a un temporal con `umask 077`; si el comando falla o el archivo queda vacío, borrar el temporal y abortar. Luego asignar modo 600 y renombrar atómicamente a `respaldo-<UTC yyyyMMddTHHmmssZ>.sql`. Después de crear el nuevo respaldo, conservar los siete nombres timestamp más recientes y borrar solo respaldos antiguos con ese patrón.

Se respalda antes de tocar el checkout o contenedores porque la versión nueva podría aplicar migraciones al arrancar. Las migraciones no se revierten en rollback; el dump permite una restauración manual si se requiere recuperar también el esquema o los datos.

### Promoción exacta y despliegue Compose

Guardar `PREV=$(git rev-parse HEAD)`, ejecutar `git fetch origin main` y exigir `git merge-base --is-ancestor "$sha" origin/main` antes de cualquier merge. Si no es ancestro, abortar sin cambiar checkout ni contenedores. Luego ejecutar `git merge --ff-only "$sha"` y validar que `git rev-parse HEAD` sea exactamente el SHA recibido. Si el SHA no está disponible, el merge no es fast-forward o HEAD no coincide, abortar sin ejecutar Compose. Esta comprobación evita que un despacho manual desde una rama adelantada publique código no revisado, y evita desplegar una versión distinta a la verificada si main avanzó durante la cola de CI.

Ejecutar `docker compose up -d --build` y después `docker update --restart unless-stopped` para los contenedores que informa `docker compose ps -q`. El número esperado de API se lee de `API_REPLICAS` en el entorno o `.env`, con default 3; se valida que sea un entero positivo y no se imprime el resto de la configuración.

Durante hasta cinco minutos, sondear `http://127.0.0.1:8080/health` y comprobar estado agregado `healthy`. En paralelo/repetición inspeccionar cada contenedor de API con `docker inspect --format '{{.State.Health.Status}}'`; la verificación pasa solo cuando todos reportan `healthy` y su conteo coincide con `API_REPLICAS`. El script informa el total y emite un marcador no secreto `DEPLOY_HEALTHY_REPLICAS=<n>` para el resumen de Actions.

### Rollback de aplicación

Si `docker compose up`, `docker update` o la verificación de salud falla después de avanzar el checkout, ejecutar `git reset --hard "$PREV"`, volver a ejecutar `docker compose up -d --build` y actualizar políticas restart. Mostrar `docker compose ps` y terminar con código distinto de cero, aunque la recuperación también falle. No ejecutar `docker compose down`, `down -v`, `docker system prune -a` ni borrar volúmenes. Al despliegue exitoso, y solo entonces, ejecutar `docker image prune -f` para limpiar imágenes colgantes e informar marcadores `DEPLOY_SHA` y `DEPLOY_HEALTHY_REPLICAS`.

Si el segundo argumento solicita simulación, el script completa el `up` y `docker update`, salta la espera de salud, ejecuta la misma función de rollback usada por una falla real y termina con código distinto de cero. Tras restaurar, cuenta las réplicas que vuelven a estar saludables e imprime `DEPLOY_RESULT=simulated_rollback`, `DEPLOY_SHA=<sha anterior>` y `DEPLOY_HEALTHY_REPLICAS=<n>`. Este modo solo está disponible en `workflow_dispatch`; el evento `workflow_run` siempre pasa `false`.

### Smoke test y resumen en el runner

Tras el SSH exitoso, el runner intenta hasta diez veces, con seis segundos entre intentos, `GET $PUBLIC_URL/` y `GET /api/v1/trips/search?origin=Ayacucho&destination=Huanta&date=<mañana Lima>`. Calcular mañana con UTC-5 fijo, comprobar HTTP 200 en ambos y validar con `jq` que la búsqueda es un arreglo JSON. No cambiar el estado de la VM si falla el smoke público: el rollback remoto se basa en salud local; el job marca el smoke y el deploy como fallidos para investigación. En una simulación de rollback se omite el smoke para no convertir el job fallido en uno aprobado tras restaurar la versión anterior.

El paso SSH captura su salida, extrae solo los marcadores `DEPLOY_SHA`, `DEPLOY_HEALTHY_REPLICAS` y `DEPLOY_RESULT` y los publica como outputs del step; el log completo nunca se copia al resumen. Un paso con `if: always()` publica en `$GITHUB_STEP_SUMMARY` el SHA, duración, resultado del smoke y conteo saludable reportado por el script. Si hubo simulación informa exactamente `fallo simulado, rollback ejecutado`. No debe incluir claves, hosts de SSH no requeridos por el resumen, `.env` ni datos de conexión.

### Configuración que hará el usuario

1. Crear una llave Ed25519 dedicada para CD y agregar su clave pública a `~/.ssh/authorized_keys` de `azureuser` en la VM.
2. Obtener `VM_KNOWN_HOSTS` con `ssh-keyscan` desde una red confiable, comprobar la huella por un canal confiable y guardarlo como secret del environment `production`.
3. Crear los secrets `VM_HOST`, `VM_USER`, `VM_SSH_KEY` y `VM_KNOWN_HOSTS` en `production`; opcionalmente configurar `vars.PUBLIC_URL`.
4. Ejecutar primero `workflow_dispatch` y revisar respaldo, salud local, smoke público y resumen; después comprobar el despliegue automático tras un push a `main` con CI verde.

No se ejecutan estos pasos durante la creación de la propuesta.

## Risks / Trade-offs

- **[Workflow encadenado con acceso a secrets]** `workflow_run` tiene acceso al environment protegido. → Admitir solo el workflow CI esperado, rama `main`, conclusión exitosa y evento `push`; permisos mínimos, sin checkout de código de PR.
- **[Clave de host desactualizada o falsa]** El SSH se niega a conectar o podría identificar un host equivocado. → Secret `VM_KNOWN_HOSTS` revisado por huella confiable y `StrictHostKeyChecking=yes`.
- **[Interrupción breve durante `docker compose up`]** Los contenedores pueden recrearse y la aplicación no tiene despliegue blue-green. → Aceptar la limitación y confirmar salud antes de declarar éxito.
- **[Rollback de código con migración ya aplicada]** El binario anterior podría no ser compatible con el nuevo esquema. → Respaldo obligatorio anterior a Compose, no revertir migraciones automáticamente y dejar explícito el procedimiento de restauración manual.
- **[CI de un SHA antiguo termina después de otro despliegue]** No debe retrocederse a un commit anterior. → Exigir `HEAD` exacto luego del fast-forward; si el SHA no puede promoverse, abortar.
- **[VM pequeña y build local]** Compilar imágenes consume CPU/RAM y puede alargar la publicación. → Usar build secuencial de Compose si hace falta, timeout de salud de cinco minutos y reportar fallo sin limpiar volúmenes.

## Migration Plan

1. Aplicar la implementación del change y validar el script y workflow localmente; esta propuesta no altera todavía la VM.
2. El usuario configura la llave/authorized_keys y los cuatro secrets más la variable opcional en `production`.
3. Despachar manualmente una primera publicación del commit elegido; comprobar backup, SHA, réplicas y smoke.
4. Tras aprobar el primer despacho, confirmar que un push a `main` con CI verde dispara CD y que PR, CI fallido y E2E no disparan ni bloquean el proceso.
5. Si una versión nueva queda saludable pero requiere reversión funcional, crear y revisar un commit de reversión en `main`, esperar CI verde y desplegarlo. Si el rollback automático de una verificación falla, inspeccionar `docker compose ps`, restaurar la aplicación desde un SHA fast-forward conocido y recuperar la base desde el respaldo únicamente bajo decisión operativa; las migraciones no se revierten solas.

## Open Questions

Sin preguntas pendientes; los nombres de secrets, variable y environment están definidos en el alcance.
