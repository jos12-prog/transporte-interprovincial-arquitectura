import { passengerMessages, passengerServerMessage, sanitizeDocumentInput, sanitizePhoneInput, validateDocumentNumber, validateEmail, validateFirstNames, validateLastNames, validatePhone } from '@/lib/passengerValidation';

describe('reglas de validación de pasajeros', () => {
  it('DNI: exactamente 8 dígitos', () => {
    expect(validateDocumentNumber('Dni', '12345678')).toBeNull();
    expect(validateDocumentNumber('Dni', ' 12345678 ')).toBeNull();
    for (const bad of ['', '1234567', '123456789', '1234567a', '1234 5678']) expect(validateDocumentNumber('Dni', bad)).toBe('El DNI debe tener 8 dígitos.');
  });

  it('CE y pasaporte: obligatorio, sin espacios y hasta 32 caracteres', () => {
    for (const type of ['Ce', 'Passport']) {
      expect(validateDocumentNumber(type, 'AB123456')).toBeNull();
      expect(validateDocumentNumber(type, 'A'.repeat(32))).toBeNull();
      expect(validateDocumentNumber(type, '   ')).toBe(passengerMessages.documentRequired);
      expect(validateDocumentNumber(type, 'A'.repeat(33))).toBe('El número de documento no es válido: usa hasta 32 caracteres sin espacios.');
      expect(validateDocumentNumber(type, 'AB 123')).toBe(passengerMessages.document);
    }
  });

  it('nombres y apellidos obligatorios (con trim)', () => {
    expect(validateFirstNames('Ana')).toBeNull();
    expect(validateFirstNames('  ')).toBe('Ingresa los nombres del pasajero.');
    expect(validateLastNames('Quispe')).toBeNull();
    expect(validateLastNames('')).toBe('Ingresa los apellidos del pasajero.');
  });

  it('celular: 9 dígitos que empiezan en 9', () => {
    expect(validatePhone('999111222')).toBeNull();
    for (const bad of ['', '99911122', '9991112222', '899111222', '99911122a']) expect(validatePhone(bad)).toBe('El celular debe tener 9 dígitos y empezar con 9.');
  });

  it('correo con formato razonable', () => {
    for (const ok of ['ana@example.test', 'ana.q+rutas@mail.co.pe']) expect(validateEmail(ok)).toBeNull();
    for (const bad of ['', 'ana', 'ana@', '@example.test', 'ana@example', 'ana@@example.test', 'ana @example.test', 'ana@example..pe']) expect(validateEmail(bad)).toBe('Ingresa un correo válido.');
  });

  it('filtra lo que se escribe en documento y celular', () => {
    expect(sanitizeDocumentInput('Dni', '12a3-45 6789')).toBe('12345678');
    expect(sanitizeDocumentInput('Ce', 'AB 12')).toBe('AB 12');
    expect(sanitizeDocumentInput('Passport', 'X'.repeat(40))).toHaveLength(32);
    expect(sanitizePhoneInput('9 99-111.222333')).toBe('999111222');
  });

  describe('mensaje ante un 400 del servidor', () => {
    it.each([
      "The value is invalid. (Parameter 'documentNumber')",
      "Value cannot be null. (Parameter 'passengers')",
      'System.ArgumentException: invalid document',
      'Bad Request',
      '',
      undefined,
      'x'.repeat(400),
    ])('usa el aviso genérico para %p', detail => {
      expect(passengerServerMessage(detail)).toBe('Revisa los datos de los pasajeros e inténtalo de nuevo.');
    });

    it('muestra el detalle cuando parece español y no es técnico', () => {
      expect(passengerServerMessage('El DNI debe tener 8 dígitos.')).toBe('El DNI debe tener 8 dígitos.');
      expect(passengerServerMessage('  Ingresa un correo válido.  ')).toBe('Ingresa un correo válido.');
    });
  });
});
