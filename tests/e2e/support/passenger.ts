import { randomBytes, randomUUID } from 'node:crypto';

export interface PassengerFixture {
  firstNames: string;
  lastNames: string;
  email: string;
  documentType: 'Dni';
  documentNumber: string;
  phoneNumber: string;
  password: string;
}

let passengerSequence = 0;
const firstNames = ['Lucía', 'Mateo', 'Sofía', 'Diego', 'Valeria', 'Andrés'];
const lastNames = ['Quispe', 'Huamán', 'Gutiérrez', 'Palomino', 'Cárdenas', 'Mendoza'];

export function createPassengerFixture(now = Date.now()): PassengerFixture {
  passengerSequence += 1;
  const suffix = String((now + passengerSequence) % 100_000_000).padStart(8, '0');
  const timestamp = `${now}-${randomUUID().slice(0, 8)}`;

  return {
    firstNames: firstNames[(passengerSequence - 1) % firstNames.length],
    lastNames: lastNames[(passengerSequence - 1) % lastNames.length],
    email: `e2e+${timestamp}@rutaandina.test`,
    documentType: 'Dni',
    documentNumber: suffix,
    phoneNumber: `9${suffix}`,
    password: `Ra!7${randomBytes(18).toString('hex')}`,
  };
}
