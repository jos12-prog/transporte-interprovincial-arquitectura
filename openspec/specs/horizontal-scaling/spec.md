# horizontal-scaling Specification

## Purpose

Permitir que RutaAndina ejecute varias instancias de API detrás de un balanceador sin alterar los contratos funcionales ni multiplicar límites por IP, con inicialización segura y evidencia reproducible de escalabilidad.

## Requirements

### Requirement: API balanceada y escalable horizontalmente
La plataforma SHALL permitir ejecutar una o varias réplicas de la API detrás del gateway Nginx y enrutar las llamadas del frontend por ese gateway, manteniendo los contratos existentes disponibles.

#### Scenario: Ejecutar una o varias réplicas
- **WHEN** el despliegue configura una o varias réplicas saludables de API
- **THEN** el gateway distribuye las solicitudes entre las instancias disponibles y el frontend continúa usando las rutas `/api` existentes a través del gateway.

#### Scenario: Una réplica deja de responder
- **WHEN** una instancia falla o deja de estar saludable mientras hay otras disponibles
- **THEN** el gateway puede atender solicitudes con las instancias saludables sin cambiar los contratos de la API.

### Requirement: Límites por IP compartidos entre réplicas
Las políticas `login-by-ip`, `mercadopago-webhook` y `assistant-by-ip` SHALL compartir sus ventanas y contadores entre las réplicas mediante Redis, conservando los límites actuales y el contrato 429.

#### Scenario: Aplicar un límite único entre instancias
- **WHEN** las solicitudes de una IP llegan a diferentes réplicas durante la misma ventana
- **THEN** se aplican en conjunto los límites de 20 solicitudes/minuto para login, 30/minuto para webhook y 10/minuto para asistente, y el exceso recibe HTTP 429 `application/problem+json`, título en español y `Retry-After`.

#### Scenario: Redis no está disponible para limitar
- **WHEN** Redis no permite consultar o actualizar el contador compartido de cualquiera de las tres políticas
- **THEN** la solicitud protegida recibe HTTP 503 temporal y el sistema no reemplaza el contador distribuido por uno local ni expone detalles internos.

### Requirement: Cabeceras de proxy confiables para políticas por IP
La API SHALL derivar la IP del cliente de cabeceras reenviadas solo desde proxies o redes configurados como confiables y aplicar ese procesamiento antes de las políticas por IP.

#### Scenario: IP real reenviada por proxies confiables
- **WHEN** la solicitud llega por los proxies configurados como confiables con `X-Forwarded-For` y `X-Forwarded-Proto`
- **THEN** la API procesa los saltos permitidos y aplica los límites compartidos a la IP del cliente reenviada.

#### Scenario: Cabecera falsificada por origen no confiable
- **WHEN** la solicitud proviene de una IP que no está en las redes confiables y envía `X-Forwarded-For` falsificado
- **THEN** la API ignora la cabecera y aplica el límite a la IP de conexión observada.

### Requirement: Migración y seed de Development seguros con varias réplicas
Cuando varias instancias de Development inician contra la misma base, SHALL ejecutarse migraciones y seed bajo un bloqueo advisory compartido, liberado incluso si la operación falla.

#### Scenario: Arranque simultáneo de réplicas
- **WHEN** varias réplicas inician simultáneamente contra una base sin actualizar
- **THEN** solo una ejecuta migraciones y seed a la vez, las demás esperan el mismo bloqueo y todas pueden iniciar sin aplicar migraciones o duplicar seed en competencia.

#### Scenario: Falla la migración o el seed
- **WHEN** una migración o el seed falla mientras la réplica mantiene el bloqueo
- **THEN** el bloqueo PostgreSQL se libera y otra instancia puede intentar la inicialización.

### Requirement: Conexiones de PostgreSQL acotadas por réplica
El despliegue SHALL limitar el pool de conexiones de cada réplica de API y dimensionar PostgreSQL para soportar la cantidad configurada sin exceder el límite previsto.

#### Scenario: Ejecutar el perfil de tres réplicas
- **WHEN** Compose inicia tres APIs con el tamaño de pool predeterminado de 40 conexiones por réplica
- **THEN** el máximo combinado de conexiones de API queda acotado a 120 y PostgreSQL se configura con `max_connections=200` para admitirlas junto con conexiones operativas.

### Requirement: Identificación opcional de instancia
La API SHALL incluir `X-Instance` con el nombre de máquina de la instancia solo cuando `EXPOSE_INSTANCE_ID` está habilitado.

#### Scenario: Identificación habilitada
- **WHEN** `EXPOSE_INSTANCE_ID=true` y una respuesta se genera en una réplica
- **THEN** la respuesta incluye `X-Instance` con la identificación de esa instancia.

#### Scenario: Identificación deshabilitada
- **WHEN** `EXPOSE_INSTANCE_ID` no está habilitado
- **THEN** las respuestas no incluyen `X-Instance`.

### Requirement: Evidencia reproducible de escalabilidad de búsqueda
El proyecto SHALL permitir comparar la búsqueda pública con una y tres réplicas bajo la misma carga, registrar qué instancias atendieron solicitudes y guardar resultados en una ruta ignorada por Git.

#### Scenario: Comparar una y tres réplicas
- **WHEN** se ejecuta el benchmark con una y luego tres réplicas para la búsqueda de Ayacucho a Huanta de mañana en hora de Lima
- **THEN** k6 mide 200 VUs durante 60 segundos, registra solicitudes por `X-Instance` y cada resumen compara tasa de solicitudes, p95, errores y distribución por réplica; los umbrales son p95 ≤ 2000 ms, menos de 1 % de errores y más de 99 % de checks exitosos.

#### Scenario: Umbrales no satisfechos
- **WHEN** cualquiera de los umbrales de la prueba k6 no se cumple
- **THEN** la ejecución reporta la falla y conserva el resumen de esa configuración sin borrar ni recrear volúmenes de datos.
