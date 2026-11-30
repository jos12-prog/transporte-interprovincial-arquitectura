import { useEffect, useMemo, useState } from 'react';
import { Search, Ticket } from 'lucide-react';
import { Link, useNavigate } from 'react-router-dom';
import { getMyReservations, type PassengerReservationSummary } from '@/api/reservations';
import { formatLimaTime } from '@/api/trips';
import { useAuth } from '@/auth/AuthContext';
import { formatLimaDateTile, formatLimaTripDateTime } from '@/lib/format';

type TripTab = 'upcoming' | 'past' | 'cancelled';

function PassengerReservationBadge({ status }: { status: string }) {
  if (status === 'Confirmed') return <span className="inline-flex items-center gap-1.5 rounded-pill bg-green-100 px-3 py-1 text-xs font-semibold text-green-800"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-green-700" />Confirmado</span>;
  if (status === 'Held') return <span className="inline-flex items-center gap-1.5 rounded-pill bg-amber-100 px-3 py-1 text-xs font-semibold text-amber-900"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-amber-700" />Pendiente de pago</span>;
  if (status === 'Expired') return <span className="inline-flex items-center gap-1.5 rounded-pill bg-neutral-100 px-3 py-1 text-xs font-semibold text-neutral-700"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-neutral-500" />Expirado</span>;
  return <span className="inline-flex items-center gap-1.5 rounded-pill bg-red-100 px-3 py-1 text-xs font-semibold text-red-800"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-red-700" />Cancelado</span>;
}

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
      .catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudieron cargar tus viajes.'); })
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
  return <section className="mx-auto max-w-5xl px-page-gutter py-8 sm:py-12">
    <div className="flex flex-wrap items-end justify-between gap-4"><div><h1 className="font-display text-3xl font-extrabold">Mis viajes</h1><p className="mt-2 text-sm text-neutral-600">Revisa tus pasajes y reservas.</p></div><Link to="/pasajero" className="inline-flex items-center gap-2 rounded-button bg-primary-700 px-4 py-2.5 text-sm font-semibold text-white"><Search aria-hidden="true" size={16} />Buscar viaje</Link></div>
    <div role="tablist" aria-label="Mis viajes" className="mt-7 flex gap-2 border-b border-neutral-200">{([['upcoming', 'Próximos'], ['past', 'Pasados'], ['cancelled', 'Cancelados']] as const).map(([key, label]) => <button key={key} role="tab" aria-selected={tab === key} onClick={() => setTab(key)} className={`border-b-2 px-4 py-3 text-sm font-semibold ${tab === key ? 'border-primary-600 text-primary-700' : 'border-transparent text-neutral-600'}`}>{label}<span className="ml-2 rounded-pill bg-neutral-100 px-2 py-0.5 text-xs">{groups[key].length}</span></button>)}</div>
    {error ? <p role="alert" className="mt-5 rounded-card bg-danger-50 p-4 text-sm text-danger-700">{error}</p> : null}
    {loading ? <p role="status" className="mt-6 text-sm text-neutral-600">Cargando tus viajes…</p> : activeRows.length === 0 ? <div className="mt-6 rounded-card border border-neutral-200 bg-white p-10 text-center"><Ticket className="mx-auto text-neutral-400" size={32} /><h2 className="mt-3 font-semibold">{tab === 'cancelled' ? 'No tienes viajes cancelados' : tab === 'past' ? 'Aún no tienes viajes pasados' : 'No tienes viajes próximos'}</h2><p className="mt-1 text-sm text-neutral-600">Cuando tengas una reserva, aparecerá aquí.</p></div> : <div className="mt-5 space-y-3">{activeRows.map(reservation => {
      const tickets = reservation.tickets.filter(ticket => ticket.ticketCode);
      const isExpiredHold = reservation.status === 'Held' && !!reservation.expiresAtUtc && Date.parse(reservation.expiresAtUtc) <= now;
      const secondsLeft = reservation.expiresAtUtc ? Math.max(0, Math.ceil((Date.parse(reservation.expiresAtUtc) - now) / 1000)) : 0;
      const timerLabel = `${Math.floor(secondsLeft / 60).toString().padStart(2, '0')}:${(secondsLeft % 60).toString().padStart(2, '0')}`;
      const resume = () => navigate(`/pasajero/reservas/${reservation.reservationId}/pago`, { state: {
        hold: { reservationId: reservation.reservationId, holdToken: '', expiresAtUtc: reservation.expiresAtUtc ?? new Date().toISOString(), seatNumbers: reservation.tickets.map(ticket => ticket.seatNumber) },
        trip: { tripId: reservation.tripId, companyId: '', companyName: reservation.companyName ?? '', agencyId: '', agencyName: reservation.agencyName ?? '', agencyCity: reservation.agencyCity ?? '', origin: reservation.origin ?? '', destination: reservation.destination ?? '', departureAtUtc: reservation.departureAtUtc ?? new Date().toISOString(), arrivalAtUtc: reservation.arrivalAtUtc ?? reservation.departureAtUtc ?? new Date().toISOString(), vehicleModelName: reservation.vehicleModelName ?? '', vehicleDisplayName: reservation.vehicleName ?? '', price: reservation.price ?? 0, currency: 'PEN', availableSeats: 0 },
        passengers: [], contact: { email: '', firstName: session?.user.fullName ?? '', lastName: '' },
      } });
      const dateTile = reservation.departureAtUtc ? formatLimaDateTile(reservation.departureAtUtc) : null;
      return <article key={reservation.reservationId} className="grid gap-4 rounded-card border border-neutral-200 bg-white p-5 shadow-sm sm:grid-cols-[60px_minmax(0,1fr)_auto] sm:items-center">{dateTile ? <div aria-label={formatLimaTripDateTime(reservation.departureAtUtc!)} className="grid justify-items-center gap-0.5 rounded-xl bg-primary-50 px-2 py-2 text-primary-800"><span className="text-[10px] font-semibold tracking-wide">{dateTile.month}</span><b className="font-display text-2xl leading-none">{dateTile.day}</b><span className="text-xs">{dateTile.weekday}</span></div> : <div aria-hidden="true" className="hidden sm:block" />}<div className="min-w-0"><div className="flex flex-wrap items-center gap-2"><h2 className="font-display text-lg font-bold">{reservation.origin || 'Viaje'} → {reservation.destination || 'Destino'}</h2><PassengerReservationBadge status={isExpiredHold ? 'Expired' : reservation.status} />{reservation.status === 'Held' && !isExpiredHold ? <span role="timer" className="rounded-pill bg-amber-100 px-3 py-1 text-xs font-semibold text-amber-900">{timerLabel}</span> : null}</div><p className="mt-1 truncate text-sm text-neutral-600">{reservation.departureAtUtc ? formatLimaTime(reservation.departureAtUtc) : '—'} · {reservation.companyName ?? 'Empresa'} · Asientos {reservation.tickets.map(ticket => ticket.seatNumber).join(' y ') || '—'}{tickets.length ? ` · ${tickets.map(item => item.ticketCode).join(' · ')}` : ''}</p></div><div className="flex flex-wrap gap-2">{reservation.status === 'Held' && !isExpiredHold ? <button type="button" onClick={resume} className="rounded-button bg-primary-700 px-4 py-2 text-sm font-semibold text-white">Completar pago</button> : reservation.status === 'Confirmed' ? <Link to={`/pasajero/reservas/${reservation.reservationId}/emitido`} className="rounded-button border border-primary-700 px-4 py-2 text-sm font-semibold text-primary-700">Ver pasaje</Link> : null}</div></article>;
    })}</div>}
  </section>;
}
