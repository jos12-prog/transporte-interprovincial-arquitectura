const prefix = 'ra.hold.';

export function saveHoldSession(reservationId: string, holdToken: string): void {
  if (!reservationId || !holdToken) return;
  try { sessionStorage.setItem(`${prefix}${reservationId}`, holdToken); } catch { /* Storage may be unavailable; navigation state still works. */ }
}

export function getHoldSession(reservationId: string): string {
  try { return sessionStorage.getItem(`${prefix}${reservationId}`) ?? ''; } catch { return ''; }
}

export function clearHoldSession(reservationId?: string): void {
  try {
    if (reservationId) sessionStorage.removeItem(`${prefix}${reservationId}`);
    else for (let index = sessionStorage.length - 1; index >= 0; index -= 1) {
      const key = sessionStorage.key(index);
      if (key?.startsWith(prefix)) sessionStorage.removeItem(key);
    }
  } catch { /* A browser storage policy must not interrupt checkout cleanup. */ }
}
