# Pruebas E2E

La suite usa Playwright con Chromium sobre el frontend de Docker Compose. Los pagos y el asistente usan proveedores Fake; las pruebas nunca requieren credenciales de Mercado Pago, Anthropic o WhatsApp.

## Ejecución local en PowerShell

Desde la raíz del repositorio:

```powershell
docker compose up -d --build
Set-Location tests/e2e
npm ci
npx playwright install chromium
$agentPasswordLine = Select-String -Path ../../.env -Pattern '^IDENTITY_SEED_AGENT_PASSWORD=' | Select-Object -First 1
if ($agentPasswordLine) { $env:E2E_AGENT_PASSWORD = $agentPasswordLine.Line.Split('=', 2)[1].Trim() }
npm test
npm run demo
npm run report
```

Si `E2E_AGENT_PASSWORD` no está definida, solo el escenario de ventanilla se omite con una explicación. La suite no escribe contraseñas en archivos ni en reportes; los datos de pasajeros se generan en memoria.

Las búsquedas se hacen para mañana en hora de Lima. Si la salida consultada no tiene suficientes asientos, el helper revisa las siguientes salidas de esa fecha y luego las de pasado mañana. No hace falta borrar ni recrear volúmenes: la prueba adapta la salida a la disponibilidad actual.

La variable opcional `E2E_BASE_URL` permite apuntar a otro frontend; por defecto es `http://localhost:3000`. `npm run demo` muestra el flujo de compra con navegador visible y pausa de 600 ms entre acciones; `npm run test:headed` abre el navegador para toda la suite. `npm run report` abre el último reporte HTML.

El workflow de CI desactiva el trace (`E2E_TRACE=off`) para que el artefacto no recopile cuerpos de solicitudes autenticadas; localmente el trace de Playwright sigue habilitado en el primer reintento por defecto.
