import { userFacingMessage } from '@/lib/userFacingError';
/**
 * Reglas de validación del formulario de pasajeros. Reflejan las del backend (MI04) para avisar
 * antes de enviar; el servidor sigue siendo la fuente de verdad. Módulo puro, sin React.
 */
export type DocumentType = 'Dni' | 'Ce' | 'Passport';

export const DOCUMENT_MAX_LENGTH = 32;
export const DNI_LENGTH = 8;
export const PHONE_LENGTH = 9;

export const passengerMessages = {
  dni: 'El DNI debe tener 8 dígitos.',
  documentRequired: 'Ingresa el número de documento.',
  document: 'El número de documento no es válido: usa hasta 32 caracteres sin espacios.',
  firstNames: 'Ingresa los nombres del pasajero.',
  lastNames: 'Ingresa los apellidos del pasajero.',
  phone: 'El celular debe tener 9 dígitos y empezar con 9.',
  email: 'Ingresa un correo válido.',
  serverFallback: 'Revisa los datos de los pasajeros e inténtalo de nuevo.',
} as const;

/** Devuelve el mensaje de error o `null` si el número de documento es válido para el tipo. */
export function validateDocumentNumber(type: DocumentType | string, value: string): string | null {
  const text = value.trim();
  if (type === 'Dni') return /^\d{8}$/.test(text) ? null : passengerMessages.dni;
  if (!text) return passengerMessages.documentRequired;
  return text.length <= DOCUMENT_MAX_LENGTH && !/\s/.test(text) ? null : passengerMessages.document;
}

export function validateFirstNames(value: string): string | null {
  return value.trim() ? null : passengerMessages.firstNames;
}

export function validateLastNames(value: string): string | null {
  return value.trim() ? null : passengerMessages.lastNames;
}

export function validatePhone(value: string): string | null {
  return /^9\d{8}$/.test(value.trim()) ? null : passengerMessages.phone;
}

export function validateEmail(value: string): string | null {
  const text = value.trim();
  return text.length <= 254 && /^[^\s@]+@[^\s@.]+(\.[^\s@.]+)+$/.test(text) ? null : passengerMessages.email;
}

/** Filtra lo que se escribe en el campo de documento según el tipo (DNI: solo hasta 8 dígitos). */
export function sanitizeDocumentInput(type: DocumentType | string, value: string): string {
  return type === 'Dni' ? value.replace(/\D/g, '').slice(0, DNI_LENGTH) : value.slice(0, DOCUMENT_MAX_LENGTH);
}

export function sanitizePhoneInput(value: string): string {
  return value.replace(/\D/g, '').slice(0, PHONE_LENGTH);
}

/**
 * Mensaje que se muestra al pasajero cuando el servidor responde 400. Solo se usa el `detail`
 * si parece español y no contiene texto técnico; en otro caso, un aviso genérico en español.
 */
export function passengerServerMessage(detail: string | null | undefined): string {
  return userFacingMessage(detail, passengerMessages.serverFallback);
}
