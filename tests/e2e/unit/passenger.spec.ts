import { expect, test } from '@playwright/test';
import { createPassengerFixture } from '../support/passenger';

test('crea datos de pasajero válidos y únicos en memoria', () => {
  const first = createPassengerFixture(1_800_000_000_000);
  const second = createPassengerFixture(1_800_000_000_000);

  expect(first.email).toMatch(/^e2e\+\d+-[a-f0-9]{8}@rutaandina\.test$/);
  expect(first.documentNumber).toMatch(/^\d{8}$/);
  expect(first.phoneNumber).toMatch(/^9\d{8}$/);
  expect(first.password).toMatch(/^(?=.*[A-Z])(?=.*[a-z])(?=.*\d)(?=.*[^A-Za-z0-9]).{12,}$/);
  expect(second.email).not.toBe(first.email);
  expect(second.documentNumber).not.toBe(first.documentNumber);
  expect(second.phoneNumber).not.toBe(first.phoneNumber);
});
