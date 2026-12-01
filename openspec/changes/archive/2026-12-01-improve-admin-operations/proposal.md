# Proposal

## Why

Las pantallas operativas de agencia y plataforma presentan formularios largos, fechas y estados inconsistentes y flujos manuales para programar viajes repetidos. El dashboard de agencia tampoco ofrece una vista operativa consolidada; este cambio alinea la experiencia de personal y agrega consultas/acciones que reducen trabajo repetitivo sin relajar el aislamiento por empresa y agencia.

La propuesta cubre HU23–HU26 y RF30–RF33 (catálogo y programación de agencia), HU28–HU29 y RF35–RF36 (supervisión operativa), HU31–HU34 y RF37–RF40 (gestión de plataforma), además de las historias HU36/RF42 para indicadores. Se relaciona con EQ-01 (consultas), EQ-03 (aislamiento), DA04–DA06 y DA11, RC09, RC12 y RC15, y ADR-01, ADR-02, ADR-04–ADR-06, ADR-07, ADR-09 y ADR-14. Las alertas existentes de demanda conservan el umbral vigente de RF49; esta propuesta no crea reglas de alertas predictivas.

## What Changes

- Unifica paneles laterales, campos, acciones, estados, mensajes y formatos locales de fecha y moneda en la experiencia del personal; incorpora `PasswordInput` reutilizable en los formularios de acceso y cambio de contraseña.
- Agrega al administrador de agencia un dashboard con ventas, pasajes, ocupación, próximas salidas y alertas operativas; limita todos los datos a la agencia activa y su empresa.
- Permite previsualizar y programar horarios recurrentes en lotes, con detección de conflictos y creación acotada por lote.
- Simplifica la administración de tarifas: nombre obligatorio para tarifas especiales, edición por ruta y actualización controlada del precio de viajes futuros sin ventas ni holds.
- Normaliza rutas y evita duplicados ignorando mayúsculas, acentos y espacios; incorpora migración compatible con datos existentes.
- Mejora el editor de modelos del superadministrador y permite eliminar físicamente un modelo solo cuando ningún vehículo lo utiliza; los modelos en uso se desactivan.
- Mantiene desactivación para empresas, agencias, rutas, vehículos y tarifas, y cancelación para viajes; no se habilita el borrado físico de esas entidades.

## Capabilities

### New Capabilities

Ninguna. El comportamiento se añade a capacidades administrativas existentes.

### Modified Capabilities

- `agency-catalog-administration`: dashboard, programación recurrente, tarifas especiales con nombre, normalización/unicidad de rutas y mejoras de la experiencia administrativa.
- `platform-administration`: editor de modelos y eliminación segura de modelos sin vehículos asociados; experiencia administrativa compartida.
- `identity-access`: componente de contraseña accesible reutilizado por login, registro y cambio de contraseña.
- `counter-sales`: formatos unificados de fecha/hora, moneda y estados en las pantallas operativas del personal.

## Impact

- **Módulos:** MI01 Identidad y Acceso (presentación), MI02 Empresas y Agencias (pantallas de superadministración), MI03 Transporte y Programación (rutas, tarifas, vehículos, viajes, modelos y endpoint de administración), MI05 Ventas y Pagos (consulta agregada de ventas para el dashboard) y MI06 Consultas y Reportes (composición de lectura del dashboard, ocupación y salidas). La agregación entre módulos usará contratos públicos; no consultará tablas ajenas desde MI03. La selección de agencia seguirá validándose mediante `AgencyScope` y los ámbitos del token.
- **API/BD:** endpoint de dashboard, endpoint batch con `dryRun`, nombre de tarifa especial, índice único normalizado de rutas, migración para normalizar y consolidar duplicados existentes, y eliminación condicionada de modelos sin uso. La programación preserva transacciones de viajes/asientos y la invalidación de búsqueda se hace por el contrato existente después del commit.
- **Frontend:** páginas de agencia y superadministración, shell y formularios del personal, formato común `es-PE`/`America/Lima`, `SidePanel`, `PasswordInput` y gráficos SVG sin dependencias nuevas.
- **Fuera de alcance:** modificar datos o estilos de `docs/` y `AGENTS.md`, generar capturas, Playwright, nuevas reglas de alertas predictivas, borrado físico de empresas/agencias/rutas/vehículos/tarifas/viajes, y cambios de negocio en ventas/pagos o autenticación.
