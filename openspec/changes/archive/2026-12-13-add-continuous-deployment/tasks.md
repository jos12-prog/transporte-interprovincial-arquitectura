# Tasks

## 1. Script remoto de despliegue

- [x] 1.1 Crear `scripts/deploy/deploy-vm.sh` con validación de SHA, lock `flock` en `$HOME/.rutaandina-deploy.lock`, comprobación de checkout versionado limpio y `.env`; generar el respaldo PostgreSQL atómico con modo 600, abortar si falla o queda vacío y retener solo siete. Verificar `bash -n` y `shellcheck` si está instalado.
- [x] 1.2 Agregar `git fetch origin main`, exigir `git merge-base --is-ancestor "$sha" origin/main` antes del merge, luego `git merge --ff-only` y HEAD exactamente igual al SHA; correr Compose y establecer `restart unless-stopped` sin leer ni imprimir `.env`. Verificar sintaxis con `bash -n` y que SHA no ancestro aborta antes de cambiar checkout o contenedores.
- [x] 1.3 Implementar comprobación de `/health` y de cada réplica API hasta cinco minutos; ante fallo, restaurar `PREV`, levantar Compose y actualizar restart, mostrar `docker compose ps` y salir distinto de cero. Agregar segundo argumento booleano para simular fallo después de `up`/`docker update`, ejecutar rollback real inmediatamente e informar réplicas posteriores. Solo tras éxito normal, ejecutar `docker image prune -f`. Verificar `bash -n`, `shellcheck` si existe y ausencia de `compose down`, borrado de volúmenes o `system prune -a`.

## 2. Workflow de Continuous Deployment

- [x] 2.1 Crear `.github/workflows/cd.yml` con `workflow_run` de CI en `main` y `workflow_dispatch`; condicionar automático a CI exitoso y evento `push`, checkout del SHA correspondiente; incluir preflight que falle claramente si el dispatch no viene de `refs/heads/main`, input booleano `simulate_health_failure` default false, `timeout-minutes: 30`, permisos mínimos, environment `production`, URL y concurrencia sin cancelación. Validar YAML y condiciones.
- [x] 2.2 Validar los cuatro secrets de `production` sin mostrar sus valores; crear archivos SSH con modo 600 y `known_hosts` dedicado, ejecutar SSH con `StrictHostKeyChecking=yes`, `ServerAliveInterval=30`, `ServerAliveCountMax=6`, sin acciones SSH de terceros; pasar SHA y simulación como argumentos. Revisar que comandos no impriman secretos.
- [x] 2.3 Enviar por SSH el `scripts/deploy/deploy-vm.sh` del checkout del SHA mediante `bash -s -- <sha> <simulate_health_failure>`; implementar smoke público con hasta 10 intentos separados por 6 s para `/` y la búsqueda Ayacucho–Huanta de mañana en Lima, validando un arreglo JSON. Extraer SHA, `DEPLOY_HEALTHY_REPLICAS` y resultado de la salida del script para el resumen, nunca volcar el log completo allí; en simulación mostrar "fallo simulado, rollback ejecutado" y dejar el job rojo. Validar YAML y revisar reintentos/resumen.

## 3. Revisión del flujo completo

- [x] 3.1 Revisar la interacción de CD con Compose, los puertos públicos y `/health`; confirmar que Caddy permanece fuera del alcance y que `ci.yml` y `e2e.yml` no requieren cambios. Verificar que el workflow solo usa `actions/*` oficiales y que ninguna ruta o paso muestra `.env`, `docker compose config` ni secretos.
- [x] 3.2 Ejecutar `openspec validate add-continuous-deployment --strict`, validar el workflow YAML y volver a validar `bash -n`/`shellcheck` del script remoto; dejar cualquier verificación de VM para el grupo 4.

## 4. Verificación de despliegue por el usuario

- [x] 4.1 El usuario crea la llave Ed25519 dedicada, instala la clave pública en `authorized_keys`, verifica la huella de `ssh-keyscan` y configura `VM_HOST`, `VM_USER`, `VM_SSH_KEY`, `VM_KNOWN_HOSTS` y opcionalmente `vars.PUBLIC_URL` en `production`; ejecutar `workflow_dispatch` desde `main` con simulación desactivada y confirmar backup, SHA, salud local, réplica esperada y smoke público.
- [x] 4.2 El usuario confirma que un push a `main` con CI verde dispara CD con el mismo SHA, que CI fallido o pull request no despliegan y que E2E continúa en paralelo sin bloquear. Registrar el resultado real del workflow.
- [x] 4.3 El usuario despacha desde `main` con `simulate_health_failure=true` y confirma que el job falla con "fallo simulado, rollback ejecutado", vuelve al SHA anterior, las réplicas quedan saludables y el respaldo se conserva; confirmar que no se eliminan volúmenes ni se revierten migraciones automáticamente.

## 5. Cierre

- [x] 5.1 Con las verificaciones del usuario aprobadas, ejecutar `openspec validate --all --strict` y confirmar el resumen de CI/CD y las evidencias operativas disponibles; no marcar sin los resultados reales de 4.1–4.3.
