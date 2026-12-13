import { expect, test } from '@playwright/test';
import { createPassengerFixture } from '../support/passenger';
import { registerAndLogin } from '../support/passengerFlow';

test('redirige viajes sin sesión y rechaza rutas de personal para un pasajero', async ({ page }) => {
  await page.goto('/pasajero/pasajes');
  await expect(page).toHaveURL(/\/pasajero\/login$/);
  await expect(page.getByRole('heading', { name: 'Inicia sesión' })).toBeVisible();

  await registerAndLogin(page, createPassengerFixture(), /\/pasajero\/pasajes$/);
  await expect(page).toHaveURL(/\/pasajero\/pasajes$/);
  await expect(page.getByRole('heading', { name: 'Mis viajes' })).toBeVisible();

  await page.goto('/agente');
  await expect(page).toHaveURL(/\/pasajero$/);
  await expect(page.getByRole('heading', { name: 'Tu pasaje de Huamanga a las provincias' })).toBeVisible();

  await page.goto('/superadmin');
  await expect(page).toHaveURL(/\/pasajero$/);
  await expect(page.getByRole('heading', { name: 'Tu pasaje de Huamanga a las provincias' })).toBeVisible();
});
