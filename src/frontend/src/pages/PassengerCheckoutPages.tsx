import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { ArrowLeft, Check, CircleAlert, Clock3, LoaderCircle, LockKeyhole, ShieldCheck, Ticket, UserRound, UsersRound } from 'lucide-react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { getMyReservations, getPassengerTicketQrSvg, releaseReservationHold, updateReservationPassengers, type CheckoutPassenger, type PassengerReservationSummary } from '@/api/reservations';
import type { TripSearchResult } from '@/api/trips';
import { formatLimaTime } from '@/api/trips';
import { useAuth } from '@/auth/AuthContext';
import { getPaymentCheckoutConfiguration, startOnlinePayment, type PaymentCheckoutConfiguration } from '@/api/onlinePayments';
import { mountMercadoPagoCardPayment, type MercadoPagoBrickController } from '@/lib/mercadoPagoBrick';
import { BookingSummary } from '@/components/passenger/BookingSummary';
import { CheckoutStepper } from '@/components/passenger/CheckoutStepper';
import { useOutOfView } from '@/lib/useOutOfView';
import { CheckoutTopBar } from '@/components/passenger/CheckoutTopBar';
import { DownloadTicketsButton } from '@/components/passenger/DownloadTicketsButton';
import { ErrorState } from '@/components/passenger/ErrorState';
import { HoldCountdown } from '@/components/passenger/HoldCountdown';
import { RouteLine } from '@/components/passenger/RouteLine';
import { formatVehicleName } from '@/lib/vehicleName';
import { formatLimaTripDateTime, formatTripDuration } from '@/lib/format';
import { cityCode } from '@/lib/passengerCatalog';
import { groupTicketsByPassenger, hasMultipleFloors } from '@/lib/ticketDownloads';
import { clearHoldSession, getHoldSession } from '@/lib/holdSession';
import { passengerServerMessage, sanitizeDocumentInput, sanitizePhoneInput, validateDocumentNumber, validateEmail, validateFirstNames, validateLastNames, validatePhone } from '@/lib/passengerValidation';
import { clearTripContext, getTripContext } from '@/lib/tripContextSession';
import { userFacingMessage } from '@/lib/userFacingError';

const focusRing = 'focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600';
const backLinkClass = `-ml-1 inline-flex min-h-11 items-center gap-2 rounded-button px-1 text-sm font-semibold text-primary-700 hover-fine:underline ${focusRing}`;
const primaryLinkClass = `inline-flex h-11 items-center justify-center rounded-button bg-primary-700 px-5 text-sm font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-800 active:scale-[.97] ${focusRing}`;
const fieldClass = 'h-12 w-full rounded-button border border-neutral-300 bg-white px-3 text-base text-neutral-900 focus-visible:border-primary-600 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-primary-600';
const fieldInvalidClass = fieldClass.replace('border-neutral-300', 'border-danger-600').replace('focus-visible:border-primary-600', 'focus-visible:border-danger-600').replace('focus-visible:outline-primary-600', 'focus-visible:outline-danger-600');
const labelClass = 'grid gap-1.5 text-sm font-medium text-neutral-900';
const radioCardClass = 'flex min-h-[72px] cursor-pointer items-center gap-3 rounded-card border-2 p-4 transition-colors duration-fast ease-out has-[:focus-visible]:outline has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-primary-600';

/** Campo con su mensaje de error en español debajo (fuera de la etiqueta para no alterar su nombre accesible). */
function FormField({ name, error, children }: { name: string; error?: string; children: ReactNode }) {
  return <div className="grid content-start gap-1.5">{children}{error ? <p id={`${name}-error`} className="flex items-start gap-1.5 text-sm text-danger-700"><CircleAlert aria-hidden="true" className="mt-0.5 shrink-0" size={16} />{error}</p> : null}</div>;
}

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

