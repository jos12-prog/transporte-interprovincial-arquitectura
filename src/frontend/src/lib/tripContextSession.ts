import type { TripSearchResult } from '@/api/trips';

const prefix = 'ra.trip.';

export interface TripContextSession {
  trip: TripSearchResult;
  search: string;
}

export function saveTripContext(trip: TripSearchResult, search: string): void {
  if (!trip.tripId) return;
  try {
    sessionStorage.setItem(`${prefix}${trip.tripId}`, JSON.stringify({ trip, search } satisfies TripContextSession));
  } catch { /* Storage may be unavailable; navigation state remains the primary source. */ }
}

export function getTripContext(tripId: string): TripContextSession | null {
  if (!tripId) return null;
  try {
    const raw = sessionStorage.getItem(`${prefix}${tripId}`);
    if (!raw) return null;
    const value = JSON.parse(raw) as TripContextSession;
    return value?.trip?.tripId === tripId && typeof value.search === 'string' ? value : null;
  } catch { return null; }
}

export function clearTripContext(tripId?: string): void {
  try {
    if (tripId) {
      sessionStorage.removeItem(`${prefix}${tripId}`);
      return;
    }
    for (let index = sessionStorage.length - 1; index >= 0; index -= 1) {
      const key = sessionStorage.key(index);
      if (key?.startsWith(prefix)) sessionStorage.removeItem(key);
    }
  } catch { /* Storage cleanup must not interrupt checkout or sign-out. */ }
}
