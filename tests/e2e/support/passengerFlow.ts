import { expect, type Locator, type Page } from '@playwright/test';
import { createPassengerFixture, type PassengerFixture } from './passenger';
import { dayAfterTomorrowInLima, tomorrowInLima } from './dates';

async function freeSeatCount(card: Locator) {
  const text = await card.innerText();
  const plural = text.match(/(\d+) asientos libres/i);
  if (plural) return Number(plural[1]);
  return /1 asiento libre/i.test(text) ? 1 : 0;
}

export async function searchAyacuchoHuanta(page: Page, date: string) {
  const alreadyOnResults = new URL(page.url()).pathname === '/pasajero/resultados';
  if (!alreadyOnResults) await page.goto('/pasajero');
  await page.getByLabel('Origen', { exact: true }).selectOption({ label: 'Ayacucho' });
  await page.getByLabel('Destino', { exact: true }).selectOption({ label: 'Huanta' });
  await page.getByLabel('Fecha de viaje').fill(date);
  await page.getByRole('button', { name: alreadyOnResults ? 'Actualizar búsqueda' : 'Buscar pasajes' }).click();
  await expect(page.getByRole('heading', { name: /Ayacucho.*Huanta/ })).toBeVisible();
  // Al actualizar la búsqueda, las tarjetas de la fecha anterior siguen en pantalla un momento:
  // esperar la URL de la nueva fecha, que termine la carga y el conteo final de salidas.
  await expect(page).toHaveURL(new RegExp(`[?&]date=${date}(&|$)`));
  await page.waitForLoadState('networkidle');
  await expect(page.getByText(/· \d+ salidas? disponibles?/)).toBeVisible();
  await expect(page.getByRole('region', { name: 'Resultados de viajes' })).toBeVisible();
}

export async function registerAndLogin(page: Page, passenger: PassengerFixture, returnPath: RegExp = /\/pasajero\/viajes\/[^/]+\/asientos/) {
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
  await expect(page).toHaveURL(returnPath);
}

/** Busca el primer mapa real con al menos `count` asientos libres, sin fijar viaje ni asiento. */
export async function openSeatMapWithAvailability(page: Page, count = 1): Promise<PassengerFixture> {
  const passenger = createPassengerFixture();
  for (const date of [tomorrowInLima(), dayAfterTomorrowInLima()]) {
    await searchAyacuchoHuanta(page, date);
    const cards = page.getByRole('article');
    for (let index = 0; index < await cards.count(); index += 1) {
      const card = cards.nth(index);
      if (await freeSeatCount(card) < 1) continue;
      await card.getByRole('link', { name: 'Elegir asiento' }).click();
      // La ruta protegida redirige a login después de montar: esperar a la pantalla final, no solo a la URL.
      const loginHeading = page.getByRole('heading', { name: 'Inicia sesión' });
      await expect(page.getByRole('heading', { name: 'Elige tus asientos' }).or(loginHeading)).toBeVisible();
      if (await loginHeading.isVisible()) await registerAndLogin(page, passenger);
      await expect(page.getByRole('heading', { name: 'Elige tus asientos' })).toBeVisible();
      const freeSeats = page.getByRole('button', { name: /^Asiento \d+, Libre$/ });
      if (await freeSeats.count() >= count) return passenger;
      await page.getByRole('link', { name: 'Volver a los horarios' }).first().click();
      await expect(page.getByRole('region', { name: 'Resultados de viajes' })).toBeVisible();
    }
  }
  throw new Error(`No se encontró una salida de mañana ni pasado mañana con ${count} asiento(s) libre(s).`);
}

export async function holdSeats(page: Page, count = 1) {
  const freeSeats = page.getByRole('button', { name: /^Asiento \d+, Libre$/ });
  for (let index = 0; index < count; index += 1) {
    await page.getByRole('button', { name: 'Continuar' }).waitFor({ state: 'visible' });
    await page.getByRole('button', { name: /^Asiento \d+, Libre$/ }).first().click();
  }
  await page.getByRole('button', { name: 'Continuar' }).click();
  await expect(page.getByRole('heading', { name: '¿Quiénes viajan?' })).toBeVisible();
}
