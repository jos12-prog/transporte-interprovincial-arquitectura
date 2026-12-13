import { expect, test } from '@playwright/test';
import { dayAfterTomorrowInLima, tomorrowInLima } from '../support/dates';

test.describe('fechas de salida en hora de Lima', () => {
  test('avanza al día calendario siguiente cuando en Lima aún es antes de medianoche', () => {
    expect(tomorrowInLima(new Date('2026-12-14T04:59:59.000Z'))).toBe('2026-12-14');
  });

  test('avanza al día siguiente cuando en Lima ya cambió la fecha', () => {
    expect(tomorrowInLima(new Date('2026-12-14T05:00:00.000Z'))).toBe('2026-12-15');
  });

  test('calcula pasado mañana sin depender de la zona horaria del host', () => {
    expect(dayAfterTomorrowInLima(new Date('2026-12-14T04:59:59.000Z'))).toBe('2026-12-15');
  });
});
