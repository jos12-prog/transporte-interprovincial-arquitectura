#!/usr/bin/env bash
set -euo pipefail

DEPLOY_SHA="${1:-}"
SIMULATE_HEALTH_FAILURE="${2:-false}"
DEPLOY_PATH="${DEPLOY_PATH:-$HOME/transporte-interprovincial-arquitectura}"

if [[ ! "$DEPLOY_SHA" =~ ^[0-9a-fA-F]{40}$ ]]; then
    printf '%s\n' 'ERROR: se requiere un SHA de commit de 40 caracteres hexadecimales.' >&2
    exit 2
fi

case "$SIMULATE_HEALTH_FAILURE" in
    true|false) ;;
    *)
        printf '%s\n' 'ERROR: el segundo argumento debe ser true o false.' >&2
        exit 2
        ;;
esac

LOCK_PATH="$HOME/.rutaandina-deploy.lock"
exec 9>"$LOCK_PATH"
flock -x 9

cd "$DEPLOY_PATH"

if [[ "$(git branch --show-current)" != "main" ]]; then
    printf '%s\n' 'ERROR: DEPLOY_PATH debe tener checkout de main.' >&2
    exit 1
fi

if [[ -n "$(git status --porcelain --untracked-files=no)" ]]; then
    printf '%s\n' 'ERROR: el checkout tiene cambios en archivos versionados; no se modificó el despliegue.' >&2
    exit 1
fi

if [[ ! -f .env ]]; then
    printf '%s\n' 'ERROR: falta .env en DEPLOY_PATH; no se modificó el despliegue.' >&2
    exit 1
fi

PREV="$(git rev-parse HEAD)"

git fetch origin main
if ! git merge-base --is-ancestor "$DEPLOY_SHA" origin/main; then
    printf '%s\n' 'ERROR: el SHA solicitado no es ancestro de origin/main; no se modificaron checkout, respaldo ni contenedores.' >&2
    exit 1
fi

BACKUP_DIR="$HOME/respaldos"
TIMESTAMP="$(date -u '+%Y%m%dT%H%M%SZ')"
BACKUP_PATH="$BACKUP_DIR/respaldo-$TIMESTAMP.sql"
BACKUP_TEMP="$BACKUP_PATH.tmp.$$"

mkdir -p "$BACKUP_DIR"
chmod 700 "$BACKUP_DIR"
umask 077
# </dev/null es obligatorio: el script llega por stdin (ssh ... 'bash -s' < deploy-vm.sh) y
# `docker compose exec -T` reenviaría el resto del script al contenedor, cortando su ejecución.
if ! docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB"' </dev/null >"$BACKUP_TEMP"; then
    rm -f -- "$BACKUP_TEMP"
    printf '%s\n' 'ERROR: falló el respaldo PostgreSQL; se abortó antes de actualizar el checkout.' >&2
    exit 1
fi

if [[ ! -s "$BACKUP_TEMP" ]]; then
    rm -f -- "$BACKUP_TEMP"
    printf '%s\n' 'ERROR: el respaldo PostgreSQL quedó vacío; se abortó antes de actualizar el checkout.' >&2
    exit 1
fi

chmod 600 "$BACKUP_TEMP"
mv -- "$BACKUP_TEMP" "$BACKUP_PATH"

mapfile -t OLD_BACKUPS < <(
    find "$BACKUP_DIR" -maxdepth 1 -type f -name 'respaldo-*.sql' -printf '%f\n' |
        sort -r |
        tail -n +8
)
for backup_name in "${OLD_BACKUPS[@]}"; do
    rm -f -- "$BACKUP_DIR/$backup_name"
done

if ! git merge --ff-only "$DEPLOY_SHA"; then
    printf '%s\n' 'ERROR: no se pudo avanzar exactamente por fast-forward; no se ejecutó Compose.' >&2
    exit 1
fi

if [[ "$(git rev-parse HEAD)" != "$DEPLOY_SHA" ]]; then
    printf '%s\n' 'ERROR: HEAD no coincide con el SHA solicitado; no se ejecutó Compose.' >&2
    exit 1
fi