export function PassengerDetailsPage() {
  const { ref: stepperRef, outOfView: stepperOut } = useOutOfView();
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
  const [documentTypes, setDocumentTypes] = useState<Record<number, string>>({});
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [serverNotice, setServerNotice] = useState('');
  const noticeRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (serverNotice) noticeRef.current?.scrollIntoView?.({ block: 'center' });
  }, [serverNotice]);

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
    }).catch(reason => { if (active) setError(userFacingMessage(reason, 'No pudimos cargar los datos de tu reserva. Inténtalo de nuevo.')); })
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
      setError(userFacingMessage(reason, 'No pudimos liberar tus asientos. Inténtalo de nuevo.'));
    } finally { setSaving(false); }
  }

  const documentTypeOf = (index: number) => documentTypes[index] ?? reservation?.tickets[index]?.documentType ?? session?.user.documentType ?? 'Dni';
  const formCount = onePassengerForAll ? 1 : (reservation?.tickets.length ?? hold?.seatNumbers.length ?? 0);
  const fieldNames = [...Array.from({ length: formCount }, (_, index) => [`documentNumber-${index}`, `firstNames-${index}`, `lastNames-${index}`]).flat(), 'contactPhone', 'contactEmail'];

  function currentValue(name: string) {
    const [kind, rawIndex] = name.split('-');
    const index = Number(rawIndex);
    if (kind === 'documentNumber') return passengerDocumentNumbers[index] ?? '';
    if (kind === 'firstNames') return passengerNames[index] ?? '';
    if (kind === 'lastNames') return passengerLastNames[index] ?? '';
    return kind === 'contactPhone' ? contactPhone : contactEmail;
  }

  function validateValue(name: string, value: string, type?: string) {
    const [kind, rawIndex] = name.split('-');
    if (kind === 'documentNumber') return validateDocumentNumber(type ?? documentTypeOf(Number(rawIndex)), value);
    if (kind === 'firstNames') return validateFirstNames(value);
    if (kind === 'lastNames') return validateLastNames(value);
    return kind === 'contactPhone' ? validatePhone(value) : validateEmail(value);
  }

  function setFieldError(name: string, message: string | null) {
    setErrors(current => {
      if (message) return { ...current, [name]: message };
      const { [name]: removed, ...rest } = current;
      void removed;
      return rest;
    });
  }

  function changeField(name: string, rawValue: string) {
    const [kind, rawIndex] = name.split('-');
    const index = Number(rawIndex);
    const value = kind === 'documentNumber' ? sanitizeDocumentInput(documentTypeOf(index), rawValue) : kind === 'contactPhone' ? sanitizePhoneInput(rawValue) : rawValue;
    if (kind === 'documentNumber') setPassengerDocumentNumbers(current => ({ ...current, [index]: value }));
    else if (kind === 'firstNames') setPassengerNames(current => ({ ...current, [index]: value }));
    else if (kind === 'lastNames') setPassengerLastNames(current => ({ ...current, [index]: value }));
    else if (kind === 'contactPhone') setContactPhone(value);
    else setContactEmail(value);
    if (errors[name]) setFieldError(name, validateValue(name, value));
  }

  function changeDocumentType(index: number, type: string) {
    setDocumentTypes(current => ({ ...current, [index]: type }));
    const value = sanitizeDocumentInput(type, passengerDocumentNumbers[index] ?? '');
    setPassengerDocumentNumbers(current => ({ ...current, [index]: value }));
    if (errors[`documentNumber-${index}`]) setFieldError(`documentNumber-${index}`, validateValue(`documentNumber-${index}`, value, type));
  }

  const fieldProps = (name: string) => {
    const invalid = Boolean(errors[name]);
    return {
      'aria-invalid': invalid ? ('true' as const) : undefined,
      'aria-describedby': invalid ? `${name}-error` : undefined,
      className: invalid ? fieldInvalidClass : fieldClass,
      onBlur: () => setFieldError(name, validateValue(name, currentValue(name))),
    };
  };

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!hold || !reservation || !session) return;
    const found: Record<string, string> = {};
    for (const name of fieldNames) {
      const message = validateValue(name, currentValue(name));
      if (message) found[name] = message;
    }
    setErrors(found);
    const firstInvalid = fieldNames.find(name => found[name]);
    if (firstInvalid) {
      const element = event.currentTarget.elements.namedItem(firstInvalid) as HTMLElement | null;
      element?.scrollIntoView?.({ block: 'center' });
      element?.focus({ preventScroll: true });
      return;
    }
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
    setServerNotice('');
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
      if ((reason as { status?: number } | null)?.status === 400) setServerNotice(passengerServerMessage(reason instanceof Error ? reason.message : ''));
      else setError(userFacingMessage(reason, 'No pudimos guardar los datos. Inténtalo de nuevo.'));
    } finally { setSaving(false); }
  }

  if (!hold || hold.reservationId !== reservationId) return restoring
    ? <section className="mx-auto max-w-container px-page-gutter py-12" role="status"><span className="inline-flex items-center gap-2 text-neutral-700"><LoaderCircle aria-hidden="true" className="animate-spin" size={18} />Recuperando tu reserva…</span></section>
    : <section className="mx-auto max-w-container px-page-gutter py-12"><h1 className="font-display text-2xl font-bold text-neutral-900">No encontramos la retención activa</h1><p className="mt-2 text-neutral-600">Vuelve a elegir tus asientos para continuar.</p><Link className={`${primaryLinkClass} mt-5`} to={`/pasajero/resultados${state?.search ?? ''}`}>Volver a los horarios</Link></section>;

  const seatsLink = `/pasajero/viajes/${encodeURIComponent(trip?.tripId ?? '')}/asientos${state?.search ?? ''}`;
  const countdown = <HoldCountdown expiresAtUtc={hold.expiresAtUtc} now={now} expiredAction={<Link to={seatsLink} state={{ trip, search: state?.search }} className={primaryLinkClass}>Elegir asientos</Link>} />;
  const seatCount = hold.seatNumbers.length;
  const backLink = <Link to="#" onClick={event => { event.preventDefault(); void leaveToSeats(); }} className={backLinkClass}><ArrowLeft size={18} aria-hidden="true" />Cambiar asientos</Link>;

  const multipleFloors = hasMultipleFloors(reservation?.tickets ?? []);

  return <>
    <CheckoutTopBar step={2} visible={stepperOut} back={backLink} />
    <section className="mx-auto max-w-container px-page-gutter pb-44 pt-6 sm:pt-10 lg:pb-10">
    {backLink}
    <div className="mt-5"><div ref={stepperRef} data-testid="checkout-stepper-sentinel" aria-hidden="true" className="h-px" /><CheckoutStepper step={2} stageSummaries={[`Asientos ${hold.seatNumbers.join(' y ')}`, 'Datos de cada viajero', 'Paga seguro con Mercado Pago', 'Descárgalo en PDF']} trailing={countdown} /></div>
    <h1 className="mt-6 font-display text-3xl font-extrabold tracking-tight text-neutral-900 sm:text-4xl">¿Quiénes viajan?</h1><p className="mt-1 text-sm text-neutral-600">Los datos deben coincidir con el documento que presentarán al abordar.</p>
    {error ? <p role="alert" className="mt-4 rounded-button border border-danger-600/30 bg-danger-50 p-3 text-sm text-danger-700">{error}</p> : null}
    <div className="mt-6 grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
      <form id="passenger-form" noValidate onSubmit={submit} className="min-w-0 space-y-5">
        {serverNotice ? <div ref={noticeRef} role="alert" className="flex items-start gap-3 rounded-button border border-danger-600/30 bg-danger-50 p-4 text-sm text-danger-700"><CircleAlert aria-hidden="true" className="mt-0.5 shrink-0" size={18} /><p>{serverNotice}</p></div> : null}
        <section aria-label="Cómo llenar los datos" className="space-y-3"><h2 className="font-display text-base font-bold text-neutral-900">¿Cómo quieres llenar los datos?</h2><div role="radiogroup" aria-label="Modo de datos de pasajeros" className="grid gap-3 md:grid-cols-2">
          <label className={`${radioCardClass} ${!onePassengerForAll ? 'border-primary-600 bg-primary-50' : 'border-neutral-200 bg-white hover-fine:border-neutral-300'}`}><input className="sr-only" type="radio" name="passenger-mode" checked={!onePassengerForAll} onChange={() => setOnePassengerForAll(false)} /><span aria-hidden="true" className={`grid h-6 w-6 shrink-0 place-items-center rounded-full border-2 ${!onePassengerForAll ? 'border-primary-600' : 'border-neutral-300'}`}>{!onePassengerForAll ? <span className="h-2.5 w-2.5 rounded-full bg-primary-600" /> : null}</span><span className="min-w-0 flex-1"><b className="block text-neutral-900">Un pasajero por asiento</b><span className="text-sm text-neutral-600">Escribe el nombre y DNI de cada persona que viaja.</span></span><UsersRound aria-hidden="true" className={!onePassengerForAll ? 'text-primary-700' : 'text-neutral-400'} size={22} /></label>
          <label className={`${radioCardClass} ${onePassengerForAll ? 'border-primary-600 bg-primary-50' : 'border-neutral-200 bg-white hover-fine:border-neutral-300'}`}><input className="sr-only" type="radio" name="passenger-mode" checked={onePassengerForAll} onChange={() => setOnePassengerForAll(true)} /><span aria-hidden="true" className={`grid h-6 w-6 shrink-0 place-items-center rounded-full border-2 ${onePassengerForAll ? 'border-primary-600' : 'border-neutral-300'}`}>{onePassengerForAll ? <span className="h-2.5 w-2.5 rounded-full bg-primary-600" /> : null}</span><span className="min-w-0 flex-1"><b className="block text-neutral-900">Un solo nombre para todos</b><span className="text-sm text-neutral-600">Usa los datos de una persona en los {seatCount} asientos. Más rápido.</span></span><UserRound aria-hidden="true" className={onePassengerForAll ? 'text-primary-700' : 'text-neutral-400'} size={22} /></label>
        </div></section>
        {(reservation?.tickets ?? hold.seatNumbers.map((seatNumber, index) => ({ reservationSeatId: '', seatNumber, floor: 1, ticketCode: null, status: 'Held', index }))).filter((_, index) => !onePassengerForAll || index === 0).map((ticket, index) => <section key={ticket.reservationSeatId || ticket.seatNumber} className="rounded-card border border-neutral-200 bg-white">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-neutral-200 px-4 py-3 sm:px-5"><div className="flex items-center gap-3">{onePassengerForAll ? <UsersRound aria-hidden="true" className="text-primary-700" size={22} /> : <span aria-hidden="true" className="grid h-10 w-10 place-items-center rounded-t-xl rounded-b-md bg-primary-700 font-display text-sm font-bold tabular-nums text-white">{String(ticket.seatNumber).padStart(2, '0')}</span>}<h3 className="font-display text-base font-bold text-neutral-900">{onePassengerForAll ? 'Titular de los asientos' : `Asiento ${ticket.seatNumber}`} {!onePassengerForAll && multipleFloors ? <small className="ml-1 font-sans text-sm font-normal text-neutral-600">Piso {ticket.floor}</small> : null}</h3></div>{onePassengerForAll ? <div className="flex flex-wrap gap-1.5">{(reservation?.tickets ?? hold.seatNumbers.map(seatNumber => ({ seatNumber }))).map(item => <span key={item.seatNumber} className="rounded-pill bg-primary-100 px-2.5 py-1 text-xs font-semibold tabular-nums text-primary-800">Asiento {item.seatNumber}</span>)}</div> : null}{index === 0 ? <label className="flex min-h-11 cursor-pointer items-center gap-3 rounded-button text-sm font-medium has-[:focus-visible]:outline has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-primary-600"><span>Soy yo</span><input aria-label="Soy yo" role="switch" type="checkbox" checked={useMyDetails} onChange={event => { const checked = event.target.checked; setUseMyDetails(checked); if (checked) { setErrors({}); const user = session?.user; const parts = (user?.fullName ?? '').trim().split(/\s+/); setPassengerNames(current => ({ ...current, 0: user?.firstNames ?? (parts.length > 1 ? parts.slice(0, -1).join(' ') : parts[0] ?? '') })); setPassengerLastNames(current => ({ ...current, 0: user?.lastNames ?? (parts.length > 1 ? parts.at(-1) ?? '' : '') })); setPassengerDocumentNumbers(current => ({ ...current, 0: user?.documentNumber ?? '' })); setContactEmail(user?.email ?? ''); setContactPhone(user?.phoneNumber ?? ''); } }} className="peer sr-only" /><span aria-hidden="true" className={`relative h-7 w-12 rounded-full transition-colors duration-base ease-brand-out ${useMyDetails ? 'bg-primary-700' : 'bg-neutral-400'} after:absolute after:left-0.5 after:top-0.5 after:h-6 after:w-6 after:rounded-full after:bg-white after:shadow after:transition-transform after:duration-base after:ease-brand-out ${useMyDetails ? 'after:translate-x-5' : ''}`} /></label> : null}</div>
          <div className="space-y-4 p-4 sm:p-5"><div className="grid gap-4 md:grid-cols-2"><FormField name={`documentType-${index}`}><label className={labelClass}>Tipo de documento<select name={`documentType-${index}`} value={documentTypeOf(index)} onChange={event => changeDocumentType(index, event.target.value)} className={fieldClass}><option value="Dni">DNI</option><option value="Ce">Carné de extranjería</option><option value="Passport">Pasaporte</option></select></label></FormField><FormField name={`documentNumber-${index}`} error={errors[`documentNumber-${index}`]}><label className={labelClass}>Número de documento<input required name={`documentNumber-${index}`} value={passengerDocumentNumbers[index] ?? ''} onChange={event => changeField(`documentNumber-${index}`, event.target.value)} {...(documentTypeOf(index) === 'Dni' ? { inputMode: 'numeric' as const, pattern: '[0-9]*', maxLength: 8 } : { inputMode: 'text' as const, maxLength: 32 })} autoComplete="off" {...fieldProps(`documentNumber-${index}`)} /></label></FormField><FormField name={`firstNames-${index}`} error={errors[`firstNames-${index}`]}><label className={labelClass}>Nombres<input required name={`firstNames-${index}`} autoComplete="given-name" value={passengerNames[index] ?? ''} onChange={event => changeField(`firstNames-${index}`, event.target.value)} {...fieldProps(`firstNames-${index}`)} /></label></FormField><FormField name={`lastNames-${index}`} error={errors[`lastNames-${index}`]}><label className={labelClass}>Apellidos<input required name={`lastNames-${index}`} autoComplete="family-name" value={passengerLastNames[index] ?? ''} onChange={event => changeField(`lastNames-${index}`, event.target.value)} {...fieldProps(`lastNames-${index}`)} /></label></FormField></div>
            {onePassengerForAll ? <><p className="flex items-start gap-2 text-sm text-primary-800"><Check aria-hidden="true" className="mt-0.5 shrink-0" size={16} />Este nombre se usará en los {seatCount} asientos ({hold.seatNumbers.join(' y ')}).</p><p className="rounded-button border border-accent-600/40 bg-accent-50 p-3 text-sm leading-6 text-neutral-900">Al abordar, la empresa puede pedir el DNI de cada viajero para la lista de pasajeros. Si viajan personas distintas, te recomendamos un pasajero por asiento. <button type="button" className="inline-flex min-h-11 items-center font-semibold text-primary-800 underline focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600" onClick={() => setOnePassengerForAll(false)}>Cambiar modo</button></p></> : null}
          </div>
        </section>)}
        <section className="rounded-card border border-neutral-200 bg-white p-4 sm:p-5"><div><h3 className="font-display text-base font-bold text-neutral-900">Contacto para el pasaje</h3><p className="text-sm text-neutral-600">Te enviaremos el pasaje y el código de reserva.</p></div><div className="mt-4 grid gap-4 md:grid-cols-2"><FormField name="contactPhone" error={errors.contactPhone}><label className={labelClass}><span>Celular</span><span className={`flex h-12 items-center overflow-hidden rounded-button border bg-white focus-within:outline focus-within:outline-2 focus-within:outline-offset-1 ${errors.contactPhone ? 'border-danger-600 focus-within:border-danger-600 focus-within:outline-danger-600' : 'border-neutral-300 focus-within:border-primary-600 focus-within:outline-primary-600'}`}><span className="flex h-full items-center border-r border-neutral-200 bg-neutral-50 px-3 text-neutral-600">+51</span><input aria-label="Celular (+51)" required name="contactPhone" type="tel" maxLength={9} inputMode="tel" autoComplete="tel-national" value={contactPhone} onChange={event => changeField('contactPhone', event.target.value)} aria-invalid={errors.contactPhone ? 'true' : undefined} aria-describedby={errors.contactPhone ? 'contactPhone-error' : undefined} onBlur={() => setFieldError('contactPhone', validatePhone(contactPhone))} className="h-full min-w-0 flex-1 bg-transparent px-3 text-base outline-none" /></span></label></FormField><FormField name="contactEmail" error={errors.contactEmail}><label className={labelClass}>Correo<input required name="contactEmail" type="email" autoComplete="email" value={contactEmail} onChange={event => changeField('contactEmail', event.target.value)} {...fieldProps('contactEmail')} /></label></FormField></div><label className="mt-3 flex min-h-11 cursor-pointer items-center gap-3 text-sm text-neutral-700"><input name="whatsappConsent" type="checkbox" className="h-5 w-5 shrink-0 accent-primary-700" />Enviarme el pasaje y recordatorios por WhatsApp (opcional)</label></section>
      </form>
      <BookingSummary
        trip={trip}
        lines={hold.seatNumbers.map(number => ({ key: String(number), label: `Asiento ${number}`, value: trip ? `S/ ${trip.price.toFixed(2)}` : undefined }))}
        barTitle={`${seatCount} ${seatCount === 1 ? 'asiento' : 'asientos'}`}
        total={trip ? `S/ ${(trip.price * seatCount).toFixed(2)}` : '—'}
        action={{ label: 'Ir a pagar', type: 'submit', form: 'passenger-form', busy: saving, busyLabel: 'Guardando…', disabled: !reservation }}
      />
    </div>
  </section></>;
}

