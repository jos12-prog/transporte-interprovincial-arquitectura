import { expect, test, type Page } from '@playwright/test';
import { registerAndLogin } from '../support/passengerFlow';
import { createPassengerFixture } from '../support/passenger';

async function askAssistant(page: Page, prompt: string) {
  await page.getByRole('button', { name: 'Asistente' }).click();
  await page.getByLabel('¿A dónde quieres viajar?').fill(prompt);
  await page.getByRole('button', { name: 'Enviar' }).click();
  return page.getByRole('log', { name: 'Conversación con el asistente' });
}

test('consulta viajes, una ciudad no admitida y FAQ; oculta el asistente en checkout', async ({ page }) => {
  await page.goto('/pasajero');

  const log = await askAssistant(page, 'Mañana a Huanta');
  await expect(log.getByText(/Ayacucho.*Huanta|Hay.*salida|No hay viajes/i).first()).toBeVisible();
  await expect(log.getByRole('link', { name: 'Elegir asiento' }).first()).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar asistente' }).click();

  const unsupportedLog = await askAssistant(page, 'Quiero viajar mañana a Lima');
  await expect(unsupportedLog.getByText('Por ahora solo viajes entre Ayacucho y sus provincias.')).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar asistente' }).click();

  const faqLog = await askAssistant(page, '¿Cómo hago la reserva?');
  await expect(faqLog.getByText('Busca tu ruta y fecha, elige el asiento, completa los datos de cada viajero y paga con tarjeta. Recibirás tu pasaje con QR.')).toBeVisible();
  await expect(faqLog.getByRole('link', { name: 'Ver ayuda' })).toBeVisible();
  await page.getByRole('button', { name: 'Cerrar asistente' }).click();

  const travelLog = await askAssistant(page, 'Mañana a Huanta');
  const seatLink = travelLog.getByRole('link', { name: 'Elegir asiento' }).first();
  await expect(seatLink).toBeVisible();
  await seatLink.click();
  // La ruta protegida redirige a login después de montar: esperar a la pantalla final, no solo a la URL.
  const loginHeading = page.getByRole('heading', { name: 'Inicia sesión' });
  await expect(page.getByRole('heading', { name: 'Elige tus asientos' }).or(loginHeading)).toBeVisible();
  if (await loginHeading.isVisible()) await registerAndLogin(page, createPassengerFixture());
  await expect(page.getByRole('heading', { name: 'Elige tus asientos' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Asistente' })).toHaveCount(0);
});
