import { useEffect, useRef, useState, type FormEvent } from 'react';
import { ArrowLeft, BusFront, Check, Clock3, Download, LoaderCircle, LockKeyhole, ShieldCheck, UserRound, UsersRound } from 'lucide-react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { downloadPassengerTicketPdf, getMyReservations, getPassengerTicketQrSvg, releaseReservationHold, updateReservationPassengers, type CheckoutPassenger, type PassengerReservationSummary } from '@/api/reservations';
import type { TripSearchResult } from '@/api/trips';
import { formatLimaTime } from '@/api/trips';
import { useAuth } from '@/auth/AuthContext';
import { getPaymentCheckoutConfiguration, startOnlinePayment, type PaymentCheckoutConfiguration } from '@/api/onlinePayments';
import { mountMercadoPagoCardPayment, type MercadoPagoBrickController } from '@/lib/mercadoPagoBrick';
import { CheckoutStepper } from '@/components/passenger/CheckoutStepper';
import { formatVehicleName } from '@/lib/vehicleName';
import { formatLimaDate, formatTripDuration } from '@/lib/format';
import { clearHoldSession, getHoldSession } from '@/lib/holdSession';
import { clearTripContext, getTripContext } from '@/lib/tripContextSession';

interface CheckoutNavigationState {
  hold?: { reservationId: string; holdToken: string; expiresAtUtc: string; seatNumbers: number[] };
  trip?: TripSearchResult;
  search?: string;
}

function checkoutStateFromReservation(reservation: PassengerReservationSummary): PaymentNavigationState {
  const seatNumbers = reservation.tickets.map(ticket => ticket.seatNumber);
  return {
    hold: { reservationId: reservation.reservationId, holdToken: getHoldSession(reservation.reservationId), expiresAtUtc: reservation.expiresAtUtc ?? reservation.createdAtUtc, seatNumbers },
    trip: {
      tripId: reservation.tripId, companyId: '', companyName: reservation.companyName ?? '', agencyId: '',
      agencyName: reservation.agencyName ?? '', agencyCity: reservation.agencyCity ?? '',
      origin: reservation.origin ?? '', destination: reservation.destination ?? '',
      departureAtUtc: reservation.departureAtUtc ?? reservation.createdAtUtc,
      arrivalAtUtc: reservation.arrivalAtUtc ?? reservation.departureAtUtc ?? reservation.createdAtUtc,
      vehicleModelName: reservation.vehicleModelName ?? '', vehicleDisplayName: reservation.vehicleName ?? '',
      price: reservation.price ?? 0, currency: 'PEN', availableSeats: 0,
    },
    passengers: reservation.tickets.map(ticket => ({
      reservationSeatId: ticket.reservationSeatId,
      documentType: ticket.documentType ?? 'Dni',
      documentNumber: ticket.documentNumber ?? '',
      firstNames: ticket.firstNames ?? '',
      lastNames: ticket.lastNames ?? '',
    })),
    contact: { email: reservation.contactEmail ?? '', firstName: reservation.tickets[0]?.firstNames ?? '', lastName: reservation.tickets[0]?.lastNames ?? '' },
  };
}

function countdown(expiresAtUtc: string, now: number) {
  const seconds = Math.max(0, Math.ceil((new Date(expiresAtUtc).getTime() - now) / 1000));
  return `${Math.floor(seconds / 60).toString().padStart(2, '0')}:${(seconds % 60).toString().padStart(2, '0')}`;
}

function cityCode(city: string) {
  const codes: Record<string, string> = { Ayacucho: 'AYC', Lima: 'LIM', Huanta: 'HUA', Puquio: 'PUQ', 'San Miguel': 'SMI' };
  return codes[city] ?? city.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-zA-Z]/g, '').slice(0, 3).toUpperCase();
}