interface PaymentNavigationState extends CheckoutNavigationState {
  passengers?: CheckoutPassenger[];
  contact?: { email: string; firstName: string; lastName: string };
}

export function PaymentPage() {
  const { ref: stepperRef, outOfView: stepperOut } = useOutOfView();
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
    }).catch(reason => { if (active) setError(userFacingMessage(reason, 'No pudimos recuperar tu pago. Inténtalo de nuevo.')); })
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
            onError: reason => setError(userFacingMessage(reason, 'No pudimos preparar el formulario de tarjeta. Inténtalo de nuevo.')),
          },
        }, 'mercadopago-card-form');
        if (!active) { void brick.unmount(); return; }
        checkoutRef.current = brick;
      } catch (reason) {
        if (active) setError(userFacingMessage(reason, 'No pudimos preparar el pago seguro. Inténtalo de nuevo.'));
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
        setError(userFacingMessage(result.userMessage, 'Confirmando tu pago… Mantén esta página abierta.'));
      } else {
        setError(userFacingMessage(result.userMessage, result.status === 'Rejected' ? 'El pago fue rechazado. Revisa la tarjeta e inténtalo de nuevo.' : 'No pudimos confirmar el pago. Inténtalo de nuevo.'));
      }
    } catch (reason) {
      setError(userFacingMessage(reason, 'No pudimos completar el pago. Inténtalo de nuevo.'));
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
      setError(userFacingMessage(reason, 'Completa los datos de la tarjeta para continuar.'));
    }
  }

  if (!hold || hold.reservationId !== reservationId) return restoring
    ? <section className="mx-auto max-w-container px-page-gutter py-12" role="status"><span className="inline-flex items-center gap-2 text-neutral-700"><LoaderCircle aria-hidden="true" className="animate-spin" size={18} />Recuperando tu pago…</span></section>
    : <section className="mx-auto max-w-container px-page-gutter py-12"><h1 className="font-display text-2xl font-bold text-neutral-900">Retención no disponible</h1><p className="mt-2 text-neutral-600">No encontramos una retención activa para esta compra. Busca tu viaje y elige los asientos otra vez.</p><Link className={`${primaryLinkClass} mt-5`} to="/pasajero">Volver al inicio</Link></section>;

  const seatsLink = `/pasajero/viajes/${encodeURIComponent(trip?.tripId ?? '')}/asientos${state?.search ?? ''}`;
  const countdown = <HoldCountdown expiresAtUtc={hold.expiresAtUtc} now={now} label="Paga antes de" expiredAction={<Link to={seatsLink} state={{ trip, search: state?.search }} className={primaryLinkClass}>Elegir asientos</Link>} />;
  const passengerLines = state?.passengers?.length
    ? state.passengers.map((passenger, index) => ({ key: passenger.reservationSeatId || String(index), label: `${passenger.firstNames} ${passenger.lastNames}`, value: `Asiento ${hold.seatNumbers[index]}` }))
    : hold.seatNumbers.map(number => ({ key: String(number), label: `Asiento ${number}` }));
  const ticketCount = hold.seatNumbers.length;
  const backLink = <Link to={`/pasajero/reservas/${reservationId}/pasajeros`} state={state} className={backLinkClass}><ArrowLeft size={18} aria-hidden="true" />Editar datos de pasajeros</Link>;

  return <>
    <CheckoutTopBar step={3} visible={stepperOut} back={backLink} />
    <section className="mx-auto max-w-container px-page-gutter pb-44 pt-6 sm:pt-10 lg:pb-10">
    {backLink}
    <div className="mt-5"><div ref={stepperRef} data-testid="checkout-stepper-sentinel" aria-hidden="true" className="h-px" /><CheckoutStepper step={3} stageSummaries={[`Asientos ${hold.seatNumbers.join(' y ')}`, `${state?.passengers?.length ?? hold.seatNumbers.length} viajeros`, 'Paga seguro con Mercado Pago', 'Descárgalo en PDF']} trailing={countdown} /></div>
    <div className="mt-6 grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
      <section className="min-w-0 rounded-card border border-neutral-200 bg-white p-4 shadow-sm sm:p-7"><h1 className="font-display text-3xl font-extrabold tracking-tight text-neutral-900">Pago</h1><p className="mt-1 text-sm text-neutral-600">Paga S/ {amount.toFixed(2)} con tarjeta de crédito o débito.</p>
        <div className="mt-4 flex items-start gap-3 rounded-button bg-primary-50 p-3 text-sm text-primary-900"><ShieldCheck className="mt-0.5 shrink-0 text-success-600" size={18} aria-hidden="true" />Pago procesado de forma segura por Mercado Pago. RutaAndina no guarda los datos de tu tarjeta.</div>
        {config?.provider === 'Fake' ? <div className="mt-4 grid gap-2 rounded-button border border-dashed border-neutral-300 p-3" aria-label="Pagos de prueba"><p className="text-sm font-semibold text-neutral-700">Pagos de prueba</p><button type="button" disabled={processing} onClick={() => void submitToken('tkn_test_approve')} className="min-h-11 rounded-button bg-primary-700 px-4 text-sm font-semibold text-white transition-[transform,background-color] duration-press ease-brand-out enabled:hover-fine:bg-primary-800 enabled:active:scale-[.97] disabled:opacity-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">Simular pago aprobado</button><button type="button" disabled={processing} onClick={() => void submitToken('tkn_test_decline')} className="min-h-11 rounded-button border border-neutral-300 bg-white px-4 text-sm font-semibold text-neutral-900 transition-transform duration-press ease-brand-out enabled:active:scale-[.97] disabled:opacity-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">Simular rechazo</button><button type="button" disabled={processing} onClick={() => void submitToken('tkn_test_error')} className="min-h-11 rounded-button border border-neutral-300 bg-white px-4 text-sm font-semibold text-neutral-900 transition-transform duration-press ease-brand-out enabled:active:scale-[.97] disabled:opacity-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">Simular error</button></div> : <div id="mercadopago-card-form" className="mt-4 min-h-48 rounded-button border border-neutral-200 p-4" aria-label="Formulario de tarjeta Mercado Pago">{loadingConfig || !checkoutReady ? <div role="status" className="flex items-center gap-2 text-sm text-neutral-600"><LoaderCircle className="animate-spin" size={18} />Cargando formulario de pago…</div> : null}</div>}
        <p className="mt-4 flex items-start gap-3 text-sm leading-6 text-neutral-700"><Clock3 size={18} className="mt-1 shrink-0 text-primary-700" aria-hidden="true" />No cierres esta ventana mientras confirmamos tu pago. Si el pago no se completa, tus asientos se liberan al terminar el tiempo.</p>
        {processing ? <p role="status" className="mt-4 flex items-center gap-2 rounded-button bg-primary-50 p-3 text-sm font-semibold text-primary-800"><LoaderCircle aria-hidden="true" className="animate-spin" size={18} />Confirmando tu pago… Espera unos segundos.</p> : null}
        {error && paymentPending ? <p role="status" className="mt-4 rounded-button border border-primary-100 bg-primary-50 p-3 text-sm text-primary-900">{error}</p> : null}
        {error && !paymentPending ? <div className="mt-4"><ErrorState title="No se completó el pago" message={error} action={<p className="text-sm text-neutral-700">Revisa los datos de la tarjeta y pulsa Pagar otra vez, o usa otra tarjeta. Tus asientos siguen retenidos mientras corra el tiempo.</p>} /></div> : null}
      </section>
      <BookingSummary
        trip={trip}
        title="Resumen de compra"
        lines={passengerLines}
        barTitle={`${ticketCount} ${ticketCount === 1 ? 'pasaje' : 'pasajes'}`}
        total={`S/ ${amount.toFixed(2)}`}
        note={`Subtotal (${ticketCount} ${ticketCount === 1 ? 'pasaje' : 'pasajes'}): S/ ${amount.toFixed(2)}`}
        action={{ label: `Pagar S/ ${amount.toFixed(2)}`, icon: <LockKeyhole aria-hidden="true" size={16} />, busy: processing, busyLabel: 'Confirmando pago…', disabled: loadingConfig || holdExpired || !checkoutReady, onClick: () => void (config?.provider === 'Fake' ? submitToken('tkn_test_approve') : payWithCard()) }}
      />
    </div>
    {paymentPending ? <div role="dialog" aria-modal="true" aria-labelledby="payment-pending-title" className="fixed inset-0 z-50 grid place-items-center bg-neutral-900/50 p-4"><section className="max-w-md rounded-modal bg-white p-6 text-center shadow-lg"><LoaderCircle aria-hidden="true" className="mx-auto animate-spin text-primary-700" size={30} /><h2 id="payment-pending-title" className="mt-3 font-display text-xl font-bold text-neutral-900">Confirmando tu pago…</h2><p className="mt-2 text-sm text-neutral-600">No cierres esta ventana mientras Mercado Pago confirma la operación.</p><button type="button" autoFocus onClick={() => setPaymentPending(false)} className="mt-5 min-h-11 rounded-button border border-neutral-300 px-5 text-sm font-semibold text-neutral-900 transition-transform duration-press ease-brand-out active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">Entendido</button></section></div> : null}
  </section></>;
}


