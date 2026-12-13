import { userFacingMessage } from '@/lib/userFacingError';

const fallback = 'No pudimos completar la operación. Inténtalo de nuevo.';

describe('userFacingMessage', () => {
  it.each([
    'Uno de los asientos ya no está libre.',
    'El DNI debe tener 8 dígitos.',
    'No pudimos retener tus asientos.',
    'La reserva venció. Elige otros asientos.',
  ])('conserva el mensaje en español %p', text => {
    expect(userFacingMessage(new Error(text), fallback)).toBe(text);
    expect(userFacingMessage(text, fallback)).toBe(text);
  });

  it.each([
    "Value cannot be null. (Parameter 'tripSeatIds')",
    'The seat is not available.',
    'Reservation was not found',
    'Invalid request',
    'Conflict',
    'Seat conflict',
    'Required field missing',
    'Request failed with status 500',
    'Not Found',
  ])('reemplaza el mensaje técnico en inglés %p', text => {
    expect(userFacingMessage(new Error(text), fallback)).toBe(fallback);
  });

  it('usa el respaldo cuando no hay mensaje, es muy largo o no es un error', () => {
    expect(userFacingMessage(new Error(''), fallback)).toBe(fallback);
    expect(userFacingMessage(null, fallback)).toBe(fallback);
    expect(userFacingMessage(undefined, fallback)).toBe(fallback);
    expect(userFacingMessage({ message: 'x' }, fallback)).toBe(fallback);
    expect(userFacingMessage(`El ${'x'.repeat(400)}`, fallback)).toBe(fallback);
  });
});
