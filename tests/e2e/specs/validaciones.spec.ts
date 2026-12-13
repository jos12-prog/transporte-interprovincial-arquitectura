import { expect, test } from '@playwright/test';
import { holdSeats, openSeatMapWithAvailability } from '../support/passengerFlow';

test('valida DNI y celular en español sin enviar datos inválidos', async ({ page }) => {
  const passenger = await openSeatMapWithAvailability(page);
  await holdSeats(page);
  await page.getByLabel('Número de documento').first().fill(passenger.documentNumber.slice(0, 7));
  await page.getByLabel('Nombres').first().fill(passenger.firstNames);
  await page.getByLabel('Apellidos').first().fill(passenger.lastNames);
  await page.getByLabel('Celular (+51)').fill('812345678');
  await page.getByLabel('Correo', { exact: true }).fill(passenger.email);
  await page.getByRole('button', { name: 'Ir a pagar' }).click();

  await expect(page.getByText('El DNI debe tener 8 dígitos.')).toBeVisible();
  await expect(page.getByText('El celular debe tener 9 dígitos y empezar con 9.')).toBeVisible();
  await expect(page).toHaveURL(/\/pasajero\/reservas\/[^/]+\/pasajeros$/);
  await expect(page.getByRole('button', { name: 'Ir a pagar' })).toBeVisible();
  const visibleText = await page.locator('body').innerText();
  expect(visibleText).not.toMatch(/\b(required|invalid|must)\b/i);
});
