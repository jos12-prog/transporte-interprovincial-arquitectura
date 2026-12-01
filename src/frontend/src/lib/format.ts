const limaZone = 'America/Lima';

export function limaDateKey(value: string | Date): string {
  if (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value)) return value;
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone: limaZone, year: 'numeric', month: '2-digit', day: '2-digit' }).formatToParts(value instanceof Date ? value : new Date(value));
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find(item => item.type === type)?.value ?? '';
  return `${part('year')}-${part('month')}-${part('day')}`;
}

export function formatLimaTime(value: string | Date): string {
  const parts = new Intl.DateTimeFormat('es-PE', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23', timeZone: limaZone }).formatToParts(value instanceof Date ? value : new Date(value));
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find(item => item.type === type)?.value ?? '';
  return `${part('hour')}:${part('minute')}`;
}

export function formatLimaTripDateTime(value: string | Date): string {
  const date = value instanceof Date ? value : new Date(value);
  const parts = new Intl.DateTimeFormat('es-PE', {
    weekday: 'short', day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit',
    hourCycle: 'h23', timeZone: limaZone,
  }).formatToParts(date);
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find(item => item.type === type)?.value ?? '';
  return `${part('weekday').replace('.', '')} ${part('day')} ${part('month').replace('.', '')} · ${part('hour')}:${part('minute')}`;
}

export function formatLimaDate(value: string | Date): string {
  const date = value instanceof Date ? value : /^\d{4}-\d{2}-\d{2}$/.test(value) ? new Date(`${value}T12:00:00Z`) : new Date(value);
  const parts = new Intl.DateTimeFormat('es-PE', { day: '2-digit', month: 'short', year: 'numeric', timeZone: limaZone }).formatToParts(date);
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find(item => item.type === type)?.value ?? '';
  return `${part('day')} ${part('month').replace('.', '')} ${part('year')}`;
}

export function formatLimaDateTile(value: string | Date): { month: string; day: string; weekday: string } {
  const date = value instanceof Date ? value : new Date(value);
  const parts = new Intl.DateTimeFormat('es-PE', { weekday: 'short', day: '2-digit', month: 'short', timeZone: limaZone }).formatToParts(date);
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find(item => item.type === type)?.value ?? '';
  return { month: part('month').replace('.', '').toUpperCase(), day: part('day'), weekday: part('weekday').replace('.', '') };
}

export function formatTripDuration(departure: string | Date, arrival: string | Date): string {
  const timestamp = (value: string | Date) => value instanceof Date ? value.getTime() : Date.parse(value);
  const totalMinutes = Math.max(0, Math.round((timestamp(arrival) - timestamp(departure)) / 60_000));
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  return minutes === 0 ? `${hours} h` : `${hours} h ${minutes.toString().padStart(2, '0')} min`;
}
