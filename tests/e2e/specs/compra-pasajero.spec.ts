import { expect, test, type Locator, type Page } from '@playwright/test';
import { createPassengerFixture } from '../support/passenger';
import { dayAfterTomorrowInLima, tomorrowInLima } from '../support/dates';

function freeSeats(card: Locator) {
  return card.innerText().then(text => {
    const plural = text.match(/(\d+) asientos libres/i);
    if (plural) return Number(plural[1]);
    return /1 asiento libre/i.test(text) ? 1 : 0;
  });
}

async function searchForDate(page: Page, date: string) {
  const alreadyOnResults = new URL(page.url()).pathname === '/pasajero/resultados';
  if (!alreadyOnResults) await page.goto('/pasajero');
  await page.getByLabel('Origen', { exact: true }).selectOption({ label: 'Ayacucho' });
  await page.getByLabel('Destino', { exact: true }).selectOption({ label: 'Huanta' });
  await page.getByLabel('Fecha de viaje').fill(date);
  await page.getByRole('button', { name: alreadyOnResults ? 'Actualizar búsqueda' : 'Buscar pasajes' }).click();
  await expect(page.getByRole('heading', { name: /Ayacucho.*Huanta/ })).toBeVisible();
  await expect(page.getByRole('region', { name: 'Resultados de viajes' })).toBeVisible();
}

async function registerAndLogin(page: Page, passenger: ReturnType<typeof createPassengerFixture>) {
  await expect(page).toHaveURL(/\/pasajero\/login$/);
  await page.getByRole('link', { name: 'Regístrate gratis' }).click();
  await page.getByLabel('Nombres').fill(passenger.firstNames);
  await page.getByLabel('Apellidos').fill(passenger.lastNames);
  await page.getByLabel('Número').fill(passenger.documentNumber);
  await page.getByLabel('Celular (+51)').fill(passenger.phoneNumber);
  await page.getByLabel('Correo').fill(passenger.email);
  await page.getByLabel('Contraseña', { exact: true }).fill(passenger.password);
  await page.getByLabel(/Acepto los términos/).check();
  await page.getByRole('button', { name: /Crear cuenta/ }).click();
  await expect(page).toHaveURL(/\/pasajero\/login$/);
  await page.getByLabel('Correo o DNI').fill(passenger.email);
  await page.getByLabel('Contraseña', { exact: true }).fill(passenger.password);
  await page.getByRole('button', { name: 'Iniciar sesión' }).click();
  await expect(page).toHaveURL(/\/pasajero\/viajes\/[^/]+\/asientos/);
}

async function fillPassenger(page: Page, passenger: ReturnType<typeof createPassengerFixture>, index: number) {
  // El formulario se re-renderiza al llenar el primer asiento: confirmar cada valor y reintentar si se perdió.
  const fields: Array<[Locator, string]> = [
    [page.getByLabel('Nombres', { exact: true }).nth(index), passenger.firstNames],
    [page.getByLabel('Apellidos', { exact: true }).nth(index), passenger.lastNames],
    [page.getByLabel('Número de documento', { exact: true }).nth(index), passenger.documentNumber],
  ];
  for (const [field, value] of fields) {
    await expect(async () => {
      await field.fill(value);
      await expect(field).toHaveValue(value, { timeout: 1000 });
    }).toPass({ timeout: 10000 });
  }
}

test('compra dos pasajes con registro, retorno al mapa, pago aprobado y descargas', async ({ page }) => {
  const passenger = createPassengerFixture();
  const secondPassenger = createPassengerFixture();
  await searchForDate(page, tomorrowInLima());

  let bought = false;
  for (const date of [tomorrowInLima(), dayAfterTomorrowInLima()]) {
    if (date !== tomorrowInLima()) await searchForDate(page, date);
    const cards = page.getByRole('article');
    const cardCount = await cards.count();
    for (let index = 0; index < cardCount; index += 1) {
      const card = cards.nth(index);
      if (await freeSeats(card) < 1) continue;

      await card.getByRole('link', { name: 'Elegir asiento' }).click();
      // La ruta protegida redirige a login después de montar: esperar a la pantalla final, no solo a la URL.
      const loginHeading = page.getByRole('heading', { name: 'Inicia sesión' });
      await expect(page.getByRole('heading', { name: 'Elige tus asientos' }).or(loginHeading)).toBeVisible();
      if (await loginHeading.isVisible()) await registerAndLogin(page, passenger);
      await expect(page.getByRole('heading', { name: 'Elige tus asientos' })).toBeVisible();

      const freeSeatButtons = page.getByRole('button', { name: /^Asiento \d+, Libre$/ });
      if (await freeSeatButtons.count() < 2) {
        await page.getByRole('link', { name: 'Volver a los horarios' }).first().click();
        await expect(page.getByRole('region', { name: 'Resultados de viajes' })).toBeVisible();
        continue;
      }
      await freeSeatButtons.nth(0).click();
      await page.getByRole('button', { name: /^Asiento \d+, Libre$/ }).first().click();
      await page.getByRole('button', { name: 'Continuar' }).click();
      await expect(page.getByRole('heading', { name: '¿Quiénes viajan?' })).toBeVisible();
      await fillPassenger(page, passenger, 0);
      await fillPassenger(page, secondPassenger, 1);
      // Revisión final: ningún DNI quedó vacío por un re-render tardío.
      await expect(page.getByLabel('Número de documento', { exact: true }).nth(0)).toHaveValue(passenger.documentNumber);
      await expect(page.getByLabel('Número de documento', { exact: true }).nth(1)).toHaveValue(secondPassenger.documentNumber);
      await page.getByLabel('Celular (+51)').fill(passenger.phoneNumber);
      await page.getByLabel('Correo', { exact: true }).fill(passenger.email);
      await page.getByRole('button', { name: 'Ir a pagar' }).click();
      await expect(page.getByRole('heading', { name: 'Pago' })).toBeVisible();
      await page.getByRole('button', { name: 'Simular pago aprobado' }).click();
      await expect(page.getByRole('heading', { name: /Tu viaje está confirmado/ })).toBeVisible();
      await expect(page.getByRole('group', { name: /^Asiento \d+$/ })).toHaveCount(2);
      await expect(page.locator('img[alt^="Código QR "]')).toHaveCount(2);
      const ticketCodes = page.getByText(/RA-T[A-Z0-9-]+/);
      await expect(ticketCodes).toHaveCount(2);

      const downloads: string[] = [];
      page.on('download', download => downloads.push(download.suggestedFilename()));
      await page.getByRole('button', { name: 'Descargar pasajes' }).click();
      await expect.poll(() => downloads.length, { timeout: 15_000 }).toBe(2);
      expect(downloads.every(name => name.toLowerCase().endsWith('.pdf'))).toBe(true);

      await page.getByRole('main').getByRole('link', { name: 'Ir a mis viajes' }).last().click();
      await expect(page.getByRole('heading', { name: 'Mis viajes' })).toBeVisible();
      await expect(page.getByText(/RA-T[A-Z0-9-]+/).first()).toBeVisible();
      bought = true;
      break;
    }
    if (bought) break;
  }
  expect(bought, 'No se encontró una salida de mañana ni pasado mañana con dos asientos libres en el mapa.').toBe(true);
});