/** Columnas de la franja de QR en pantallas sm+: una por asiento hasta 4, para no dejar huecos. */
const stripColumns: Record<number, string> = { 2: 'sm:grid-cols-2', 3: 'sm:grid-cols-3', 4: 'sm:grid-cols-4' };

export function PassengerPurchaseCompletePage() {
  const { ref: stepperRef, outOfView: stepperOut } = useOutOfView();
  const { reservationId = '' } = useParams();
  const location = useLocation();
  const state = location.state as PaymentNavigationState | null;
  const { session } = useAuth();
  const [reservation, setReservation] = useState<PassengerReservationSummary | null>(null);
  const [error, setError] = useState('');
  const [ticketQrs, setTicketQrs] = useState<Record<string, string>>({});
  const trip = state?.trip;
  const passengers = state?.passengers ?? [];

  useEffect(() => {
    if (!session) return;
    let active = true;
    getMyReservations(session.accessToken).then(rows => {
      if (active) setReservation(rows.find(item => item.reservationId === reservationId && item.status === 'Confirmed') ?? null);
    }).catch(reason => { if (active) setError(userFacingMessage(reason, 'No pudimos cargar tus pasajes. Inténtalo de nuevo.')); });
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

  const tickets = reservation?.tickets.filter(item => item.ticketCode) ?? [];
  const groups = groupTicketsByPassenger(tickets.map(ticket => {
    const passenger = passengers.find(item => item.reservationSeatId === ticket.reservationSeatId);
    return passenger ? { ...ticket, firstNames: passenger.firstNames, lastNames: passenger.lastNames } : ticket;
  }));
  const multipleFloors = hasMultipleFloors(tickets);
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
  const tripsLink = <Link to="/pasajero/pasajes" replace className={backLinkClass}><Ticket size={18} aria-hidden="true" />Ir a mis viajes</Link>;
  return <>
    <CheckoutTopBar step={4} visible={stepperOut} back={tripsLink} />
    <section className="mx-auto max-w-container px-page-gutter py-8 sm:py-12">
    <div className="mx-auto max-w-3xl"><div ref={stepperRef} data-testid="checkout-stepper-sentinel" aria-hidden="true" className="h-px" /><CheckoutStepper step={4} heading="¡Compra completa!" stageSummaries={[`Asientos ${tickets.map(ticket => ticket.seatNumber).join(' y ')}`, `${tickets.length} viajeros`, `S/ ${paidAmount.toFixed(2)} pagado`, 'Descárgalo en PDF']} /></div>
    <div className="mx-auto mt-8 grid max-w-3xl justify-items-center gap-2 text-center"><span aria-hidden="true" className="grid h-14 w-14 place-items-center rounded-full bg-success-600 text-white"><Check size={30} strokeWidth={2.5} /></span><h1 className="mt-2 font-display text-3xl font-extrabold tracking-tight text-neutral-900 sm:text-4xl">Listo, {primaryPassengerName.split(/\s+/)[0]}. Tu viaje está confirmado</h1><p className="text-sm text-neutral-600">Muestra el código QR al abordar.</p></div>
    {error ? <p role="alert" className="mx-auto mt-5 max-w-3xl rounded-button border border-danger-600/30 bg-danger-50 p-3 text-sm text-danger-700">{error}</p> : null}
    <div className="mx-auto mt-8 grid max-w-3xl gap-5">{groups.map(group => {
      const first = group.tickets[0];
      const documentNumber = first.documentNumber ?? passengers.find(item => item.reservationSeatId === first.reservationSeatId)?.documentNumber;
      const dateLabel = departureAt ? formatLimaTripDateTime(departureAt) : 'Fecha por confirmar';
      const duration = departureAt && arrivalAt ? formatTripDuration(departureAt, arrivalAt) : undefined;
      const metaLabel = 'text-xs text-neutral-600';
      const multiSeat = group.tickets.length > 1;
      const qrItems = group.tickets.map(ticket => <div key={ticket.reservationSeatId} role="group" aria-label={`Asiento ${ticket.seatNumber}`} className="flex flex-col items-center gap-1.5">
            <b className="font-display text-xl font-extrabold leading-none tabular-nums text-primary-700">Asiento {ticket.seatNumber}</b>{multipleFloors ? <span className="text-xs text-neutral-600">Piso {ticket.floor}</span> : null}
            {ticket.ticketCode && ticketQrs[ticket.ticketCode] ? <img className="mt-1 h-28 w-28 rounded-lg bg-white" src={ticketQrs[ticket.ticketCode]} alt={`Código QR ${ticket.ticketCode}`} width={112} height={112} /> : <span role="status" className="mt-1 grid h-28 w-28 place-items-center rounded-lg bg-white text-xs text-neutral-600">Cargando QR…</span>}
            <b className="font-display text-sm font-bold tabular-nums text-neutral-900">{ticket.ticketCode}</b>
          </div>);
      return <article key={group.key} aria-label={group.label} className={`grid overflow-hidden rounded-card border border-neutral-200 bg-white shadow-md ${multiSeat ? '' : 'sm:grid-cols-[minmax(0,1fr)_200px]'}`}>
        <div className="min-w-0 space-y-5 p-5 sm:p-7">
          <div className="flex flex-wrap items-center justify-between gap-3"><div className="flex min-w-0 items-center gap-3"><span aria-hidden="true" className="grid h-11 w-11 shrink-0 place-items-center rounded-button bg-primary-800 font-display text-sm font-extrabold text-white">{companyInitials}</span><div className="min-w-0"><b className="block truncate font-display text-neutral-900">{company}</b><span className="block truncate text-sm text-neutral-600">{vehicleName}</span></div></div><span className="inline-flex items-center gap-1.5 rounded-pill bg-success-100 px-3 py-1 text-xs font-semibold text-primary-900"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-success-600" />Emitido</span></div>
          <h2 className="font-display text-lg font-bold text-neutral-900">{group.label}</h2>
          <div className="grid grid-cols-[auto_minmax(0,1fr)_auto] items-start gap-x-3">
            <div><b className="font-display text-3xl font-extrabold leading-none tabular-nums text-neutral-900">{departureAt ? formatLimaTime(departureAt) : '—'}</b><p className="mt-1 text-sm text-neutral-600">{cityCode(origin)} · {origin}</p></div>
            <RouteLine label={duration} className="mt-3" />
            <div className="text-right"><b className="font-display text-3xl font-extrabold leading-none tabular-nums text-neutral-900">{arrivalAt ? formatLimaTime(arrivalAt) : '—'}</b><p className="mt-1 text-sm text-neutral-600">{cityCode(destination)} · {destination}</p></div>
          </div>
          <dl className="grid grid-cols-2 gap-x-4 gap-y-4 border-t border-dashed border-neutral-200 pt-5 text-sm md:grid-cols-3"><div><dt className={metaLabel}>Documento</dt><dd className="font-semibold tabular-nums text-neutral-900">{documentNumber ? `••••${documentNumber.slice(-4)}` : '—'}</dd></div><div><dt className={metaLabel}>Fecha</dt><dd className="font-semibold tabular-nums text-neutral-900">{dateLabel}</dd></div><div className="col-span-2 min-w-0 md:col-span-1"><dt className={metaLabel}>Embarque</dt><dd className="font-semibold text-neutral-900">{agencyName}</dd></div></dl>
        </div>
        {multiSeat
          ? <div data-testid="ticket-qr-strip" className="relative border-t border-dashed border-neutral-300 bg-neutral-50 p-5 sm:px-7"><span aria-hidden="true" className="absolute -top-3 left-0 hidden h-6 w-6 -translate-x-1/2 rounded-full border border-neutral-200 bg-neutral-50 sm:block" /><span aria-hidden="true" className="absolute -top-3 right-0 hidden h-6 w-6 translate-x-1/2 rounded-full border border-neutral-200 bg-neutral-50 sm:block" />
            <div className={`grid grid-cols-2 justify-items-center gap-x-4 gap-y-6 text-center ${stripColumns[group.tickets.length] ?? 'sm:grid-cols-3'}`}>{qrItems}</div>
          </div>
          : <div data-testid="ticket-qr-side" className="relative flex flex-col items-center justify-center gap-5 border-t border-dashed border-neutral-300 bg-neutral-50 p-5 text-center sm:border-l sm:border-t-0"><span aria-hidden="true" className="absolute -left-3 top-0 hidden h-6 w-6 -translate-y-1/2 rounded-full border border-neutral-200 bg-neutral-50 sm:block" /><span aria-hidden="true" className="absolute -left-3 bottom-0 hidden h-6 w-6 translate-y-1/2 rounded-full border border-neutral-200 bg-neutral-50 sm:block" />
          {qrItems}
        </div>}
      </article>;
    })}</div>
    {tickets.length > 0 && session ? <div className="mx-auto mt-6 flex max-w-3xl flex-wrap justify-center gap-3"><DownloadTicketsButton reservationId={reservationId} tickets={tickets} accessToken={session.accessToken} /><Link to="/pasajero/pasajes" replace className="inline-flex h-12 items-center rounded-button border border-primary-700 px-6 font-semibold text-primary-700 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-50 active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700">Ir a mis viajes</Link></div> : null}
    {!reservation && !error ? <p role="status" className="mx-auto mt-6 max-w-3xl text-center text-sm text-neutral-600"><LoaderCircle aria-hidden="true" className="mr-2 inline animate-spin" size={16} />Cargando pasajes emitidos…</p> : null}
    {reservation && tickets.length === 0 ? <p role="status" className="mx-auto mt-6 max-w-3xl text-center text-sm text-neutral-600">Tu pago está confirmado. Estamos preparando tus pasajes.</p> : null}
  </section></>;
}
