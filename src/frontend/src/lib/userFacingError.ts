const englishMarkers = /\b(the|must|should|cannot|can't|is|are|was|were|be|been|invalid|required|parameter|value|null|exception|argument|error|failed|failure|not found|not|has|have|with|for|and|or|of|to|in|request|conflict|unauthorized|forbidden|unexpected|internal|server|timeout|timed out|bad|already|exists|unable|could)\b/i;
const spanishMarkers = /[áéíóúñ¿¡]|\b(el|la|los|las|del|de|debe|tener|tiene|ingresa|ingrese|número|numero|documento|dni|celular|correo|nombres|apellidos|pasajero|pasajeros|válido|valido|obligatorio|datos|revisa|asiento|asientos|reserva|dígitos|digitos|pago|tarjeta|rechazada|rechazado|aprobado|pendiente|viaje|viajes|no|se|pudo|puede|que|una|un|por|para)\b/i;
const technicalMarkers = /parameter|exception|stack ?trace|\bat\s+\w+\.\w+|\bnull\b|undefined|\bhttp\b|\bstatus code\b/i;

/**
 * Mensaje seguro para mostrar al pasajero. Usa el texto del servidor solo si parece español y no es técnico;
 * en cualquier otro caso devuelve el mensaje de respaldo en español propio del contexto.
 */
export function userFacingMessage(error: unknown, fallback: string): string {
  const raw = error instanceof Error ? error.message : typeof error === 'string' ? error : '';
  const text = raw.trim();
  if (!text || text.length > 300) return fallback;
  if (technicalMarkers.test(text) || englishMarkers.test(text) || !spanishMarkers.test(text)) return fallback;
  return text;
}
