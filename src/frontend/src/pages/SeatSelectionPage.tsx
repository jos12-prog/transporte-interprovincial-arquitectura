import { ArrowLeft, Check, Clock3, LoaderCircle } from 'lucide-react';
import { useCallback, useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { createReservationHold, getTripSeatMap, TripSeatMap } from '@/api/reservations';
import { SeatLayoutView } from '@/components/seats/SeatLayoutView';
import { useAuth } from '@/auth/AuthContext';
import { formatPrice, type TripSearchResult } from '@/api/trips';
import { CheckoutStepper } from '@/components/passenger/CheckoutStepper';
import { formatVehicleName } from '@/lib/vehicleName';
import { formatLimaTripDateTime } from '@/lib/format';
import { saveHoldSession } from '@/lib/holdSession';
import { getTripContext } from '@/lib/tripContextSession';

export function SeatSelectionPage() {
  const { tripId = '' } = useParams();
  const { session } = useAuth();
  const location = useLocation();
  const navigation = location.state as { trip?: TripSearchResult; search?: string } | null;
  const savedContext = getTripContext(tripId);
  const trip = navigation?.trip ?? savedContext?.trip;
  const search = navigation?.search ?? savedContext?.search ?? location.search;
  const [seatMap, setSeatMap] = useState<TripSeatMap | null>(null);
  const [selected, setSelected] = useState<number[]>([]);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [selectedFloor, setSelectedFloor] = useState(1);
  const navigate = useNavigate();

  const refreshMap = useCallback(async (signal?: AbortSignal) => {
    if (!tripId) return;
    setSeatMap(await getTripSeatMap(tripId, session?.accessToken, signal));
  }, [tripId, session?.accessToken]);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    refreshMap(controller.signal).catch(reason => { if (!controller.signal.aborted) setError(reason instanceof Error ? reason.message : 'No pudimos cargar el mapa de asientos.'); })
      .finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [refreshMap]);
  useEffect(() => {
    const timer = window.setInterval(() => { void refreshMap().catch(() => undefined); }, 15_000);
    return () => window.clearInterval(timer);
  }, [refreshMap]);

  function toggleSeat(number: number) {
    setSelected(current => current.includes(number) ? current.filter(item => item !== number) : current.length < 10 ? [...current, number].sort((a, b) => a - b) : current);
  }

  async function submitHold() {
    if (!seatMap || selected.length === 0) return;
    setBusy(true);
    setError(null);
    try {
      const selectedIds = seatMap.seats.filter(seat => selected.includes(seat.number)).map(seat => seat.tripSeatId);
      const result = await createReservationHold(tripId, selectedIds, session?.accessToken);
      saveHoldSession(result.reservationId, result.holdToken);
      navigate(`/pasajero/reservas/${result.reservationId}/pasajeros`, { state: { hold: { ...result, seatNumbers: [...selected] }, trip, search } });
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'No pudimos retener esos asientos.');
      await refreshMap().catch(() => undefined);
    } finally { setBusy(false); }
  }

  const floorCount = Math.max(1, ...((seatMap?.seats ?? []).map(seat => seat.floor)));
  const heldSeatNumbers = (seatMap?.seats ?? []).filter(seat => seat.status === 'Held').map(seat => seat.number);
  const vehicleName = trip ? formatVehicleName(trip.vehicleDisplayName, trip.vehicleModelName) : '';
  const vehicleLabel = trip && trip.vehicleModelName && !vehicleName.toLocaleLowerCase().includes(trip.vehicleModelName.toLocaleLowerCase()) ? `${vehicleName} · ${trip.vehicleModelName}` : vehicleName;
  const capacity = seatMap?.seats.length ?? 0;
  const selectedDescription = selected.length ? `Asientos ${selected.join(' y ')}` : 'Aún no eliges asientos';

  return <section className="mx-auto max-w-container px-page-gutter py-6 sm:py-10">
    <Link to={`/pasajero/resultados${search}`} className="inline-flex items-center gap-2 text-sm font-semibold text-primary-700 hover:underline"><ArrowLeft aria-hidden="true" size={18} />Volver a los horarios</Link>
    <div className="mt-5"><CheckoutStepper step={1} stageSummaries={['Elige dónde viajar', 'Datos de cada viajero', 'Paga seguro con Mercado Pago', 'Descárgalo en PDF']} /></div>
    <div className="mt-6"><h1 className="font-display text-3xl font-extrabold text-neutral-900">Elige tus asientos</h1>{trip ? <p className="mt-1 text-sm text-neutral-600">{trip.origin} {formatLimaTripDateTime(trip.departureAtUtc).split(' · ')[1]} → {trip.destination} {formatLimaTripDateTime(trip.arrivalAtUtc).split(' · ')[1]} · {trip.companyName} · {vehicleLabel} ({capacity || '—'} asientos)</p> : null}</div>
    {error ? <p role="alert" className="mt-5 rounded-card border border-red-200 bg-red-50 p-4 text-sm text-danger-600">{error}</p> : null}
    <div className="mt-6 grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
      <section aria-label="Plano de asientos" className="grid justify-items-center gap-5 rounded-card border border-neutral-200 bg-white p-4 shadow-sm sm:p-6">
        {loading ? <div role="status" aria-label="Cargando mapa" className="flex justify-center py-16"><LoaderCircle className="animate-spin text-primary-600" /></div> : !seatMap?.seats.length ? <p className="py-12 text-center text-neutral-600">No hay un mapa disponible para este viaje.</p> : <>
          {floorCount > 1 ? <div role="tablist" aria-label="Piso del vehículo" className="mb-1 flex gap-1 rounded-xl bg-neutral-100 p-1">{Array.from({ length: floorCount }, (_, index) => index + 1).map(floor => <button key={floor} type="button" role="tab" aria-selected={selectedFloor === floor} onClick={() => setSelectedFloor(floor)} className={`rounded-lg px-4 py-2 text-sm font-semibold ${selectedFloor === floor ? 'bg-white text-neutral-900 shadow-sm' : 'text-neutral-600'}`}>Piso {floor} · {seatMap.seats.filter(seat => seat.floor === floor).length}</button>)}</div> : null}
          <SeatLayoutView seats={seatMap.seats} mode="select" selectedNumbers={selected} onSeatToggle={toggleSeat} floor={floorCount > 1 ? selectedFloor : undefined} floorCount={floorCount} ariaLabel="Mapa de asientos" />
        </>}
        <ul aria-label="Leyenda de asientos" className="grid w-full gap-2 sm:grid-cols-2 xl:grid-cols-4 text-xs">
          <li className="flex items-center gap-3 rounded-xl border border-neutral-200 p-3"><span className="grid h-8 w-8 shrink-0 place-items-center rounded-md border-2 border-primary-700 bg-white text-[9px] text-primary-700">12</span><span><b className="block">Libre</b><span className="text-neutral-500">Tócalo para elegirlo</span></span></li>
          <li className="flex items-center gap-3 rounded-xl border border-emerald-200 bg-emerald-50 p-3"><span className="relative grid h-8 w-8 shrink-0 place-items-center rounded-md bg-primary-800 text-[9px] text-white">12<Check className="absolute -right-1 -top-1 rounded-full bg-white text-primary-700" size={13} /></span><span><b className="block">Tu selección</b><span className="text-neutral-500">Asientos que estás comprando</span></span></li>
          <li className="flex items-center gap-3 rounded-xl border border-amber-200 bg-amber-50 p-3"><span className="relative grid h-8 w-8 shrink-0 place-items-center rounded-md border-2 border-dashed border-accent-500 bg-accent-100 text-[9px]">12<Clock3 className="absolute -right-1 -top-1 rounded-full bg-white text-amber-700" size={13} /></span><span><b className="block">Pendiente de pago</b><span className="text-neutral-500">Alguien lo está pagando · se libera en 10 min</span></span></li>
          <li className="flex items-center gap-3 rounded-xl border border-neutral-200 bg-neutral-50 p-3"><span className="grid h-8 w-8 shrink-0 place-items-center rounded-md bg-neutral-200 text-[9px] text-neutral-500">12</span><span><b className="block">Ocupado</b><span className="text-neutral-500">Ya pagado, no disponible</span></span></li>
        </ul>
        {heldSeatNumbers.length ? <p role="status" className="flex w-full items-start gap-3 rounded-xl border border-amber-300 bg-amber-50 p-4 text-sm text-amber-900"><Clock3 className="mt-0.5 shrink-0" size={18} /><span>Los asientos {heldSeatNumbers.join(' y ')} están <b>pendientes de pago</b>: otra persona los está pagando. Si no paga en 10 min, se liberan y podrás elegirlos.</span></p> : null}
      </section>
      <aside className="hidden lg:block lg:sticky lg:top-6">
        <div className="rounded-card border border-neutral-200 bg-white p-5 shadow-sm">
          <h2 className="text-xs font-semibold uppercase tracking-[.08em] text-neutral-500">Tu viaje</h2>
          {trip ? <><h3 className="mt-2 font-display text-lg font-bold text-neutral-900">{trip.origin} → {trip.destination}</h3><p className="mt-1 text-sm text-neutral-600">{formatLimaTripDateTime(trip.departureAtUtc)} · {formatLimaTripDateTime(trip.arrivalAtUtc).split(' · ')[1]} · {vehicleLabel}</p><p className="mt-1 text-sm text-neutral-600">{trip.companyName} · {trip.agencyName || trip.agencyCity}</p></> : null}
          <hr className="my-4 border-neutral-200" />
          <div className="space-y-3">{selected.length ? selected.map(number => <div key={number} className="flex items-center justify-between text-sm"><span className="text-neutral-600">Asiento {number}</span><span>{trip ? formatPrice(trip.price, trip.currency) : ''}</span></div>) : <p className="text-sm text-neutral-500">{selectedDescription}</p>}</div>
          <hr className="my-4 border-neutral-200" />
          <div className="flex items-center justify-between"><b>Total</b><b className="font-display text-2xl font-extrabold">{trip ? formatPrice(selected.length * trip.price, trip.currency) : 'Precio no disponible'}</b></div>
          <p className="mt-4 text-xs text-neutral-600">Al continuar, tus asientos quedan retenidos 10 minutos para que completes el pago.</p>
          <button type="button" onClick={submitHold} disabled={busy || loading || selected.length === 0} className="mt-3 h-12 w-full rounded-button bg-primary-600 px-4 font-semibold text-white hover:bg-primary-700 disabled:cursor-not-allowed disabled:opacity-50">{busy ? 'Procesando…' : 'Continuar →'}</button>
        </div>
      </aside>
    </div>
    <div className="fixed inset-x-0 bottom-[68px] z-20 border-t border-neutral-200 bg-white/95 px-page-gutter py-3 shadow-lg backdrop-blur lg:hidden"><div className="mx-auto flex max-w-container items-center justify-between gap-3"><div className="min-w-0"><p className="truncate text-sm font-semibold">{selected.length} {selected.length === 1 ? 'asiento' : 'asientos'} seleccionados</p><p className="text-xs text-neutral-600">{trip ? formatPrice(selected.length * trip.price, trip.currency) : ''}</p>{selected.length === 10 ? <p className="text-xs text-neutral-600">Alcanzaste el máximo de 10 asientos por retención.</p> : null}</div><button type="button" onClick={submitHold} disabled={busy || loading || selected.length === 0} className="h-11 shrink-0 rounded-button bg-primary-600 px-4 text-sm font-semibold text-white disabled:opacity-50">{busy ? 'Procesando…' : 'Continuar →'}</button></div></div>
  </section>;
}