export function PassengerDetailsPage() {
  const { reservationId = '' } = useParams();
  const location = useLocation();
  const initialState = location.state as CheckoutNavigationState | null;
  const { session } = useAuth();
  const navigate = useNavigate();
  const [restoredState, setRestoredState] = useState<CheckoutNavigationState | null>(null);
  const [restoring, setRestoring] = useState(!initialState?.hold || !initialState.trip);
  const state = initialState?.hold && initialState.trip ? initialState : restoredState;
  const hold = state?.hold;
  const trip = state?.trip;
  const [reservation, setReservation] = useState<PassengerReservationSummary | null>(null);
  const [now, setNow] = useState(Date.now());
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [onePassengerForAll, setOnePassengerForAll] = useState(false);
  const [useMyDetails, setUseMyDetails] = useState(false);
  const [passengerNames, setPassengerNames] = useState<Record<number, string>>({});
  const [passengerLastNames, setPassengerLastNames] = useState<Record<number, string>>({});
  const [passengerDocumentNumbers, setPassengerDocumentNumbers] = useState<Record<number, string>>({});
  const [contactEmail, setContactEmail] = useState('');
  const [contactPhone, setContactPhone] = useState('');

  useEffect(() => {
    if (!session) return;
    let active = true;
    getMyReservations(session.accessToken).then(rows => {
      if (!active) return;
      const own = rows.find(row => row.reservationId === reservationId && row.status === 'Held') ?? null;
      setReservation(own);
      if ((!initialState?.hold || !initialState.trip) && own) {
        const restored = checkoutStateFromReservation(own);
        const tripContext = getTripContext(own.tripId);
        setRestoredState({
          ...restored,
          ...initialState,
          hold: initialState?.hold ?? restored.hold,
          trip: initialState?.trip ?? tripContext?.trip ?? restored.trip,
          search: initialState?.search ?? tripContext?.search,
        });
        setPassengerNames(Object.fromEntries(own.tickets.map((ticket, index) => [index, ticket.firstNames ?? ''])));
        setPassengerLastNames(Object.fromEntries(own.tickets.map((ticket, index) => [index, ticket.lastNames ?? ''])));
        setPassengerDocumentNumbers(Object.fromEntries(own.tickets.map((ticket, index) => [index, ticket.documentNumber ?? ''])));
        setContactEmail(own.contactEmail ?? '');
        setContactPhone(own.contactPhone ?? '');
      }
    }).catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudieron cargar los datos de la reserva.'); })
      .finally(() => { if (active) setRestoring(false); });
    return () => { active = false; };
  }, [reservationId, session, initialState?.hold]);

  useEffect(() => {
    if (!hold) return undefined;
    const timer = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, [hold]);

  async function leaveToSeats() {
    if (!hold || !session) return;
    setSaving(true);
    try {
      await releaseReservationHold(hold.reservationId, hold.holdToken, session.accessToken);
      clearHoldSession(hold.reservationId);
      navigate(`/pasajero/viajes/${encodeURIComponent(trip?.tripId ?? '')}/asientos${state?.search ?? ''}`, { replace: true, state: { trip, search: state?.search } });
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'No se pudo liberar la retención.');
    } finally { setSaving(false); }
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!hold || !reservation || !session) return;
    const form = new FormData(event.currentTarget);
    const passengers = reservation.tickets.map((ticket, index) => {
      const sourceIndex = onePassengerForAll ? 0 : index;
      return {
        reservationSeatId: ticket.reservationSeatId,
        documentType: String(form.get(`documentType-${sourceIndex}`)) as 'Dni' | 'Ce' | 'Passport',
        documentNumber: String(form.get(`documentNumber-${sourceIndex}`)).trim(),
        firstNames: String(form.get(`firstNames-${sourceIndex}`)).trim(),
        lastNames: String(form.get(`lastNames-${sourceIndex}`)).trim(),
      };
    });
    setSaving(true);
    setError('');
    try {
      await updateReservationPassengers(hold.reservationId, session.accessToken, {
        contactPhone: String(form.get('contactPhone')).trim(),
        contactEmail: String(form.get('contactEmail')).trim(),
        whatsappConsent: form.get('whatsappConsent') === 'on',
        passengers,
      });
      navigate(`/pasajero/reservas/${hold.reservationId}/pago`, { replace: true, state: {
        hold, trip, search: state?.search, passengers,
        contact: { email: String(form.get('contactEmail')).trim(), firstName: passengers[0]?.firstNames ?? '', lastName: passengers[0]?.lastNames ?? '' },
      } });
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'No se pudieron guardar los datos.');
    } finally { setSaving(false); }
  }

  if (!hold || hold.reservationId !== reservationId) return restoring ? <section className="mx-auto max-w-container px-page-gutter py-12" role="status">Recuperando tu reserva…</section> : <section className="mx-auto max-w-container px-page-gutter py-12"><h1 className="font-display text-2xl font-bold">No encontramos la retención activa</h1><p className="mt-2 text-neutral-600">Vuelve a elegir tus asientos para continuar.</p><Link className="mt-4 inline-flex rounded-button bg-primary-700 px-4 py-3 font-semibold text-white" to={`/pasajero/resultados${state?.search ?? ''}`}>Volver a los horarios</Link></section>;

  return <section className="mx-auto max-w-container px-page-gutter py-6 sm:py-10">
    <Link to="#" onClick={event => { event.preventDefault(); void leaveToSeats(); }} className="inline-flex items-center gap-2 text-sm font-semibold text-primary-700 hover:underline"><ArrowLeft size={18} aria-hidden="true" />Cambiar asientos</Link>
    <div className="mt-5"><CheckoutStepper step={2} stageSummaries={[`Asientos ${hold.seatNumbers.join(' y ')}`, 'Datos de cada viajero', 'Paga seguro con Mercado Pago', 'Descárgalo en PDF']} trailing={<span role="timer" className="inline-flex h-[34px] items-center gap-2 rounded-pill bg-accent-500 px-3.5 text-sm font-bold tabular-nums text-neutral-900"><Clock3 aria-hidden="true" size={16} />Tus asientos están reservados {countdown(hold.expiresAtUtc, now)}</span>} /></div>
    <h1 className="mt-1 font-display text-3xl font-extrabold text-neutral-900">¿Quiénes viajan?</h1><p className="mt-2 text-sm text-neutral-600">Los datos deben coincidir con el documento que presentarán al abordar.</p>
    {error ? <p role="alert" className="mt-4 rounded-card bg-danger-50 p-3 text-sm text-danger-700">{error}</p> : null}
    <div className="mt-6 grid gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
      <form onSubmit={submit} className="space-y-5">
        <section aria-label="Cómo llenar los datos" className="space-y-3"><h2 className="text-sm font-semibold">¿Cómo quieres llenar los datos?</h2><div role="radiogroup" aria-label="Modo de datos de pasajeros" className="grid gap-3 sm:grid-cols-2">
          <label className={`flex cursor-pointer items-center gap-3 rounded-xl border p-4 ${!onePassengerForAll ? 'border-primary-600 bg-primary-50' : 'border-neutral-200 bg-white'}`}><input className="sr-only" type="radio" name="passenger-mode" checked={!onePassengerForAll} onChange={() => setOnePassengerForAll(false)} /><span aria-hidden="true" className={`grid h-6 w-6 place-items-center rounded-full border ${!onePassengerForAll ? 'border-primary-600' : 'border-neutral-300'}`}>{!onePassengerForAll ? <span className="h-2.5 w-2.5 rounded-full bg-primary-600" /> : null}</span><span className="min-w-0 flex-1"><b className="block">Un pasajero por asiento</b><span className="text-sm text-neutral-600">Escribe el nombre y DNI de cada persona que viaja.</span></span><span className={`grid h-10 w-10 place-items-center rounded-xl ${!onePassengerForAll ? 'bg-primary-700 text-white' : 'bg-neutral-100 text-neutral-600'}`}><UsersRound size={19} /></span></label>
          <label className={`flex cursor-pointer items-center gap-3 rounded-xl border p-4 ${onePassengerForAll ? 'border-primary-600 bg-primary-50' : 'border-neutral-200 bg-white'}`}><input className="sr-only" type="radio" name="passenger-mode" checked={onePassengerForAll} onChange={() => setOnePassengerForAll(true)} /><span aria-hidden="true" className={`grid h-6 w-6 place-items-center rounded-full border ${onePassengerForAll ? 'border-primary-600' : 'border-neutral-300'}`}>{onePassengerForAll ? <span className="h-2.5 w-2.5 rounded-full bg-primary-600" /> : null}</span><span className="min-w-0 flex-1"><b className="block">Un solo nombre para todos</b><span className="text-sm text-neutral-600">Usa los datos de una persona en los {hold.seatNumbers.length} asientos. Más rápido.</span></span><span className={`grid h-10 w-10 place-items-center rounded-xl ${onePassengerForAll ? 'bg-primary-700 text-white' : 'bg-neutral-100 text-neutral-600'}`}><UserRound size={19} /></span></label>
        </div></section>
        {(reservation?.tickets ?? hold.seatNumbers.map((seatNumber, index) => ({ reservationSeatId: '', seatNumber, floor: 1, ticketCode: null, status: 'Held', index }))).filter((_, index) => !onePassengerForAll || index === 0).map((ticket, index) => <section key={ticket.reservationSeatId || ticket.seatNumber} className="overflow-hidden rounded-card border border-neutral-200 bg-white shadow-sm">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-neutral-200 px-5 py-4"><div className="flex items-center gap-3"><span className="grid h-8 w-8 place-items-center rounded-lg bg-primary-700 text-white"><UserRound size={16} /></span><h3 className="font-semibold text-neutral-900">{onePassengerForAll ? 'Titular de los asientos' : `Asiento ${ticket.seatNumber}`} {!onePassengerForAll ? <small className="ml-1 font-normal text-neutral-500">Piso {ticket.floor}</small> : null}</h3></div>{onePassengerForAll ? <div className="flex flex-wrap gap-1.5">{(reservation?.tickets ?? hold.seatNumbers.map(seatNumber => ({ seatNumber }))).map(item => <span key={item.seatNumber} className="rounded-lg bg-primary-700 px-2.5 py-1 text-xs font-semibold text-white">Asiento {item.seatNumber}</span>)}</div> : null}{index === 0 ? <label className="flex cursor-pointer items-center gap-2 text-sm"><span>Soy yo</span><input aria-label="Soy yo" role="switch" type="checkbox" checked={useMyDetails} onChange={event => { const checked = event.target.checked; setUseMyDetails(checked); if (checked) { const user = session?.user; const parts = (user?.fullName ?? '').trim().split(/\s+/); setPassengerNames(current => ({ ...current, 0: user?.firstNames ?? (parts.length > 1 ? parts.slice(0, -1).join(' ') : parts[0] ?? '') })); setPassengerLastNames(current => ({ ...current, 0: user?.lastNames ?? (parts.length > 1 ? parts.at(-1) ?? '' : '') })); setPassengerDocumentNumbers(current => ({ ...current, 0: user?.documentNumber ?? '' })); setContactEmail(user?.email ?? ''); setContactPhone(user?.phoneNumber ?? ''); } }} className="peer sr-only" /><span aria-hidden="true" className={`relative h-6 w-11 rounded-full transition-colors ${useMyDetails ? 'bg-primary-700' : 'bg-neutral-300'} after:absolute after:left-0.5 after:top-0.5 after:h-5 after:w-5 after:rounded-full after:bg-white after:shadow after:transition-transform ${useMyDetails ? 'after:translate-x-5' : ''}`} /></label> : null}</div>
          <div className="space-y-4 p-5"><div className="grid gap-4 sm:grid-cols-2"><label className="grid gap-2 text-sm font-medium">Tipo de documento<select name={`documentType-${index}`} defaultValue={reservation?.tickets[index]?.documentType ?? session?.user.documentType ?? 'Dni'} className="h-11 rounded-button border border-neutral-200 px-3"><option value="Dni">DNI</option><option value="Ce">Carné de extranjería</option><option value="Passport">Pasaporte</option></select></label><label className="grid gap-2 text-sm font-medium">Número de documento<input required name={`documentNumber-${index}`} value={passengerDocumentNumbers[index] ?? ''} onChange={event => setPassengerDocumentNumbers(current => ({ ...current, [index]: event.target.value }))} inputMode="numeric" className="h-11 rounded-button border border-neutral-200 px-3" /></label><label className="grid gap-2 text-sm font-medium">Nombres<input required name={`firstNames-${index}`} autoComplete="given-name" value={passengerNames[index] ?? ''} onChange={event => setPassengerNames(current => ({ ...current, [index]: event.target.value }))} className="h-11 rounded-button border border-neutral-200 px-3" /></label><label className="grid gap-2 text-sm font-medium">Apellidos<input required name={`lastNames-${index}`} autoComplete="family-name" value={passengerLastNames[index] ?? ''} onChange={event => setPassengerLastNames(current => ({ ...current, [index]: event.target.value }))} className="h-11 rounded-button border border-neutral-200 px-3" /></label></div>
            {onePassengerForAll ? <><p className="text-sm text-primary-700"><Check className="mr-1 inline" size={15} />Este nombre se usará en los {hold.seatNumbers.length} asientos ({hold.seatNumbers.join(' y ')}).</p><p className="rounded-xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">Al abordar, la empresa puede pedir el DNI de cada viajero para la lista de pasajeros. Si viajan personas distintas, te recomendamos un pasajero por asiento. <button type="button" className="font-semibold underline" onClick={() => setOnePassengerForAll(false)}>Cambiar modo</button></p></> : null}
          </div>
        </section>)}
        <section className="rounded-card border border-neutral-200 bg-white p-5 shadow-sm"><div><h3 className="font-semibold text-neutral-900">Contacto para el pasaje</h3><p className="text-sm text-neutral-500">Te enviaremos el pasaje y el código de reserva.</p></div><div className="mt-4 grid gap-4 sm:grid-cols-2"><label className="grid gap-2 text-sm font-medium"><span>Celular</span><span className="flex h-11 items-center overflow-hidden rounded-button border border-neutral-200"><span className="border-r border-neutral-200 bg-neutral-50 px-3 py-3 text-neutral-600">+51</span><input aria-label="Celular (+51)" required name="contactPhone" type="tel" pattern="9[0-9]{8}" maxLength={9} inputMode="numeric" value={contactPhone} onChange={event => setContactPhone(event.target.value)} className="min-w-0 flex-1 px-3 outline-none" /></span></label><label className="grid gap-2 text-sm font-medium">Correo<input required name="contactEmail" type="email" autoComplete="email" value={contactEmail} onChange={event => setContactEmail(event.target.value)} className="h-11 rounded-button border border-neutral-200 px-3" /></label></div><label className="mt-4 flex items-start gap-3 text-sm text-neutral-700"><input name="whatsappConsent" type="checkbox" className="mt-1" />Enviarme el pasaje y recordatorios por WhatsApp (opcional)</label></section>
        <div className="flex flex-wrap justify-between gap-3"><button type="button" disabled={saving} onClick={() => void leaveToSeats()} className="inline-flex h-11 items-center gap-2 rounded-button border border-neutral-200 px-5 font-semibold text-neutral-800"><ArrowLeft size={16} />Volver</button><button type="submit" disabled={saving || !reservation} className="inline-flex h-11 items-center gap-2 rounded-button bg-primary-700 px-6 font-semibold text-white disabled:opacity-50">{saving ? 'Guardando…' : <>Ir a pagar <span aria-hidden="true">→</span></>}</button></div>
      </form>
      <aside className="h-fit rounded-card border border-neutral-200 bg-white p-5"><h2 className="text-xs font-semibold uppercase tracking-[.08em] text-neutral-500">Tu viaje</h2>{trip ? <><h3 className="mt-2 font-display text-lg font-bold">{trip.origin} → {trip.destination}</h3><p className="mt-1 text-sm text-neutral-600">{new Intl.DateTimeFormat('es-PE', { timeZone: 'America/Lima', dateStyle: 'medium', timeStyle: 'short' }).format(new Date(trip.departureAtUtc))} · {formatVehicleName(trip.vehicleDisplayName, trip.vehicleModelName)}</p><p className="mt-1 text-sm text-neutral-600">{trip.companyName} · {trip.agencyName || trip.agencyCity}</p><hr className="my-4 border-neutral-200"/><div className="space-y-3">{hold.seatNumbers.map(number => <div key={number} className="flex justify-between text-sm"><span className="text-neutral-600">Asiento {number}</span><span>S/ {trip.price.toFixed(2)}</span></div>)}</div><hr className="my-4 border-neutral-200"/><div className="flex justify-between"><b>Total</b><b className="font-display text-xl">S/ {(trip.price * hold.seatNumbers.length).toFixed(2)}</b></div></> : null}</aside>
    </div>
  </section>;
}

