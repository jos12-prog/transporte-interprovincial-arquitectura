import { expect, test } from '@playwright/test';
import { holdSeats, openSeatMapWithAvailability } from '../support/passengerFlow';

test('muestra el rechazo Fake en español y permite reintentar el pago', async ({ page }) => {
  const passenger = await openSeatMapWithAvailability(page);
  await holdSeats(page);
  await page.getByLabel('Número de documento').first().fill(passenger.documentNumber);
  await page.getByLabel('Nombres').first().fill(passenger.firstNames);
  await page.getByLabel('Apellidos').first().fill(passenger.lastNames);
  await page.getByLabel('Celular (+51)').fill(passenger.phoneNumber);
  await page.getByLabel('Correo', { exact: true }).fill(passenger.email);
  await page.getByRole('button', { name: 'Ir a pagar' }).click();
  await expect(page.getByRole('heading', { name: 'Pago' })).toBeVisible();

  await page.getByRole('button', { name: 'Simular rechazo' }).click();
  await expect(page.getByRole('alert').getByText(/tarjeta fue rechazada/i)).toBeVisible();
  await expect(page.getByRole('button', { name: 'Simular pago aprobado' })).toBeEnabled();
  await page.getByRole('button', { name: 'Simular pago aprobado' }).click();

  await expect(page.getByRole('heading', { name: /Tu viaje está confirmado/ })).toBeVisible();
  await expect(page.getByRole('group', { name: /^Asiento \d+$/ })).toHaveCount(1);
  await expect(page.locator('img[alt^="Código QR "]')).toHaveCount(1);
});
