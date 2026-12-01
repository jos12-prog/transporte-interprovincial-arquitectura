import { authenticatedFetch } from '@/api/authenticatedFetch';

export type SeatState = 'Available' | 'Held' | 'Occupied';

export interface TripSeatMapSeat {
  tripSeatId: string;
  number: number;
  row: number | null;
  column: number | null;
  floor: number;
  status: SeatState;
}

export interface TripSeatMap {
  tripId: string;
  seats: TripSeatMapSeat[];
  vehicleDisplayName?: string;
}

export interface ReservationHold {
  reservationId: string;
  holdToken: string;
  expiresAtUtc: string;
}

export interface PassengerReservationSummary {
  reservationId: string;
  tripId: string;
  status: string;
  createdAtUtc: string;
  expiresAtUtc: string | null;
  departureAtUtc?: string;
  origin?: string;
  destination?: string;
  vehicleName?: string;
  vehicleModelName?: string;
  price?: number;
  arrivalAtUtc?: string;
  companyName?: string;
  agencyName?: string;
  agencyCity?: string;
  contactPhone?: string;
  contactEmail?: string;
  tickets: { reservationSeatId: string; seatNumber: number; floor: number; ticketCode: string | null; status: string; documentType?: 'Dni' | 'Ce' | 'Passport' | null; documentNumber?: string | null; firstNames?: string; lastNames?: string }[];
}

export async function downloadPassengerTicketPdf(ticketCode: string, accessToken: string): Promise<Blob> {
  const response = await authenticatedFetch(`/api/v1/me/tickets/${encodeURIComponent(ticketCode)}/pdf`, accessToken, {
    headers: { Accept: 'application/pdf' },
  });
  await ensureSuccess(response);
  return response.blob();
}

export async function getPassengerTicketQrSvg(ticketCode: string, accessToken: string): Promise<string> {
  const response = await authenticatedFetch(`/api/v1/me/tickets/${encodeURIComponent(ticketCode)}/qr`, accessToken, {
    headers: { Accept: 'image/svg+xml' },
  });
  await ensureSuccess(response);
  return response.text();
}

export interface CheckoutPassenger {
  reservationSeatId: string;
  documentType: 'Dni' | 'Ce' | 'Passport';
  documentNumber: string;
  firstNames: string;
  lastNames: string;
}

interface ProblemResponse {
  title?: string;
  detail?: string;
}

async function ensureSuccess(response: Response): Promise<void> {
  if (response.ok) return;
  const problem = await response.json().catch(() => ({})) as ProblemResponse;
  throw new Error(problem.detail ?? problem.title ?? `La solicitud falló (${response.status}).`);
}

export async function getTripSeatMap(tripId: string, accessToken?: string, signal?: AbortSignal): Promise<TripSeatMap> {
  const init = { headers: { Accept: 'application/json' }, signal };
  const response = accessToken
    ? await authenticatedFetch(`/api/v1/trips/${encodeURIComponent(tripId)}/seats`, accessToken, init)
    : await fetch(`/api/v1/trips/${encodeURIComponent(tripId)}/seats`, init);
  await ensureSuccess(response);
  return await response.json() as TripSeatMap;
}

export async function createReservationHold(tripId: string, tripSeatIds: string[], accessToken?: string): Promise<ReservationHold> {
  const init: RequestInit = {
    method: 'POST',
    headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify({ tripId, tripSeatIds }),
  };
  const response = accessToken ? await authenticatedFetch('/api/v1/reservations/holds', accessToken, init) : await fetch('/api/v1/reservations/holds', init);
  await ensureSuccess(response);
  return await response.json() as ReservationHold;
}

export async function releaseReservationHold(reservationId: string, holdToken: string, accessToken?: string): Promise<void> {
  const init: RequestInit = { method: 'DELETE', headers: { Accept: 'application/json', 'X-Hold-Token': holdToken } };
  const response = accessToken
    ? await authenticatedFetch(`/api/v1/reservations/holds/${encodeURIComponent(reservationId)}`, accessToken, init)
    : await fetch(`/api/v1/reservations/holds/${encodeURIComponent(reservationId)}`, init);
  await ensureSuccess(response);
}

export async function getMyReservations(accessToken: string): Promise<PassengerReservationSummary[]> {
  const response = await authenticatedFetch('/api/v1/me/reservations', accessToken, { headers: { Accept: 'application/json' } });
  await ensureSuccess(response);
  return await response.json() as PassengerReservationSummary[];
}

export async function updateReservationPassengers(reservationId: string, accessToken: string, payload: {
  contactPhone: string; contactEmail: string; whatsappConsent: boolean; passengers: CheckoutPassenger[];
}): Promise<void> {
  const response = await authenticatedFetch(`/api/v1/reservations/${encodeURIComponent(reservationId)}/passengers`, accessToken, {
    method: 'PUT', headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  });
  await ensureSuccess(response);
}