EXPECTED_API_REPLICAS="${API_REPLICAS:-}"
if [[ -z "$EXPECTED_API_REPLICAS" ]]; then
    EXPECTED_API_REPLICAS="$(awk -F= '$1 == "API_REPLICAS" { value=$2; gsub(/\r/, "", value); gsub(/^[ \t"]+|[ \t"]+$/, "", value); sub(/[ \t]+#.*/, "", value); print value; exit }' .env)"
fi
EXPECTED_API_REPLICAS="${EXPECTED_API_REPLICAS:-3}"
if [[ ! "$EXPECTED_API_REPLICAS" =~ ^[1-9][0-9]*$ ]]; then
    printf '%s\n' 'ERROR: API_REPLICAS debe ser un entero positivo.' >&2
    exit 1
fi

count_api_replicas() {
    local -a api_ids=()
    local healthy_count=0
    local container_id
    local health_status

    mapfile -t api_ids < <(docker compose ps --all -q api)
    for container_id in "${api_ids[@]}"; do
        health_status="$(docker inspect --format '{{.State.Health.Status}}' "$container_id" 2>/dev/null || true)"
        if [[ "$health_status" == "healthy" ]]; then
            healthy_count=$((healthy_count + 1))
        fi
    done

    printf '%s %s\n' "${#api_ids[@]}" "$healthy_count"
}

health_endpoint_is_ready() {
    local health_response
    health_response="$(curl -fsS --max-time 5 http://127.0.0.1:8080/health 2>/dev/null)" || return 1
    grep -Eq '"status"[[:space:]]*:[[:space:]]*"healthy"' <<<"$health_response"
}

update_restart_policy() {
    local -a container_ids=()
    mapfile -t container_ids < <(docker compose ps -q)
    [[ "${#container_ids[@]}" -gt 0 ]] || return 1
    docker update --restart unless-stopped "${container_ids[@]}" >/dev/null
}

wait_for_healthy_deployment() {
    local attempt
    local api_total
    local api_healthy

    for attempt in {1..50}; do
        read -r api_total api_healthy < <(count_api_replicas)
        if health_endpoint_is_ready &&
            [[ "$api_total" == "$EXPECTED_API_REPLICAS" ]] &&
            [[ "$api_healthy" == "$EXPECTED_API_REPLICAS" ]]; then
            printf '%s\n' "$api_healthy"
            return 0
        fi
        sleep 6
    done

    return 1
}

rollback_deployment() {
    local result="$1"
    local attempt
    local api_total_after_rollback
    local healthy_after_rollback=0

    printf 'Deployment verification failed (%s); restoring previous application SHA.\n' "$result" >&2
    set +e
    git reset --hard "$PREV"
    docker compose up -d --build
    update_restart_policy
    docker compose ps

    for attempt in {1..50}; do
        read -r api_total_after_rollback healthy_after_rollback < <(count_api_replicas)
        if health_endpoint_is_ready &&
            [[ "$api_total_after_rollback" == "$EXPECTED_API_REPLICAS" ]] &&
            [[ "$healthy_after_rollback" == "$EXPECTED_API_REPLICAS" ]]; then
            break
        fi
        sleep 6
    done

    printf 'DEPLOY_RESULT=%s\n' "$result"
    printf 'DEPLOY_SHA=%s\n' "$PREV"
    printf 'DEPLOY_HEALTHY_REPLICAS=%s\n' "$healthy_after_rollback"
    printf 'DEPLOY_REQUESTED_SHA=%s\n' "$DEPLOY_SHA"
    exit 1
}

if ! docker compose up -d --build; then
    rollback_deployment 'deployment_failed'
fi

if ! update_restart_policy; then
    rollback_deployment 'restart_policy_failed'
fi

if [[ "$SIMULATE_HEALTH_FAILURE" == 'true' ]]; then
    rollback_deployment 'simulated_rollback'
fi

if ! HEALTHY_REPLICAS="$(wait_for_healthy_deployment)"; then
    rollback_deployment 'health_check_failed'
fi

docker image prune -f
printf 'DEPLOY_RESULT=deployed\n'
printf 'DEPLOY_SHA=%s\n' "$DEPLOY_SHA"
printf 'DEPLOY_HEALTHY_REPLICAS=%s\n' "$HEALTHY_REPLICAS"
