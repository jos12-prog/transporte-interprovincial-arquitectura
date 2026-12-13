import { expect, test } from '@playwright/test';
import { readAgentPassword } from '../support/env';
import { tomorrowInLima, dayAfterTomorrowInLima } from '../support/dates';
import { createPassengerFixture } from '../support/passenger';

test('el agente vende un asiento disponible y ve la confirmación', async ({ page }) => {
  const password = readAgentPassword();
  test.skip(!password, 'Define E2E_AGENT_PASSWORD para ejecutar la venta con la cuenta sembrada.');

  await page.goto('/personal/login');
  await page.getByLabel('Correo corporativo').fill('agente@andesexpress.test');
  await page.getByLabel('Contraseña', { exact: true }).fill(password!);
  await page.getByRole('button', { name: 'Entrar al portal' }).click();
  await expect(page.getByRole('heading', { name: 'Salidas de la agencia' })).toBeVisible();

  let selected = false;
  for (const date of [tomorrowInLima(), dayAfterTomorrowInLima()]) {
    await page.getByLabel('Fecha').fill(date);
    await page.getByRole('button', { name: /Actualizar/ }).click();
    // Esperar a que la tabla se recargue antes de contar filas.
    await page.waitForLoadState('networkidle');
    const huantaRows = page.getByRole('row').filter({ hasText: 'Huanta' });
    for (let index = 0; index < await huantaRows.count(); index += 1) {
      const row = huantaRows.nth(index);
      const available = Number((await row.getByRole('cell').nth(4).innerText()).trim());
      if (available < 1) continue;
      const sellButton = row.getByRole('button', { name: 'Vender viaje a Huanta' });
      if (!await sellButton.count()) continue;
      await sellButton.click();
      await page.waitForLoadState('networkidle');
      // El mapa carga después de abrir la venta: esperar a que aparezca algún asiento antes de contar.
      await expect(page.getByRole('button', { name: /^Asiento \d+, / }).first()).toBeVisible({ timeout: 15000 });
      const freeSeats = page.getByRole('button', { name: /^Asiento \d+, Libre$/ });
      if (!await freeSeats.count()) {
        await page.getByRole('button', { name: 'Volver a ventanilla' }).click();
        await expect(page.getByRole('heading', { name: 'Salidas de la agencia' })).toBeVisible();
        await page.getByLabel('Fecha').fill(date);
        await page.getByRole('button', { name: /Actualizar/ }).click();
        await page.waitForLoadState('networkidle');
        continue;
      }
      await freeSeats.first().click();
      const seatName = await page.locator('input[aria-label^="Nombres asiento "]').getAttribute('aria-label');
      expect(seatName).toBeTruthy();
      const seatNumber = seatName!.match(/\d+$/)![0];
      const passenger = createPassengerFixture();
      await page.getByLabel(`Nombres asiento ${seatNumber}`).fill(passenger.firstNames);
      await page.getByLabel(`Apellidos asiento ${seatNumber}`).fill(passenger.lastNames);
      await page.getByLabel(`Celular asiento ${seatNumber}`).fill(passenger.phoneNumber);
      await page.getByLabel(`DNI asiento ${seatNumber}`).fill(passenger.documentNumber);
      await page.getByRole('button', { name: /^Cobrar/ }).click();
      await page.getByLabel('Monto recibido').fill('1000');
      await page.locator('#confirm-counter-sale').click();
      await expect(page.getByText('Venta emitida')).toBeVisible();
      await expect(page.getByRole('heading', { name: /RA-V/ })).toBeVisible();
      await expect(page.getByText(/RA-T/).first()).toBeVisible();
      selected = true;
      break;
    }
    if (selected) break;
  }
  expect(selected, 'No se encontró salida de Huanta disponible mañana ni pasado mañana.').toBe(true);
});
