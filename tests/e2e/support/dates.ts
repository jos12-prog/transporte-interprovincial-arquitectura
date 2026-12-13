const LIMA_OFFSET_MILLISECONDS = -5 * 60 * 60 * 1000;

function limaDateKey(now: Date): string {
  const lima = new Date(now.getTime() + LIMA_OFFSET_MILLISECONDS);
  return `${lima.getUTCFullYear()}-${String(lima.getUTCMonth() + 1).padStart(2, '0')}-${String(lima.getUTCDate()).padStart(2, '0')}`;
}

export function dateInLima(daysFromToday: number, now = new Date()): string {
  const target = new Date(`${limaDateKey(now)}T12:00:00.000Z`);
  target.setUTCDate(target.getUTCDate() + daysFromToday);
  return `${target.getUTCFullYear()}-${String(target.getUTCMonth() + 1).padStart(2, '0')}-${String(target.getUTCDate()).padStart(2, '0')}`;
}

export function tomorrowInLima(now = new Date()): string {
  return dateInLima(1, now);
}

export function dayAfterTomorrowInLima(now = new Date()): string {
  return dateInLima(2, now);
}
