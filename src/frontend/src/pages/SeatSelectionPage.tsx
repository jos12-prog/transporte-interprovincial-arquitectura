import { ArrowLeft, Clock3 } from 'lucide-react';
import { useCallback, useEffect, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { createReservationHold, getTripSeatMap, TripSeatMap } from '@/api/reservations';
import { SeatLayoutView } from '@/components/seats/SeatLayoutView';
import { SeatLegend } from '@/components/seats/SeatLegend';
import { useAuth } from '@/auth/AuthContext';
import { formatPrice, type TripSearchResult } from '@/api/trips';
import { BookingSummary } from '@/components/passenger/BookingSummary';
import { CheckoutStepper } from '@/components/passenger/CheckoutStepper';
import { CheckoutTopBar } from '@/components/passenger/CheckoutTopBar';
import { useOutOfView } from '@/lib/useOutOfView';
import { EmptyState } from '@/components/passenger/EmptyState';
import { ErrorState } from '@/components/passenger/ErrorState';
import { formatVehicleName } from '@/lib/vehicleName';
import { saveHoldSession } from '@/lib/holdSession';
import { getTripContext } from '@/lib/tripContextSession';
import { userFacingMessage } from '@/lib/userFacingError';

function SeatMapSkeleton() {
  return (
    <div role="status" aria-label="Cargando mapa" className="relative mx-auto w-fit overflow-hidden rounded-2xl border-2 border-neutral-200 bg-neutral-50 p-5">
      <div className="grid grid-cols-4 gap-1">{Array.from({ length: 20 }, (_, index) => <span key={index} className={`h-11 w-11 rounded-t-xl rounded-b-md bg-neutral-200 sm:h-14 sm:w-14 ${index % 4 === 1 ? 'mr-6' : ''}`} />)}</div>
      <span aria-hidden="true" className="pointer-events-none absolute inset-0 bg-gradient-to-r from-transparent via-white/70 to-transparent motion-safe:animate-shimmer" />
    </div>
  );
}

export function SeatSelectionPage() {
  const { ref: stepperRef, outOfView: stepperOut } = useOutOfView();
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
    refreshMap(controller.signal).catch(reason => { if (!controller.signal.aborted) setError(userFacingMessage(reason, 'No pudimos cargar el mapa de asientos. Inténtalo de nuevo.')); })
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
      setError(userFacingMessage(reason, 'No pudimos retener tus asientos. Elige otros o inténtalo de nuevo.'));
      await refreshMap().catch(() => undefined);
    } finally { setBusy(false); }
  }

  const floorCount = Math.max(1, ...((seatMap?.seats ?? []).map(seat => seat.floor)));
  const heldSeatNumbers = (seatMap?.seats ?? []).filter(seat => seat.status === 'Held').map(seat => seat.number);
  const heldSingle = heldSeatNumbers.length === 1;
  const vehicleName = trip ? formatVehicleName(trip.vehicleDisplayName, trip.vehicleModelName) : '';
  const vehicleLabel = trip && trip.vehicleModelName && !vehicleName.toLocaleLowerCase().includes(trip.vehicleModelName.toLocaleLowerCase()) ? `${vehicleName} · ${trip.vehicleModelName}` : vehicleName;
  const capacity = seatMap?.seats.length ?? 0;
  const resultsLink = `/pasajero/resultados${search}`;
  const barTitle = selected.length === 0 ? 'Aún no eliges asientos' : `${selected.length} ${selected.length === 1 ? 'asiento seleccionado' : 'asientos seleccionados'}`;

  const backLink = <Link to={resultsLink} className="-ml-1 inline-flex min-h-11 items-center gap-2 rounded-button px-1 text-sm font-semibold text-primary-700 hover-fine:underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600"><ArrowLeft aria-hidden="true" size={18} />Volver a los horarios</Link>;

  return <>
    <CheckoutTopBar step={1} visible={stepperOut} back={backLink} />
    <section className="mx-auto max-w-container px-page-gutter pb-44 pt-6 sm:pt-10 lg:pb-10">
    {backLink}
    <div className="mt-5"><div ref={stepperRef} data-testid="checkout-stepper-sentinel" aria-hidden="true" className="h-px" /><CheckoutStepper step={1} stageSummaries={['Elige dónde viajar', 'Datos de cada viajero', 'Paga seguro con Mercado Pago', 'Descárgalo en PDF']} /></div>
    <div className="mt-6">
      <h1 className="font-display text-3xl font-extrabold tracking-tight text-neutral-900 sm:text-4xl">Elige tus asientos</h1>
      {trip ? <p className="mt-1 text-sm text-neutral-600">{trip.companyName} · {vehicleLabel} ({capacity || '—'} asientos)</p> : null}
    </div>
    {error ? <div className="mt-5"><ErrorState title={seatMap ? 'No pudimos retener tus asientos' : 'No pudimos cargar el mapa de asientos'} message={error} action={<Link to={resultsLink} className="inline-flex min-h-11 items-center rounded-button border border-neutral-200 bg-white px-4 text-sm font-semibold text-neutral-900 hover-fine:bg-neutral-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">Ver otros horarios</Link>} /></div> : null}
    <div className="mt-6 grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
      <section aria-label="Plano de asientos" className="grid min-w-0 gap-5 rounded-card border border-neutral-200 bg-white p-4 shadow-sm sm:p-6">
        {loading ? <SeatMapSkeleton /> : !seatMap?.seats.length ? <EmptyState title="No hay un mapa disponible para este viaje" description="Elige otro horario para seguir con tu compra." action={<Link to={resultsLink} className="inline-flex h-11 items-center rounded-button bg-primary-700 px-5 text-sm font-semibold text-white hover-fine:bg-primary-800 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">Volver a los horarios</Link>} /> : <>
          {floorCount > 1 ? <div role="tablist" aria-label="Piso del vehículo" className="mx-auto flex gap-1 rounded-button bg-neutral-50 p-1">{Array.from({ length: floorCount }, (_, index) => index + 1).map(floor => <button key={floor} type="button" role="tab" aria-selected={selectedFloor === floor} onClick={() => setSelectedFloor(floor)} className={`min-h-11 rounded-lg px-4 text-sm font-semibold transition-colors duration-fast ease-out focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600 ${selectedFloor === floor ? 'bg-white text-neutral-900 shadow-sm' : 'text-neutral-600 hover-fine:text-neutral-900'}`}>Piso {floor} · {seatMap.seats.filter(seat => seat.floor === floor).length}</button>)}</div> : null}
          <div className="max-w-full overflow-x-auto pb-1 pt-2 [scrollbar-width:thin]"><SeatLayoutView seats={seatMap.seats} mode="select" selectedNumbers={selected} onSeatToggle={toggleSeat} floor={floorCount > 1 ? selectedFloor : undefined} floorCount={floorCount} ariaLabel="Mapa de asientos" /></div>
        </>}
        <SeatLegend />
        {heldSeatNumbers.length ? <p role="status" className="flex w-full items-start gap-3 rounded-button border border-accent-600/40 bg-accent-50 p-4 text-sm text-neutral-900"><Clock3 aria-hidden="true" className="mt-0.5 shrink-0 text-accent-600" size={18} /><span>{heldSingle ? 'El asiento' : 'Los asientos'} {heldSeatNumbers.join(' y ')} {heldSingle ? 'está' : 'están'} <b>{heldSingle ? 'retenido' : 'retenidos'}</b>: otra persona {heldSingle ? 'lo' : 'los'} está pagando. Si no completa el pago, {heldSingle ? 'se libera' : 'se liberan'} y podrás elegir{heldSingle ? 'lo' : 'los'}.</span></p> : null}
      </section>
      <BookingSummary
        trip={trip}
        lines={selected.map(number => ({ key: String(number), label: `Asiento ${number}`, value: trip ? formatPrice(trip.price, trip.currency) : undefined }))}
        barTitle={barTitle}
        total={trip ? formatPrice(selected.length * trip.price, trip.currency) : 'Precio no disponible'}
        note="Al continuar, tus asientos quedan retenidos 10 minutos para que completes el pago."
        notice={selected.length === 10 ? <p>Alcanzaste el máximo de 10 asientos por retención.</p> : null}
        action={{ label: 'Continuar', busyLabel: 'Procesando…', busy, disabled: loading || selected.length === 0, onClick: () => void submitHold() }}
      />
    </div>
  </section></>;
}
