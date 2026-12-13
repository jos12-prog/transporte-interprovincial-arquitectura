import { Download, LoaderCircle } from 'lucide-react';
import { useState } from 'react';
import type { PassengerReservationSummary } from '@/api/reservations';
import { userFacingMessage } from '@/lib/userFacingError';
import { downloadReservationTickets, groupTicketsByPassenger, type DownloadReservationTicketsOptions } from '@/lib/ticketDownloads';

interface DownloadTicketsButtonProps {
  reservationId: string;
  tickets: PassengerReservationSummary['tickets'];
  accessToken: string;
  /** Clases del botón; por defecto el botón principal del pasaje emitido. */
  className?: string;
  /** Sustituibles en pruebas. */
  downloader?: Pick<DownloadReservationTicketsOptions, 'pause' | 'pauseMs' | 'fetchPdf' | 'save'>;
}

const defaultClass = 'inline-flex h-12 items-center justify-center gap-2 rounded-button bg-primary-700 px-6 font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out enabled:hover-fine:bg-primary-800 enabled:active:scale-[.97] disabled:opacity-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700';

/** Un único botón por reserva: descarga un PDF por pasajero sin botones por asiento. */
export function DownloadTicketsButton({ reservationId, tickets, accessToken, className = defaultClass, downloader }: DownloadTicketsButtonProps) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  async function download() {
    setBusy(true);
    setError('');
    try {
      const groups = groupTicketsByPassenger(tickets.filter(ticket => ticket.ticketCode));
      await downloadReservationTickets({ reservationId, accessToken, groups, ...downloader });
    } catch (reason) {
      setError(userFacingMessage(reason, 'No pudimos descargar tus pasajes. Inténtalo de nuevo.'));
    } finally { setBusy(false); }
  }

  return <>
    <button type="button" disabled={busy} aria-busy={busy} onClick={() => void download()} className={className}>
      {busy ? <LoaderCircle aria-hidden="true" className="animate-spin" size={17} /> : <Download aria-hidden="true" size={17} />}
      {busy ? 'Descargando…' : 'Descargar pasajes'}
    </button>
    {error ? <p role="alert" className="w-full rounded-button border border-danger-600/30 bg-danger-50 p-3 text-sm text-danger-700">{error}</p> : null}
  </>;
}
