import { useEffect, useMemo, useState } from 'react';
import { Search, Ticket } from 'lucide-react';
import { Link, useNavigate } from 'react-router-dom';
import { getMyReservations, type PassengerReservationSummary } from '@/api/reservations';
import { formatLimaTime } from '@/api/trips';
import { useAuth } from '@/auth/AuthContext';
import { DownloadTicketsButton } from '@/components/passenger/DownloadTicketsButton';
import { EmptyState } from '@/components/passenger/EmptyState';
import { ErrorState } from '@/components/passenger/ErrorState';
import { formatHoldRemaining } from '@/components/passenger/HoldCountdown';
import { RouteLine } from '@/components/passenger/RouteLine';
import { formatSeatList } from '@/lib/ticketDownloads';
import { formatLimaDateTile, formatLimaTripDateTime, formatTripDuration } from '@/lib/format';
import { userFacingMessage } from '@/lib/userFacingError';

type TripTab = 'upcoming' | 'past' | 'cancelled';

const focusRing = 'focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600';
const badgeBase = 'inline-flex items-center gap-1.5 rounded-pill px-3 py-1 text-xs font-semibold';

function PassengerReservationBadge({ status }: { status: string }) {
  if (status === 'Confirmed') return <span className={`${badgeBase} bg-success-100 text-primary-900`}><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-success-600" />Confirmado</span>;
  if (status === 'Held') return <span className={`${badgeBase} bg-accent-100 text-neutral-900`}><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-accent-600" />Pendiente de pago</span>;
  if (status === 'Expired') return <span className={`${badgeBase} bg-neutral-50 text-neutral-700 ring-1 ring-neutral-200`}><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-neutral-500" />Expirado</span>;
  return <span className={`${badgeBase} bg-danger-50 text-danger-700`}><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-danger-600" />Cancelado</span>;
}

function TripTicketSkeleton() {
  const bar = 'rounded bg-neutral-200';
  return (
    <div aria-hidden="true" className="relative min-h-[148px] overflow-hidden rounded-card border border-neutral-200 bg-white p-5 sm:min-h-[120px]">
      <div className="flex gap-4"><span className="h-20 w-16 rounded-button bg-neutral-200" /><div className="flex-1 space-y-3 pt-1"><span className={`block h-5 w-48 max-w-full ${bar}`} /><span className={`block h-4 w-full ${bar}`} /><span className={`block h-3.5 w-32 ${bar}`} /></div></div>
      <span className="pointer-events-none absolute inset-0 bg-gradient-to-r from-transparent via-white/70 to-transparent motion-safe:animate-shimmer" />
    </div>
  );
}

const emptyCopy: Record<TripTab, { title: string; description: string }> = {
  upcoming: { title: 'No tienes viajes próximos', description: 'Busca tu viaje, elige tus asientos y tu pasaje aparecerá aquí.' },
  past: { title: 'Aún no tienes viajes pasados', description: 'Los viajes que ya hiciste se guardan aquí.' },
  cancelled: { title: 'No tienes viajes cancelados', description: 'Las reservas canceladas o que vencieron sin pago aparecerán aquí.' },
};