interface PaymentNavigationState extends CheckoutNavigationState {
  passengers?: CheckoutPassenger[];
  contact?: { email: string; firstName: string; lastName: string };
}

export function PaymentPage() {
  const { reservationId = '' } = useParams();
  const location = useLocation();
  const initialState = location.state as PaymentNavigationState | null;
  const { session } = useAuth();
  const navigate = useNavigate();
  const [restoredState, setRestoredState] = useState<CheckoutNavigationState | null>(null);
  const [restoring, setRestoring] = useState(!initialState?.hold || !initialState.trip || !initialState.passengers);
  const state = (initialState?.hold && initialState.trip && initialState.passengers ? initialState : restoredState) as PaymentNavigationState | null;
  const hold = state?.hold;
  const trip = state?.trip;
  const [now, setNow] = useState(Date.now());
  const [config, setConfig] = useState<PaymentCheckoutConfiguration | null>(null);
  const [checkoutReady, setCheckoutReady] = useState(false);
  const [loadingConfig, setLoadingConfig] = useState(true);
  const [processing, setProcessing] = useState(false);
  const [paymentPending, setPaymentPending] = useState(false);
  const [error, setError] = useState('');
  const checkoutRef = useRef<MercadoPagoBrickController | null>(null);
  const processingRef = useRef(false);
  const amount = (trip?.price ?? 0) * (state?.passengers?.length || hold?.seatNumbers.length || 0);
  const holdExpired = Date.parse(hold?.expiresAtUtc ?? '') <= now;

  useEffect(() => {
    if ((initialState?.hold && initialState.trip && initialState.passengers) || !session) { setRestoring(false); return; }
    let active = true;
    getMyReservations(session.accessToken).then(rows => {
      const own = rows.find(row => row.reservationId === reservationId && row.status === 'Held');
      if (active && own) {
        const restored = checkoutStateFromReservation(own);
        const tripContext = getTripContext(own.tripId);
        setRestoredState({
          ...restored,
          ...initialState,
          hold: initialState?.hold ?? restored.hold,
          trip: initialState?.trip ?? tripContext?.trip ?? restored.trip,
          search: initialState?.search ?? tripContext?.search,
        });
      }
    }).catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudo recuperar el pago.'); })
      .finally(() => { if (active) setRestoring(false); });
    return () => { active = false; };
  }, [initialState?.hold, initialState?.passengers, initialState?.search, reservationId, session]);

  useEffect(() => {
    if (!hold) return undefined;
    const timer = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, [hold]);

  useEffect(() => {
    if (!hold || restoring) return undefined;
    let active = true;
    async function configure() {
      try {
        const checkout = await getPaymentCheckoutConfiguration();
        if (!active) return;
        setConfig(checkout);
        if (checkout.provider === 'Fake') {
          setCheckoutReady(true);
          return;
        }
        if (!checkout.publicKey) throw new Error('La llave pública de Mercado Pago no está configurada.');
        const brick = await mountMercadoPagoCardPayment(checkout.publicKey, {
          initialization: { amount, payer: { email: state?.contact?.email ?? '' } },
          customization: {
            paymentMethods: { maxInstallments: 1 },
            visual: { hidePaymentButton: true, style: { theme: 'default', customVariables: { baseColor: '#0E6B5C', baseTextColor: '#17211F' } } },
          },
          callbacks: {
            onReady: () => { if (active) setCheckoutReady(true); },
            onSubmit: async () => undefined,
            onError: reason => setError(reason instanceof Error ? reason.message : 'Mercado Pago no pudo preparar el formulario de tarjeta.'),
          },
        }, 'mercadopago-card-form');
        if (!active) { void brick.unmount(); return; }
        checkoutRef.current = brick;
      } catch (reason) {
        if (active) setError(reason instanceof Error ? reason.message : 'No se pudo preparar el pago seguro.');
      } finally { if (active) setLoadingConfig(false); }
    }
    void configure();
    return () => { active = false; const brick = checkoutRef.current; checkoutRef.current = null; if (brick) void brick.unmount(); };
    // State is carried by history during this checkout; reloads without it return to the flow guard below.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [amount, hold?.reservationId, reservationId, restoring]);

  async function submitToken(card: { token: string; paymentMethodId?: string; installments?: number; identificationType?: string; identificationNumber?: string } | string) {
    if (processingRef.current || !hold || !session || holdExpired) return;
    processingRef.current = true;
    setProcessing(true);
    setError('');
    setPaymentPending(false);
    try {
      const result = await startOnlinePayment(hold.reservationId, session.accessToken, crypto.randomUUID(), typeof card === 'string' ? card : {
        token: card.token,
        paymentMethodId: card.paymentMethodId ?? 'visa',
        installments: card.installments ?? 1,
        identificationType: card.identificationType,
        identificationNumber: card.identificationNumber,
      });
      if (result.status === 'Approved') {
      clearHoldSession(hold.reservationId);
      navigate(`/pasajero/reservas/${hold.reservationId}/emitido`, { replace: true, state: { trip, passengers: state?.passengers, seatNumbers: hold.seatNumbers, search: state?.search } });
      } else if (result.status === 'Pending') {
        setPaymentPending(true);
        setError(result.userMessage ?? 'Confirmando tu pago… Mantén esta página abierta.');
      } else {
        setError(result.userMessage ?? (result.status === 'Rejected' ? 'El pago fue rechazado. Revisa la tarjeta e inténtalo de nuevo.' : 'No pudimos confirmar el pago. Inténtalo de nuevo.'));
      }
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'No se pudo procesar el pago.');
    } finally {
      processingRef.current = false;
      setProcessing(false);
    }
  }

  async function payWithCard() {
    if (!checkoutRef.current?.getFormData) {
      setError('El formulario de Mercado Pago aún no está listo para enviar.');
      return;
    }
    try {
      const form = await checkoutRef.current.getFormData();
      await submitToken({ token: form.token, paymentMethodId: form.payment_method_id,
        installments: form.installments, identificationType: form.payer?.identification?.type,
        identificationNumber: form.payer?.identification?.number });
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Completa los datos de la tarjeta para continuar.');
    }
  }

  if (!hold || hold.reservationId !== reservationId) return restoring ? <section className="mx-auto max-w-container px-page-gutter py-12" role="status">Recuperando tu pago…</section> : <section className="mx-auto max-w-container px-page-gutter py-12"><h1 className="font-display text-2xl font-bold">Retención no disponible</h1><Link className="mt-4 inline-flex rounded-button bg-primary-700 px-4 py-3 font-semibold text-white" to="/pasajero">Volver al inicio</Link></section>;

  return <section className="mx-auto max-w-container px-page-gutter py-6 sm:py-10">
    <Link to={`/pasajero/reservas/${reservationId}/pasajeros`} state={state} className="inline-flex items-center gap-2 text-sm font-semibold text-primary-700 hover:underline"><ArrowLeft size={18} aria-hidden="true" />Editar datos de pasajeros</Link>
    <div className="mt-5"><CheckoutStepper step={3} stageSummaries={[`Asientos ${hold.seatNumbers.join(' y ')}`, `${state?.passengers?.length ?? hold.seatNumbers.length} viajeros`, 'Paga seguro con Mercado Pago', 'Descárgalo en PDF']} trailing={<span role="timer" className="inline-flex h-[34px] items-center gap-2 rounded-pill bg-accent-500 px-3.5 text-sm font-bold tabular-nums text-neutral-900"><Clock3 aria-hidden="true" size={16} />Paga antes de {countdown(hold.expiresAtUtc, now)}</span>} /></div>
    <div className="mt-6 grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
      <section className="rounded-card border border-neutral-200 bg-white p-5 shadow-sm sm:p-7"><h1 className="font-display text-2xl font-bold">Pago</h1><p className="mt-1 text-sm text-neutral-600">Paga S/ {amount.toFixed(2)} con tarjeta de crédito o débito.</p>
        <div className="mt-4 flex items-start gap-2 rounded-xl bg-primary-50 p-3 text-sm text-primary-900"><ShieldCheck className="mt-0.5 shrink-0 text-green-700" size={17} aria-hidden="true" />Pago procesado de forma segura por Mercado Pago. RutaAndina no guarda los datos de tu tarjeta.</div>
        {config?.provider === 'Fake' ? <div className="mt-4 grid gap-2" aria-label="Pagos de prueba"><button type="button" disabled={processing} onClick={() => void submitToken('tkn_test_approve')} className="h-11 rounded-button bg-primary-700 px-4 text-sm font-semibold text-white">Simular pago aprobado</button><button type="button" disabled={processing} onClick={() => void submitToken('tkn_test_decline')} className="h-11 rounded-button border border-neutral-200 px-4 text-sm font-semibold">Simular rechazo</button><button type="button" disabled={processing} onClick={() => void submitToken('tkn_test_error')} className="h-11 rounded-button border border-neutral-200 px-4 text-sm font-semibold">Simular error</button></div> : <div id="mercadopago-card-form" className="mt-4 min-h-48 rounded-xl border border-neutral-200 p-4" aria-label="Formulario de tarjeta Mercado Pago">{loadingConfig || !checkoutReady ? <div role="status" className="flex items-center gap-2 text-sm text-neutral-600"><LoaderCircle className="animate-spin" size={18} />Cargando formulario de pago…</div> : null}</div>}
        <p className="mt-4 flex items-start gap-2 rounded-xl border border-primary-100 bg-primary-50 p-4 text-sm text-primary-900"><Clock3 size={18} className="mt-0.5 shrink-0" aria-hidden="true" />No cierres esta ventana mientras confirmamos tu pago. Si el pago no se completa, tus asientos se liberan al terminar el tiempo.</p>
        {processing ? <p role="status" className="mt-4 flex items-center gap-2 text-sm font-semibold text-primary-800"><LoaderCircle className="animate-spin" size={18} />Confirmando tu pago…</p> : null}
        {holdExpired ? <p role="alert" className="mt-4 rounded-xl bg-amber-50 p-3 text-sm text-amber-900">El tiempo de la retención terminó. Vuelve a elegir tus asientos.</p> : null}
        {error ? <p role="alert" className="mt-4 rounded-xl bg-danger-50 p-3 text-sm text-danger-700">{error}</p> : null}
      </section>
      <aside className="h-fit overflow-hidden rounded-card border border-neutral-200 bg-white shadow-sm"><div className="relative bg-primary-900 px-5 pb-5 pt-5 text-white after:absolute after:inset-x-0 after:bottom-0 after:h-3" style={{ backgroundImage: undefined }}><span className="text-[10px] font-semibold tracking-[.1em] text-white/70">RESUMEN DE COMPRA</span>{trip ? <><div className="mt-1 flex items-center gap-3 font-display text-2xl font-extrabold"><span>{cityCode(trip.origin)}</span><span aria-hidden="true" className="h-px flex-1 border-t-2 border-dashed border-white/40" /><BusFront aria-hidden="true" size={20} /><span aria-hidden="true" className="h-px flex-1 border-t-2 border-dashed border-white/40" /><span>{cityCode(trip.destination)}</span></div><p className="mt-1 text-xs text-white/75">{new Intl.DateTimeFormat('es-PE', { timeZone: 'America/Lima', dateStyle: 'medium', timeStyle: 'short' }).format(new Date(trip.departureAtUtc))} → {new Intl.DateTimeFormat('es-PE', { timeZone: 'America/Lima', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(trip.arrivalAtUtc))}</p><span aria-hidden="true" className="absolute inset-x-0 bottom-0 h-3" style={{ backgroundImage: 'radial-gradient(circle at 8px 12px, #fff 7px, transparent 7.5px)', backgroundSize: '16px 12px' }} /></> : null}</div>
        {trip ? <div className="space-y-4 p-5"><div className="space-y-3">{state?.passengers?.map((passenger, index) => <div key={passenger.reservationSeatId} className="flex justify-between gap-3 text-sm"><span className="text-neutral-600">{passenger.firstNames} {passenger.lastNames}</span><span className="shrink-0">Asiento {hold.seatNumbers[index]}</span></div>)}</div><hr className="border-neutral-200"/><div className="flex justify-between text-sm"><span className="text-neutral-600">Subtotal ({hold.seatNumbers.length} pasajes)</span><span>S/ {amount.toFixed(2)}</span></div><div className="flex items-center justify-between"><b>Total</b><b className="font-display text-2xl font-extrabold">S/ {amount.toFixed(2)}</b></div><button type="button" disabled={processing || loadingConfig || holdExpired || !checkoutReady} onClick={() => void (config?.provider === 'Fake' ? submitToken('tkn_test_approve') : payWithCard())} className="inline-flex h-12 w-full items-center justify-center gap-2 rounded-button bg-primary-700 px-5 font-semibold text-white disabled:cursor-not-allowed disabled:opacity-50">{processing ? <LoaderCircle className="animate-spin" size={18} /> : <LockKeyhole size={16} />}Pagar S/ {amount.toFixed(2)}</button></div> : null}</aside>
    </div>
    {paymentPending ? <div role="dialog" aria-modal="true" aria-labelledby="payment-pending-title" className="fixed inset-0 z-50 grid place-items-center bg-neutral-900/50 p-4"><section className="max-w-md rounded-card bg-white p-6 text-center shadow-layered"><LoaderCircle className="mx-auto animate-spin text-primary-700" size={30} /><h2 id="payment-pending-title" className="mt-3 font-display text-xl font-bold">Confirmando tu pago…</h2><p className="mt-2 text-sm text-neutral-600">No cierres esta ventana mientras Mercado Pago confirma la operación.</p><button type="button" onClick={() => setPaymentPending(false)} className="mt-5 rounded-button border border-neutral-200 px-4 py-2 text-sm font-semibold">Entendido</button></section></div> : null}
  </section>;
}

export function PassengerPurchaseCompletePage() {
  const { reservationId = '' } = useParams();
  const location = useLocation();
  const state = location.state as PaymentNavigationState | null;
  const { session } = useAuth();
  const [reservation, setReservation] = useState<PassengerReservationSummary | null>(null);
  const [error, setError] = useState('');
  const [downloading, setDownloading] = useState<string | null>(null);
  const [ticketQrs, setTicketQrs] = useState<Record<string, string>>({});
  const trip = state?.trip;
  const passengers = state?.passengers ?? [];

  useEffect(() => {
    if (!session) return;
    let active = true;
    getMyReservations(session.accessToken).then(rows => {
      if (active) setReservation(rows.find(item => item.reservationId === reservationId && item.status === 'Confirmed') ?? null);
    }).catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudieron cargar tus pasajes.'); });
    return () => { active = false; };
  }, [reservationId, session]);

  useEffect(() => {
    if (reservation?.status === 'Confirmed') {
      clearHoldSession(reservationId);
      clearTripContext(trip?.tripId ?? reservation.tripId);
    }
  }, [reservation?.status, reservationId, reservation?.tripId, trip?.tripId]);

  const ticketCodes = (reservation?.tickets ?? []).flatMap(ticket => ticket.ticketCode ? [ticket.ticketCode] : []);
  useEffect(() => {
    if (!session || ticketCodes.length === 0) return;
    let active = true;
    void Promise.all(ticketCodes.map(async code => [code, await getPassengerTicketQrSvg(code, session.accessToken)] as const))
      .then(rows => { if (active) setTicketQrs(Object.fromEntries(rows.map(([code, svg]) => [code, `data:image/svg+xml,${encodeURIComponent(svg)}`]))); })
      .catch(() => undefined);
    return () => { active = false; };
  // Use ticket codes as the stable dependency, not the freshly derived array.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [session, ticketCodes.join('|')]);

  async function download(code: string) {
    if (!session) return;
    setDownloading(code);
    setError('');
    try {
      const file = await downloadPassengerTicketPdf(code, session.accessToken);
      const url = URL.createObjectURL(file);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = `${code}.pdf`;
      anchor.click();
      URL.revokeObjectURL(url);
    } catch (reason) { setError(reason instanceof Error ? reason.message : 'No se pudo descargar el pasaje.'); }
    finally { setDownloading(null); }
  }

  async function downloadAllTickets() {
    for (const code of ticketCodes) await download(code);
  }

  const tickets = reservation?.tickets.filter(item => item.ticketCode) ?? [];
  const primaryPassengerName = passengers[0] ? `${passengers[0].firstNames} ${passengers[0].lastNames}` : [reservation?.tickets[0]?.firstNames, reservation?.tickets[0]?.lastNames].filter(Boolean).join(' ') || session?.user.fullName || 'pasajero';
  const paidAmount = (reservation?.price ?? trip?.price ?? 0) * Math.max(1, reservation?.tickets.length ?? state?.hold?.seatNumbers.length ?? 0);
  const company = trip?.companyName ?? reservation?.companyName ?? 'RutaAndina';
  const companyInitials = company.split(/\s+/).filter(Boolean).slice(0, 2).map(word => word[0]).join('').toLocaleUpperCase();
  const departureAt = trip?.departureAtUtc ?? reservation?.departureAtUtc;
  const arrivalAt = trip?.arrivalAtUtc ?? reservation?.arrivalAtUtc;
  const origin = trip?.origin ?? reservation?.origin ?? '—';
  const destination = trip?.destination ?? reservation?.destination ?? '—';
  const agencyName = trip?.agencyName ?? reservation?.agencyName ?? trip?.agencyCity ?? reservation?.agencyCity ?? 'Terminal de salida';
  const vehicleName = formatVehicleName(trip?.vehicleDisplayName ?? reservation?.vehicleName, reservation?.vehicleModelName ?? trip?.vehicleModelName);
  return <section className="mx-auto max-w-container px-page-gutter py-8 sm:py-12">
    <div className="mx-auto max-w-3xl"><CheckoutStepper step={4} heading="¡Compra completa!" stageSummaries={[`Asientos ${tickets.map(ticket => ticket.seatNumber).join(' y ')}`, `${tickets.length} viajeros`, `S/ ${paidAmount.toFixed(2)} pagado`, 'Descárgalo en PDF']} /></div>
    <div className="mx-auto mt-7 grid max-w-3xl justify-items-center gap-2 text-center"><span className="grid h-14 w-14 place-items-center rounded-full border-[3px] border-green-600 text-green-600"><Check size={30} /></span><h1 className="font-display text-3xl font-extrabold">Listo, {primaryPassengerName.split(/\s+/)[0]}. Tu viaje está confirmado</h1><p className="text-sm text-neutral-600">Muestra el código QR al abordar.</p></div>
    {error ? <p role="alert" className="mx-auto mt-5 max-w-3xl rounded-card bg-danger-50 p-3 text-sm text-danger-700">{error}</p> : null}
    <div className="mx-auto mt-7 grid max-w-3xl gap-4">{tickets.map((ticket, index) => {
      const passenger = passengers[index] ?? { firstNames: ticket.firstNames, lastNames: ticket.lastNames, documentNumber: ticket.documentNumber };
      const fullPassengerName = `${passenger.firstNames ?? ''} ${passenger.lastNames ?? ''}`.trim() || 'Pasajero';
      const dateLabel = departureAt ? formatLimaDate(departureAt) : 'Fecha por confirmar';
      return <article key={ticket.reservationSeatId} className="grid overflow-hidden rounded-card border border-neutral-200 bg-white shadow-sm sm:grid-cols-[minmax(0,1fr)_190px]">
        <div className="space-y-5 p-5 sm:p-7"><div className="flex flex-wrap items-center justify-between gap-3"><div className="flex min-w-0 items-center gap-3"><span aria-hidden="true" className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-primary-800 text-sm font-extrabold text-white">{companyInitials}</span><div className="min-w-0"><b className="block truncate">{company}</b><span className="block truncate text-xs text-neutral-500">{vehicleName}</span></div></div><span className="inline-flex items-center gap-1.5 rounded-pill bg-green-100 px-3 py-1 text-xs font-semibold text-green-800"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-green-700" />Emitido</span></div>
          <div className="grid grid-cols-[auto_minmax(30px,1fr)_auto] items-center gap-2"><div><b className="font-display text-3xl">{departureAt ? formatLimaTime(departureAt) : '—'}</b><p className="text-xs text-neutral-500">{cityCode(origin)} · {origin}</p></div><div className="flex items-center gap-2"><span className="h-px flex-1 border-t-2 border-dashed border-neutral-300"/><span className="whitespace-nowrap text-[11px] text-neutral-500">{departureAt && arrivalAt ? formatTripDuration(departureAt, arrivalAt) : '—'}</span><span className="h-px flex-1 border-t-2 border-dashed border-neutral-300"/><span aria-hidden="true" className="h-2 w-2 rounded-full bg-primary-700"/></div><div className="text-right"><b className="font-display text-3xl">{arrivalAt ? formatLimaTime(arrivalAt) : '—'}</b><p className="text-xs text-neutral-500">{cityCode(destination)} · {destination}</p></div></div>
          <dl className="grid grid-cols-2 gap-x-3 gap-y-3 text-sm sm:grid-cols-4"><div><dt className="text-[10px] font-semibold uppercase tracking-wide text-neutral-500">Pasajero</dt><dd className="font-semibold">{fullPassengerName}</dd></div><div><dt className="text-[10px] font-semibold uppercase tracking-wide text-neutral-500">Documento</dt><dd className="font-semibold">{passenger.documentNumber ? `••••${passenger.documentNumber.slice(-4)}` : '—'}</dd></div><div><dt className="text-[10px] font-semibold uppercase tracking-wide text-neutral-500">Fecha</dt><dd className="font-semibold">{dateLabel}</dd></div><div><dt className="text-[10px] font-semibold uppercase tracking-wide text-neutral-500">Embarque</dt><dd className="font-semibold">{agencyName}</dd></div></dl>
        </div><div className="relative flex flex-col items-center justify-center gap-2 border-t border-dashed border-neutral-300 bg-neutral-50 p-5 text-center sm:border-l sm:border-t-0"><span aria-hidden="true" className="absolute -left-3 top-0 hidden h-6 w-6 -translate-y-1/2 rounded-full border border-neutral-200 bg-neutral-50 sm:block"/><span aria-hidden="true" className="absolute -left-3 bottom-0 hidden h-6 w-6 translate-y-1/2 rounded-full border border-neutral-200 bg-neutral-50 sm:block"/><span className="text-[10px] font-semibold tracking-[.1em] text-neutral-500">ASIENTO</span><b className="font-display text-4xl leading-none text-primary-700">{ticket.seatNumber}</b><span className="text-xs text-neutral-500">Piso {ticket.floor}</span>{ticket.ticketCode && ticketQrs[ticket.ticketCode] ? <img className="mt-1 h-28 w-28" src={ticketQrs[ticket.ticketCode]} alt={`Código QR ${ticket.ticketCode}`} /> : <span role="status" className="mt-2 grid h-28 w-28 place-items-center rounded-lg bg-white text-xs text-neutral-400">Cargando QR…</span>}<b className="font-mono text-xs tracking-[.16em]">{ticket.ticketCode}</b></div>
      </article>;
    })}</div>
    {tickets.length > 0 ? <div className="mx-auto mt-5 flex max-w-3xl flex-wrap justify-center gap-3"><button type="button" disabled={downloading !== null} onClick={() => void downloadAllTickets()} className="inline-flex h-11 items-center gap-2 rounded-button bg-primary-700 px-5 font-semibold text-white disabled:opacity-50"><Download size={17} />{downloading ? 'Descargando…' : 'Descargar PDF'}</button><Link to="/pasajero/pasajes" replace className="inline-flex h-11 items-center rounded-button border border-primary-700 px-5 font-semibold text-primary-700">Ir a mis viajes</Link></div> : null}
    {!reservation && !error ? <p role="status" className="mx-auto mt-6 max-w-3xl text-center text-sm text-neutral-600"><LoaderCircle className="mr-2 inline animate-spin" size={16} />Cargando pasajes emitidos…</p> : null}
    {reservation && tickets.length === 0 ? <p role="status" className="mx-auto mt-6 max-w-3xl text-center text-sm text-neutral-600">Tu pago está confirmado. Estamos preparando tus pasajes.</p> : null}
  </section>;
}
