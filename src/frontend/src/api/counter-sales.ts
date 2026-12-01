import { authenticatedFetch } from '@/api/authenticatedFetch';

export type CounterPaymentMethod = 'Cash' | 'YapePlin' | 'Pos';

export interface CounterDeparture {
  tripId: string;
  origin: string;
  destination: string;
  departureAtUtc: string;
  arrivalAtUtc: string;
  vehicleDisplayName: string;
  vehicleModelName: string;
  price: number;
  currency: string;
  occupiedSeats: number;
  availableSeats: number;
  capacity: number;
  isCancelled: boolean;
}

export interface CounterSalesSummary {
  totalSold: number;
  currency: string;
  issuedTickets: number;
  totalsByMethod: Partial<Record<CounterPaymentMethod, number>>;
  nextDepartureAtUtc?: string | null;
}

export interface CounterSalesDashboard {
  departures: CounterDeparture[];
  summary: CounterSalesSummary;
}

export interface CounterSaleRequest {
  clientRequestId: string;
  tripId: string;
  tripSeatIds: string[];
  passengers: { dni: string | null; firstNames: string; lastNames: string; phone: string }[];
  paymentMethod: CounterPaymentMethod;
  amountReceived?: number | null;
  operationCode?: string | null;
  whatsappConsent: boolean;
}

export interface CounterSaleResult {
  saleId: string;
  saleCode: string;
  tripId: string;
  agencyId: string;
  agentUserId: string;
  unitPrice: number;
  seatCount: number;
  totalAmount: number;
  currency: string;
  paymentMethod: CounterPaymentMethod | number;
  amountReceived?: number | null;
  change: number;
  status: string;
  createdAtUtc: string;
  tickets: { reservationSeatId: string; seatNumber: number; code: string; status: string; passengerFirstNames?: string; passengerLastNames?: string; passengerDni?: string | null; floor?: number }[];
}

export interface CounterSaleListItem {
  saleId: string;
  saleCode: string;
  createdAtUtc: string;
  mainPassenger: string;
  tripId: string;
  departureAtUtc: string;
  destination: string;
  seatNumbers: number[];
  method: CounterPaymentMethod | number;
  totalAmount: number;
  currency: string;
  status: string;
}

export interface CounterSaleDetail {
  sale: CounterSaleResult;
  items: CounterSaleListItem[];
}

export interface CounterSalesDay {
  date: string;
  sales: CounterSaleListItem[];
  totalSold: number;
  currency: string;
  totalsByMethod: Partial<Record<CounterPaymentMethod, number>>;
  ticketsIssued: number;
}

async function authorized<T>(path: string, token: string, init?: RequestInit): Promise<T> {
  const response = await authenticatedFetch(`/api/v1${path}`, token, {
    ...init,
    headers: { Accept: 'application/json', ...init?.headers },
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => ({})) as { title?: string; detail?: string };
    throw new Error(problem.detail ?? problem.title ?? `La solicitud falló (${response.status}).`);
  }
  return response.json() as Promise<T>;
}

export function getCounterDepartures(token: string, agencyId: string, date: string): Promise<CounterSalesDashboard> {
  const query = new URLSearchParams({ date });
  return authorized(`/staff/agencies/${encodeURIComponent(agencyId)}/departures?${query}`, token);
}

export function createCounterSale(token: string, agencyId: string, request: CounterSaleRequest): Promise<CounterSaleResult> {
  return authorized(`/staff/agencies/${encodeURIComponent(agencyId)}/counter-sales`, token, {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(request),
  });
}

export function getCounterSales(token: string, agencyId: string, query: { date: string; status?: string; method?: string }): Promise<CounterSalesDay> {
  const params = new URLSearchParams();
  Object.entries(query).forEach(([key, value]) => { if (value) params.set(key, value); });
  return authorized(`/staff/agencies/${encodeURIComponent(agencyId)}/counter-sales?${params}`, token);
}

export function getCounterSaleDetail(token: string, agencyId: string, saleId: string): Promise<CounterSaleDetail> {
  return authorized(`/staff/agencies/${encodeURIComponent(agencyId)}/counter-sales/${encodeURIComponent(saleId)}`, token);
}

export async function downloadCounterSalePdf(token: string, agencyId: string, saleId: string): Promise<Blob> {
  const response = await authenticatedFetch(`/api/v1/staff/agencies/${encodeURIComponent(agencyId)}/counter-sales/${encodeURIComponent(saleId)}/tickets.pdf`, token, {
    headers: { Accept: 'application/pdf' },
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => ({})) as { title?: string; detail?: string };
    throw new Error(problem.detail ?? problem.title ?? `No se pudo descargar el PDF (${response.status}).`);
  }
  return response.blob();
}

