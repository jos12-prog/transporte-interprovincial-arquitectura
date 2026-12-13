import { downloadReservationTicketsPdf, type ReservationTicketsPdf } from '@/api/reservations';

/** Datos mínimos de un pasaje para agruparlo por pasajero. */
export interface GroupableTicket {
  reservationSeatId: string;
  seatNumber: number;
  floor?: number;
  passengerKey?: string | null;
  firstNames?: string;
  lastNames?: string;
}

export interface PassengerTicketGroup<T extends GroupableTicket = GroupableTicket> {
  /** `passengerKey` de la API; si faltara (respuesta antigua) se usa `reservationSeatId`. */
  key: string;
  name: string;
  seatNumbers: number[];
  /** «Asiento 2» o «Asientos 1, 3 y 4». */
  seatsText: string;
  /** «Nombre · Asientos 1, 3 y 4». */
  label: string;
  tickets: T[];
}

/** «Asiento 2», «Asientos 1 y 3» o «Asientos 1, 3 y 4». */
export function formatSeatList(seatNumbers: number[]): string {
  const sorted = [...seatNumbers].sort((left, right) => left - right).map(String);
  if (sorted.length === 0) return 'Asientos —';
  if (sorted.length === 1) return `Asiento ${sorted[0]}`;
  return `Asientos ${sorted.slice(0, -1).join(', ')} y ${sorted[sorted.length - 1]}`;
}

/** Agrupa los pasajes por pasajero; los grupos salen ordenados por su asiento menor. */
export function groupTicketsByPassenger<T extends GroupableTicket>(tickets: T[]): PassengerTicketGroup<T>[] {
  const byKey = new Map<string, T[]>();
  for (const ticket of tickets) {
    const key = ticket.passengerKey || ticket.reservationSeatId;
    byKey.set(key, [...(byKey.get(key) ?? []), ticket]);
  }
  return [...byKey.entries()].map(([key, group]) => {
    const ordered = [...group].sort((left, right) => left.seatNumber - right.seatNumber);
    const name = `${ordered[0].firstNames ?? ''} ${ordered[0].lastNames ?? ''}`.trim().replace(/\s+/g, ' ') || 'Pasajero';
    const seatNumbers = ordered.map(ticket => ticket.seatNumber);
    const seatsText = formatSeatList(seatNumbers);
    return { key, name, seatNumbers, seatsText, label: `${name} · ${seatsText}`, tickets: ordered };
  }).sort((left, right) => left.seatNumbers[0] - right.seatNumbers[0]);
}

/** Verdadero si los pasajes ocupan más de un piso; con un solo piso no se muestra «Piso N». */
export function hasMultipleFloors(tickets: { floor?: number }[]): boolean {
  return new Set(tickets.map(ticket => ticket.floor ?? 1)).size > 1;
}

const DEFAULT_PAUSE_MS = 700;
const REVOKE_DELAY_MS = 4000;

function wait(ms: number): Promise<void> {
  return new Promise(resolve => { window.setTimeout(resolve, ms); });
}

/** Dispara la descarga del navegador con un enlace temporal agregado al DOM. */
export function saveBlobAsFile(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  anchor.style.display = 'none';
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), REVOKE_DELAY_MS);
}

export interface DownloadReservationTicketsOptions {
  reservationId: string;
  accessToken: string;
  groups: { key: string }[];
  /** Pausa entre descargas (ms o función); inyectable para pruebas. */
  pause?: (ms: number) => Promise<void>;
  pauseMs?: number;
  fetchPdf?: (reservationId: string, accessToken: string, passengerKey?: string) => Promise<ReservationTicketsPdf>;
  save?: (blob: Blob, fileName: string) => void;
}

/**
 * Un pasajero: una descarga sin filtro. Varios: un PDF por pasajero, uno tras otro y con una
 * pausa breve para que el navegador no bloquee las descargas múltiples.
 */
export async function downloadReservationTickets({
  reservationId, accessToken, groups, pause = wait, pauseMs = DEFAULT_PAUSE_MS, fetchPdf = downloadReservationTicketsPdf, save = saveBlobAsFile,
}: DownloadReservationTicketsOptions): Promise<number> {
  if (groups.length <= 1) {
    const file = await fetchPdf(reservationId, accessToken);
    save(file.blob, file.fileName);
    return 1;
  }
  for (const [index, group] of groups.entries()) {
    if (index > 0) await pause(pauseMs);
    const file = await fetchPdf(reservationId, accessToken, group.key);
    save(file.blob, file.fileName);
  }
  return groups.length;
}
