# continuous-deployment Specification

## Purpose

Automatiza la publicación de RutaAndina en la VM de Azure con un flujo verificable, serializado y recuperable, sin exponer credenciales ni modificar la configuración de Caddy.

## Requirements

### Requirement: Despliegue condicionado al resultado de CI
El sistema SHALL desplegar automáticamente solo el SHA de un `push` a `main` cuyo workflow CI haya concluido exitosamente, y SHALL permitir iniciar manualmente el mismo proceso desde `main` mediante `workflow_dispatch`.

#### Scenario: CI exitoso por push a main
- **WHEN** el workflow CI termina exitosamente para un `push` a `main`
- **THEN** se inicia el despliegue del SHA exacto que verificó ese CI.

#### Scenario: CI fallido o ejecutado por pull request
- **WHEN** el CI falla o termina para un evento distinto de `push` a `main`
- **THEN** no se despliega ningún SHA a producción.

#### Scenario: Despliegue manual
- **WHEN** una persona autorizada inicia `workflow_dispatch` en el workflow de CD
- **THEN** se despliega el SHA del evento manual si cumple la promoción fast-forward exacta.

#### Scenario: Despacho manual desde otra rama
- **WHEN** una persona inicia `workflow_dispatch` desde una rama distinta de `main`
- **THEN** el workflow falla con un mensaje claro y no inicia el despliegue.

### Requirement: Despliegues serializados
El sistema SHALL permitir como máximo un despliegue de producción activo a la vez, tanto en GitHub Actions como en la VM.

#### Scenario: Dos ejecuciones coincidentes
- **WHEN** un despliegue automático y uno manual coinciden en el tiempo
- **THEN** el segundo espera al primero y ambos no ejecutan cambios remotos simultáneamente.

### Requirement: Acceso SSH protegido y secretos aislados
El sistema SHALL obtener los cuatro secretos de acceso del environment `production`, verificar la identidad del host SSH estrictamente y evitar revelar secretos en logs o resúmenes.

#### Scenario: Credenciales válidas
- **WHEN** están configurados VM_HOST, VM_USER, VM_SSH_KEY y VM_KNOWN_HOSTS y la llave del host coincide
- **THEN** el runner ejecuta el script remoto por SSH con `StrictHostKeyChecking=yes` usando la llave dedicada.

#### Scenario: Falta un secreto o no coincide el host
- **WHEN** falta un secreto requerido o falla la verificación de host
- **THEN** el job falla con el nombre del secreto ausente o el error de verificación, sin imprimir valores secretos ni continuar al despliegue.

### Requirement: Respaldo previo obligatorio
El despliegue SHALL crear antes de actualizar el código un respaldo PostgreSQL no vacío, con permisos restringidos, y conservar solo los siete respaldos más recientes.

#### Scenario: Respaldo completado
- **WHEN** la VM tiene `.env` y PostgreSQL permite generar el dump
- **THEN** se guarda un archivo `respaldo-<UTC yyyyMMddTHHmmssZ>.sql` con permisos 600 antes de modificar el checkout o los contenedores.

#### Scenario: Respaldo fallido o vacío
- **WHEN** `pg_dump` falla o el archivo resultante está vacío
- **THEN** el despliegue se aborta antes de actualizar el checkout o recrear servicios.

### Requirement: Promoción exacta y fast-forward
El sistema SHALL desplegar únicamente un SHA que sea ancestro de `origin/main`, pueda promoverse exactamente por fast-forward y SHALL abortar ante cambios versionados locales o una promoción distinta.

#### Scenario: Promoción fast-forward al SHA aprobado
- **WHEN** el checkout remoto está limpio y el SHA aprobado es un avance fast-forward de `main`
- **THEN** el HEAD remoto queda exactamente en ese SHA antes de ejecutar `docker compose up -d --build`.

#### Scenario: Checkout sucio, SHA fuera de main o avance no válido
- **WHEN** existen cambios versionados locales, falta `.env`, el SHA no es ancestro de `origin/main` o no puede promoverse exactamente por fast-forward
- **THEN** el despliegue aborta sin aplicar una versión distinta a la aprobada.

### Requirement: Verificación de salud y rollback de aplicación
El sistema SHALL considerar exitoso el despliegue solo cuando `/health` esté saludable y todas las réplicas API estén saludables en el número indicado por `API_REPLICAS`.

#### Scenario: Réplicas saludables
- **WHEN** Compose termina de iniciar dentro del límite de cinco minutos
- **THEN** `/health` informa estado saludable, todas las réplicas API están saludables, su cantidad coincide con `API_REPLICAS` (default 3) y se informa el conteo.

#### Scenario: Falla la verificación después de actualizar
- **WHEN** `/health`, el estado de una réplica o el conteo esperado no se cumplen en cinco minutos
- **THEN** el script restaura el SHA de aplicación anterior, vuelve a ejecutar Compose y `docker update`, muestra `docker compose ps` y termina con código distinto de cero.

#### Scenario: Simular fallo de salud desde despacho manual
- **WHEN** el despacho manual en `main` usa `simulate_health_failure=true` y Compose ya actualizó servicios y restart policies
- **THEN** el script fuerza la ruta real de rollback sin esperar cinco minutos, restaura el SHA anterior, informa el resultado como `fallo simulado, rollback ejecutado` y el job termina fallido.

#### Scenario: Hay migraciones de base de datos
- **WHEN** la versión nueva aplicó migraciones antes de fallar la verificación
- **THEN** el rollback automático revierte el código, no intenta revertir las migraciones y conserva el respaldo previo para una restauración manual.

### Requirement: Smoke test público posterior al despliegue
El sistema SHALL verificar desde el runner la URL pública del frontend y la búsqueda de viajes antes de informar éxito.

#### Scenario: Frontend y búsqueda disponibles
- **WHEN** el despliegue remoto terminó y el smoke test público obtiene HTTP 200 para `/` y para la búsqueda Ayacucho→Huanta de mañana en hora de Lima
- **THEN** la búsqueda se valida como arreglo JSON y el job reporta el smoke como aprobado.

#### Scenario: Smoke test no se recupera
- **WHEN** cualquiera de las dos comprobaciones no pasa tras hasta diez intentos separados por seis segundos
- **THEN** el job termina fallido y el resultado del smoke queda informado como fallido.

### Requirement: Resumen de despliegue sin secretos
El workflow SHALL extraer el SHA desplegado y el marcador de réplicas saludables de la salida del script y publicar un resumen de ejecución con SHA, duración, resultado del smoke y cantidad de réplicas sin incluir logs completos ni credenciales.

#### Scenario: Registrar resultado del despliegue
- **WHEN** termina una ejecución de CD, incluso si falla el smoke test
- **THEN** `$GITHUB_STEP_SUMMARY` informa SHA, duración, resultado del smoke y réplicas reportadas por el script remoto, sin valores de secretos.

#### Scenario: Registrar un rollback simulado
- **WHEN** el despacho manual termina el rollback solicitado por simulación de fallo
- **THEN** el resumen dice claramente `fallo simulado, rollback ejecutado`, incluye el SHA y réplicas saludables después del rollback y no vuelca la salida completa del SSH.