export function PassengerTripsPage() {
  const { session } = useAuth();
  const navigate = useNavigate();
  const [rows, setRows] = useState<PassengerReservationSummary[]>([]);
  const [tab, setTab] = useState<TripTab>('upcoming');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [now, setNow] = useState(Date.now());

  useEffect(() => {
    if (!session) return;
    let active = true;
    getMyReservations(session.accessToken).then(value => { if (active) setRows(value); })
      .catch(reason => { if (active) setError(userFacingMessage(reason, 'No pudimos cargar tus viajes. Inténtalo de nuevo.')); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [session]);

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, []);

  const groups = useMemo(() => ({
    upcoming: rows.filter(item => (item.status === 'Held' && (!item.expiresAtUtc || new Date(item.expiresAtUtc).getTime() > now)) || (item.status === 'Confirmed' && item.departureAtUtc && new Date(item.departureAtUtc).getTime() >= now)),
    past: rows.filter(item => item.status === 'Confirmed' && item.departureAtUtc && new Date(item.departureAtUtc).getTime() < now),
    cancelled: rows.filter(item => ['Cancelled', 'Expired'].includes(item.status) || (item.status === 'Held' && !!item.expiresAtUtc && new Date(item.expiresAtUtc).getTime() <= now)),
  }), [rows, now]);

  const activeRows = groups[tab];
  const tabs = [['upcoming', 'Próximos'], ['past', 'Pasados'], ['cancelled', 'Cancelados']] as const;
  return <section className="mx-auto max-w-4xl px-page-gutter py-8 sm:py-12">
    <div className="flex flex-wrap items-end justify-between gap-4"><div><h1 className="font-display text-3xl font-extrabold tracking-tight text-neutral-900 sm:text-4xl">Mis viajes</h1><p className="mt-2 text-sm text-neutral-600">Revisa tus pasajes y reservas.</p></div><Link to="/pasajero" className={`inline-flex h-11 items-center gap-2 rounded-button bg-primary-700 px-5 text-sm font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-800 active:scale-[.97] ${focusRing}`}><Search aria-hidden="true" size={16} />Buscar viaje</Link></div>
    <div role="tablist" aria-label="Mis viajes" className="mt-7 grid grid-cols-3 border-b border-neutral-200">{tabs.map(([key, label]) => <button key={key} id={`tab-${key}`} role="tab" type="button" aria-selected={tab === key} aria-controls="panel-viajes" onClick={() => setTab(key)} className={`inline-flex min-h-11 min-w-0 flex-col items-center justify-center gap-0.5 border-b-2 px-1 py-1.5 text-sm font-semibold transition-colors duration-fast ease-out sm:flex-row sm:gap-2 sm:px-4 ${focusRing} ${tab === key ? 'border-primary-600 text-primary-800' : 'border-transparent text-neutral-600 hover-fine:text-neutral-900'}`}><span>{label}</span><span className={`rounded-pill px-2 py-0.5 text-xs tabular-nums ${tab === key ? 'bg-primary-100 text-primary-800' : 'bg-neutral-50 text-neutral-600'}`}>{groups[key].length}</span></button>)}</div>
    <div id="panel-viajes" role="tabpanel" aria-labelledby={`tab-${tab}`}>
      {error ? <div className="mt-5"><ErrorState title="No pudimos cargar tus viajes" message={`${error} Actualiza la página para intentarlo de nuevo.`} /></div> : null}
      {loading ? <div role="status" aria-label="Cargando tus viajes" className="mt-5 space-y-3"><TripTicketSkeleton /><TripTicketSkeleton /></div> : activeRows.length === 0 && !error ? <div className="mt-6"><EmptyState icon={<Ticket size={28} strokeWidth={1.75} />} title={emptyCopy[tab].title} description={emptyCopy[tab].description} action={<Link to="/pasajero" className={`inline-flex h-11 items-center gap-2 rounded-button bg-primary-700 px-5 text-sm font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-800 active:scale-[.97] ${focusRing}`}>Buscar pasajes</Link>} /></div> : <div className="mt-5 space-y-3">{activeRows.map(reservation => {
        const tickets = reservation.tickets.filter(ticket => ticket.ticketCode);
        const isExpiredHold = reservation.status === 'Held' && !!reservation.expiresAtUtc && Date.parse(reservation.expiresAtUtc) <= now;
        const timerLabel = reservation.expiresAtUtc ? formatHoldRemaining(reservation.expiresAtUtc, now) : '--:--';
        const seatsText = reservation.tickets.length ? formatSeatList(reservation.tickets.map(ticket => ticket.seatNumber)) : 'Asientos —';
        const resume = () => navigate(`/pasajero/reservas/${reservation.reservationId}/pago`, { state: {
          hold: { reservationId: reservation.reservationId, holdToken: '', expiresAtUtc: reservation.expiresAtUtc ?? new Date().toISOString(), seatNumbers: reservation.tickets.map(ticket => ticket.seatNumber) },
          trip: { tripId: reservation.tripId, companyId: '', companyName: reservation.companyName ?? '', agencyId: '', agencyName: reservation.agencyName ?? '', agencyCity: reservation.agencyCity ?? '', origin: reservation.origin ?? '', destination: reservation.destination ?? '', departureAtUtc: reservation.departureAtUtc ?? new Date().toISOString(), arrivalAtUtc: reservation.arrivalAtUtc ?? reservation.departureAtUtc ?? new Date().toISOString(), vehicleModelName: reservation.vehicleModelName ?? '', vehicleDisplayName: reservation.vehicleName ?? '', price: reservation.price ?? 0, currency: 'PEN', availableSeats: 0 },
          passengers: [], contact: { email: '', firstName: session?.user.fullName ?? '', lastName: '' },
        } });
        const dateTile = reservation.departureAtUtc ? formatLimaDateTile(reservation.departureAtUtc) : null;
        const muted = tab === 'cancelled';
        return <article key={reservation.reservationId} className={`grid overflow-hidden rounded-card border bg-white sm:grid-cols-[84px_minmax(0,1fr)_auto] ${muted ? 'border-neutral-200' : 'border-neutral-200 shadow-sm'}`}>
          {dateTile ? <div aria-label={formatLimaTripDateTime(reservation.departureAtUtc!)} className={`flex items-center justify-center gap-3 border-b border-dashed border-neutral-300 px-4 py-3 sm:flex-col sm:gap-0.5 sm:border-b-0 sm:border-r ${muted ? 'bg-neutral-50 text-neutral-600' : 'bg-primary-50 text-primary-800'}`}><span className="text-xs font-semibold">{dateTile.month}</span><b className="font-display text-3xl leading-none tabular-nums">{dateTile.day}</b><span className="text-xs">{dateTile.weekday}</span></div> : <div aria-hidden="true" className="hidden border-r border-dashed border-neutral-300 bg-neutral-50 sm:block" />}
          <div className="min-w-0 p-4 sm:p-5">
            <div className="flex flex-wrap items-center gap-2"><h2 className="font-display text-lg font-bold text-neutral-900">{reservation.origin || 'Viaje'} → {reservation.destination || 'Destino'}</h2><PassengerReservationBadge status={isExpiredHold ? 'Expired' : reservation.status} />{reservation.status === 'Held' && !isExpiredHold ? <span role="timer" aria-label={`Tiempo para pagar: ${timerLabel}`} className="inline-flex items-center rounded-pill bg-primary-50 px-3 py-1 text-xs font-semibold tabular-nums text-primary-800">{timerLabel}</span> : null}</div>
            {reservation.departureAtUtc ? <div className="mt-3 grid max-w-md grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-3"><p className="font-display text-xl font-extrabold leading-none tabular-nums text-neutral-900">{formatLimaTime(reservation.departureAtUtc)}</p>{reservation.arrivalAtUtc ? <><RouteLine label={formatTripDuration(reservation.departureAtUtc, reservation.arrivalAtUtc)} /><p className="font-display text-xl font-extrabold leading-none tabular-nums text-neutral-900">{formatLimaTime(reservation.arrivalAtUtc)}</p></> : null}</div> : null}
            <p className="mt-3 text-sm text-neutral-600">{reservation.companyName ? <>{reservation.companyName} · </> : null}{seatsText}</p>
            {tickets.length ? <p className="mt-0.5 text-sm tabular-nums text-neutral-600">Pasaje {tickets.map(item => item.ticketCode).join(' · ')}</p> : null}
          </div>
          {reservation.status === 'Held' && !isExpiredHold ? <div className="flex items-center border-t border-dashed border-neutral-300 p-4 sm:border-l sm:border-t-0 sm:p-5"><button type="button" onClick={resume} className={`h-11 w-full rounded-button bg-accent-500 px-5 text-sm font-bold text-neutral-900 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-accent-600 active:scale-[.97] sm:w-auto ${focusRing}`}>Completar pago</button></div>
            : reservation.status === 'Confirmed' ? <div className="flex flex-col justify-center gap-2 border-t border-dashed border-neutral-300 p-4 sm:border-l sm:border-t-0 sm:p-5"><Link to={`/pasajero/reservas/${reservation.reservationId}/emitido`} className={`inline-flex h-11 w-full items-center justify-center rounded-button border border-primary-700 bg-primary-700 px-5 text-sm font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-800 active:scale-[.97] sm:w-auto ${focusRing}`}>Ver pasaje</Link>{tickets.length > 0 && session ? <DownloadTicketsButton reservationId={reservation.reservationId} tickets={tickets} accessToken={session.accessToken} className={`inline-flex h-11 w-full items-center justify-center gap-2 rounded-button border border-primary-700 bg-white px-5 text-sm font-semibold text-primary-700 transition-[transform,background-color] duration-press ease-brand-out enabled:hover-fine:bg-primary-50 enabled:active:scale-[.97] disabled:opacity-50 sm:w-auto ${focusRing}`} /> : null}</div> : null}
        </article>;
      })}</div>}
    </div>
  </section>;
}
