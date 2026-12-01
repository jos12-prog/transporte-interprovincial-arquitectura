import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate, useOutletContext, useParams, useSearchParams } from 'react-router-dom';
import { ArrowLeft, Banknote, CalendarDays, Check, Clock3, CreditCard, Download, Eye, LoaderCircle, RotateCw, Smartphone, Ticket, Wallet, X } from 'lucide-react';
import { createCounterSale, downloadCounterSalePdf, getCounterDepartures, getCounterSaleDetail, getCounterSales, type CounterDeparture, type CounterSaleDetail, type CounterSaleResult, type CounterSalesDay } from '@/api/counter-sales';
import { getTripSeatMap, type TripSeatMap } from '@/api/reservations';
import { SeatLayoutView } from '@/components/seats/SeatLayoutView';
import { useAuth } from '@/auth/AuthContext';
import { formatLimaDate, formatLimaTripDateTime } from '@/lib/format';
import { limaToday } from '@/api/trips';

interface StaffOutlet { agencyId: string; agencyName?: string; companyName?: string }
const inputClass = 'h-11 w-full rounded-xl border border-neutral-200 bg-white px-3 text-sm text-neutral-900 outline-none focus-visible:ring-2 focus-visible:ring-primary-600';
const buttonClass = 'inline-flex h-10 items-center justify-center gap-2 rounded-xl px-4 text-sm font-semibold transition focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700 disabled:cursor-not-allowed disabled:opacity-50';
const today = () => limaToday();
const money = (value: number) => new Intl.NumberFormat('es-PE', { style: 'currency', currency: 'PEN' }).format(value);
const methodLabel = (method: string | number) => ({ 0: 'Efectivo', 1: 'Yape / Plin', 2: 'Tarjeta POS', Cash: 'Efectivo', YapePlin: 'Yape / Plin', Pos: 'Tarjeta POS' } as Record<string, string>)[String(method)] ?? String(method);
function newClientRequestId() {
  if (typeof globalThis.crypto?.randomUUID === 'function') return globalThis.crypto.randomUUID();
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, character => {
    const random = Math.floor(Math.random() * 16);
    return (character === 'x' ? random : (random & 0x3) | 0x8).toString(16);
  });
}

function useAgentAgency() {
  const { agencyId, agencyName, companyName } = useOutletContext<StaffOutlet>();
  const { session } = useAuth();
  return { agencyId, agencyName, companyName, session };
}

function useCounterDepartures(agencyId: string, token: string | undefined, date: string) {
  const [departures, setDepartures] = useState<CounterDeparture[]>([]);
  const [summary, setSummary] = useState<{ totalSold: number; issuedTickets: number; nextDepartureAtUtc?: string | null; totalsByMethod: Record<string, number> }>({ totalSold: 0, issuedTickets: 0, totalsByMethod: {} });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const refresh = useCallback(async () => {
    if (!agencyId || !token) return;
    setError('');
    try {
      const result = await getCounterDepartures(token, agencyId, date);
      setDepartures(result.departures);
      setSummary(result.summary);
    } catch (reason) { setError(reason instanceof Error ? reason.message : 'No se pudieron cargar las salidas.'); }
    finally { setLoading(false); }
  }, [agencyId, date, token]);
  useEffect(() => { setLoading(true); void refresh(); }, [refresh]);
  return { departures, summary, loading, error, refresh };
}

export function CounterSalesDashboardPage() {
  const { agencyId, agencyName, companyName, session } = useAgentAgency();
  const [date, setDate] = useState(today);
  const [destination, setDestination] = useState('');
  const { departures, summary, loading, error, refresh } = useCounterDepartures(agencyId, session?.accessToken, date);
  const navigate = useNavigate();
  const sell = useCallback((tripId: string) => navigate(`/agente/venta/${tripId}?fecha=${encodeURIComponent(date)}`), [date, navigate]);
  const filtered = useMemo(() => departures.filter(item => !destination || item.destination === destination), [departures, destination]);
  const destinations = [...new Set(departures.map(item => item.destination))].sort((a, b) => a.localeCompare(b, 'es-PE'));
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => { if (event.key === 'F2') { event.preventDefault(); const next = departures.find(item => !item.isCancelled && Date.parse(item.departureAtUtc) > Date.now()); if (next) sell(next.tripId); } };
    window.addEventListener('keydown', onKey); return () => window.removeEventListener('keydown', onKey);
  }, [date, departures, navigate]);
  return <main className="mx-auto max-w-[1440px] min-w-0 space-y-5 p-6">
    <div className="flex flex-wrap items-end justify-between gap-4"><div><p className="text-sm text-neutral-500">Ventanilla · {agencyName ?? 'Agencia'}</p><h1 className="mt-1 font-display text-3xl font-bold text-neutral-900">Salidas de la agencia</h1><p className="mt-1 text-sm text-neutral-500">{companyName}</p></div><button className={`${buttonClass} bg-primary-700 text-white hover:bg-primary-800`} onClick={() => { const next = departures.find(item => !item.isCancelled && Date.parse(item.departureAtUtc) > Date.now()); if (next) sell(next.tripId); }} type="button"><Ticket size={16} /> Nueva venta <kbd className="rounded bg-white/15 px-1.5">F2</kbd></button></div>
    <section aria-label="Resumen de ventas de hoy" className="grid gap-3 sm:grid-cols-3">
      <Kpi icon={<Wallet size={17} />} label="Ventas de hoy" value={money(summary.totalSold)} />
      <Kpi icon={<Ticket size={17} />} label="Pasajes emitidos" value={String(summary.issuedTickets)} detail={Object.entries(summary.totalsByMethod).map(([method, amount]) => `${methodLabel(method)} ${money(amount)}`).join(' · ')} />
      <Kpi icon={<Clock3 size={17} />} label="Próxima salida" value={summary.nextDepartureAtUtc ? formatLimaTripDateTime(summary.nextDepartureAtUtc) : 'Sin salidas próximas'} detail={(() => { const next = departures.find(item => item.departureAtUtc === summary.nextDepartureAtUtc); return next ? `${next.destination} · ${next.vehicleDisplayName} · ${next.availableSeats} libres` : undefined; })()} />
    </section>
    <section className="rounded-2xl border border-neutral-200 bg-white p-4 shadow-sm">
      <div className="grid gap-3 sm:grid-cols-[1fr_220px_auto] sm:items-end"><label className="text-sm font-medium text-neutral-700">Destino<select className={`${inputClass} mt-1`} onChange={event => setDestination(event.target.value)} value={destination}><option value="">Todos los destinos</option>{destinations.map(item => <option key={item}>{item}</option>)}</select></label><label className="text-sm font-medium text-neutral-700">Fecha<input className={`${inputClass} mt-1`} onChange={event => setDate(event.target.value)} type="date" value={date} /></label><button className={`${buttonClass} border border-neutral-200 bg-white text-neutral-700 hover:bg-neutral-50`} onClick={() => void refresh()} type="button"><RotateCw size={16} /> Actualizar</button></div>
    </section>
    <section className="overflow-hidden rounded-2xl border border-neutral-200 bg-white shadow-sm"><div className="flex items-center justify-between border-b border-neutral-100 px-5 py-4"><div><h2 className="font-semibold text-neutral-900">Salidas</h2><p className="text-xs text-neutral-500">Fecha local de Lima · atajo F2 para vender</p></div><CalendarDays size={18} className="text-primary-700" /></div>
      {loading ? <State text="Cargando salidas…" /> : error ? <State alert text={error} /> : filtered.length === 0 ? <State text="No hay salidas para estos filtros." /> : <div className="overflow-x-auto"><table className="w-full min-w-[760px] text-left text-sm"><thead className="bg-neutral-50 text-xs uppercase tracking-wide text-neutral-500"><tr><th className="px-4 py-3">Hora</th><th className="px-4 py-3">Destino</th><th className="px-4 py-3">Vehículo</th><th className="px-4 py-3">Ocupación</th><th className="px-4 py-3">Libres</th><th className="px-4 py-3 text-right">Acción</th></tr></thead><tbody>{filtered.map(item => <DepartureRow key={item.tripId} departure={item} onSell={() => sell(item.tripId)} />)}</tbody></table></div>}
    </section>
  </main>;
}

function DepartureRow({ departure, onSell }: { departure: CounterDeparture; onSell: () => void }) {
  const departed = Date.parse(departure.departureAtUtc) <= Date.now();
  const occupancy = departure.capacity ? Math.round(departure.occupiedSeats * 100 / departure.capacity) : 0;
  return <tr className={`border-t border-neutral-100 ${departed || departure.isCancelled ? 'opacity-60' : ''}`}><td className="px-4 py-4 font-semibold tabular-nums">{formatLimaTripDateTime(departure.departureAtUtc)}</td><td className="px-4 py-4 font-semibold">{departure.destination}</td><td className="px-4 py-4"><b>{departure.vehicleDisplayName}</b><span className="block text-xs text-neutral-500">{departure.vehicleModelName !== departure.vehicleDisplayName ? `${departure.vehicleModelName} · ` : ''}{departure.capacity} asientos</span></td><td className="px-4 py-4"><div className="flex min-w-[150px] items-center gap-2"><div className="h-2 flex-1 overflow-hidden rounded-full bg-neutral-100"><span className={`block h-full rounded-full ${occupancy >= 70 ? 'bg-accent-500' : 'bg-primary-600'}`} style={{ width: `${occupancy}%` }} /></div><span className="w-10 text-right tabular-nums">{occupancy}%</span></div></td><td className="px-4 py-4 tabular-nums">{departure.availableSeats}</td><td className="px-4 py-4 text-right">{departure.isCancelled ? <StatusBadge label="Cancelado" /> : departed ? <StatusBadge label="Partió" /> : <button aria-label={`Vender viaje a ${departure.destination}`} className={`${buttonClass} h-8 border border-primary-600/30 bg-white text-primary-700 hover:bg-primary-100`} onClick={onSell} type="button"><Ticket size={15} /> Vender</button>}</td></tr>;
}

export function CounterSalePage() {
  const { agencyId, agencyName, session } = useAgentAgency();
  const { tripId = '' } = useParams();
  const [searchParams] = useSearchParams();
  const requestedDate = searchParams.get('fecha');
  const date = requestedDate && /^\d{4}-\d{2}-\d{2}$/.test(requestedDate) ? requestedDate : today();
  const navigate = useNavigate();
  const [map, setMap] = useState<TripSeatMap | null>(null);
  const [selected, setSelected] = useState<number[]>([]);
  const [passengers, setPassengers] = useState<Record<number, { dni: string; firstNames: string; lastNames: string; phone: string }>>({});
  const [departure, setDeparture] = useState<CounterDeparture | null>(null);
  const [method, setMethod] = useState<'Cash' | 'YapePlin' | 'Pos'>('Cash');
  const [amountReceived, setAmountReceived] = useState('');
  const [operationCode, setOperationCode] = useState('');
  const [result, setResult] = useState<CounterSaleResult | null>(null);
  const [whatsappConsent, setWhatsappConsent] = useState(true);
  const [whatsappRecipients, setWhatsappRecipients] = useState<string[]>([]);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [stage, setStage] = useState<'seats' | 'payment'>('seats');
  const [passengerMode, setPassengerMode] = useState<'per-seat' | 'single-holder'>('per-seat');
  const [holder, setHolder] = useState({ dni: '', firstNames: '', lastNames: '', phone: '' });
  const refresh = useCallback(async () => { if (!tripId) return; const fresh = await getTripSeatMap(tripId, session?.accessToken); setMap(fresh); }, [session, tripId]);
  useEffect(() => { let active = true; setLoading(true); Promise.all([getTripSeatMap(tripId, session?.accessToken), session ? getCounterDepartures(session.accessToken, agencyId, date) : Promise.reject(new Error('Sesión no disponible.'))]).then(([seatMap, dashboard]) => { if (!active) return; setMap(seatMap); setDeparture(dashboard.departures.find(item => item.tripId === tripId) ?? null); }).catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudo cargar el viaje.'); }).finally(() => { if (active) setLoading(false); }); return () => { active = false; }; }, [agencyId, date, session, tripId]);
  useEffect(() => { const id = window.setInterval(() => { void refresh().catch(() => undefined); }, 10_000); return () => window.clearInterval(id); }, [refresh]);
  useEffect(() => {
    if (!error || !error.toLocaleLowerCase('es-PE').includes('asiento')) return undefined;
    const timer = window.setTimeout(() => setError(''), 4_000);
    return () => window.clearTimeout(timer);
  }, [error]);
  useEffect(() => { const onKey = (event: KeyboardEvent) => { if (event.key === 'Escape') navigate('/agente'); if (event.key === 'F9') { event.preventDefault(); document.getElementById(stage === 'payment' ? 'confirm-counter-sale' : 'go-to-payment')?.click(); } }; window.addEventListener('keydown', onKey); return () => window.removeEventListener('keydown', onKey); }, [navigate, stage]);
  const seats = map?.seats ?? [];
  const selectedSeats = seats.filter(seat => selected.includes(seat.number));
  const total = (departure?.price ?? 0) * selected.length;
  function toggleSeat(number: number) {
    if (selected.includes(number)) {
      const next = selected.filter(value => value !== number);
      if (next.length < 2 && passengerMode === 'single-holder') {
        if (next.length === 1) {
          setPassengers(existing => {
            const person = existing[next[0]] ?? { dni: '', firstNames: '', lastNames: '', phone: '' };
            return { ...existing, [next[0]]: {
              dni: person.dni || holder.dni, firstNames: person.firstNames || holder.firstNames,
              lastNames: person.lastNames || holder.lastNames, phone: person.phone || holder.phone,
            } };
          });
        }
        setPassengerMode('per-seat');
      }
      setSelected(next);
      return;
    }
    if (selected.length >= 10) return;
    setPassengers(existing => ({ ...existing, [number]: existing[number] ?? { dni: '', firstNames: '', lastNames: '', phone: '' } }));
    setSelected([...selected, number].sort((a, b) => a - b));
  }
  function updatePassenger(seatNumber: number, field: 'dni' | 'firstNames' | 'lastNames' | 'phone', value: string) {
    setPassengers(current => {
      const existing = current[seatNumber];
      const empty = { dni: '', firstNames: '', lastNames: '', phone: '' };
      return { ...current, [seatNumber]: existing ? { ...existing, [field]: value } : { ...empty, [field]: value } };
    });
  }
  function updateHolder(field: 'dni' | 'firstNames' | 'lastNames' | 'phone', value: string) {
    setHolder(current => ({ ...current, [field]: value }));
  }
  function changePassengerMode(mode: 'per-seat' | 'single-holder') {
    if (mode === 'single-holder') {
      setHolder(passengers[selected[0]] ?? { dni: '', firstNames: '', lastNames: '', phone: '' });
    } else {
      setPassengers(current => {
        const next = { ...current };
        for (const seatNumber of selected) {
          const person = next[seatNumber] ?? { dni: '', firstNames: '', lastNames: '', phone: '' };
          next[seatNumber] = {
            dni: person.dni || holder.dni, firstNames: person.firstNames || holder.firstNames,
            lastNames: person.lastNames || holder.lastNames, phone: person.phone || holder.phone,
          };
        }
        return next;
      });
    }
    setPassengerMode(mode);
  }
  async function submitSale() {
    if (!session || !map || !departure) return;
    setBusy(true); setError('');
    try {
      const salePassengers = selected.map(seatNumber => passengerMode === 'single-holder' ? holder : passengers[seatNumber]);
      const response = await createCounterSale(session.accessToken, agencyId, {
        clientRequestId: newClientRequestId(), tripId, tripSeatIds: selectedSeats.map(seat => seat.tripSeatId),
        passengers: salePassengers.map(person => ({ dni: person.dni || null, firstNames: person.firstNames, lastNames: person.lastNames, phone: person.phone })),
        paymentMethod: method, amountReceived: method === 'Cash' ? Number(amountReceived) : null,
        operationCode: method === 'Cash' ? null : operationCode,
        whatsappConsent,
      });
      setWhatsappRecipients(whatsappConsent ? [...new Set(salePassengers.map(person => person.phone.replace(/\D/g, '')))] : []);
      setResult(response);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'No se pudo completar la venta.');
      if (reason instanceof Error && reason.message.includes('asiento')) await refresh().catch(() => undefined);
    } finally { setBusy(false); }
  }
  async function printPdf() {
    if (!result || !session) return;
    try { const blob = await downloadCounterSalePdf(session.accessToken, agencyId, result.saleId); const url = URL.createObjectURL(blob); window.open(url, '_blank', 'noopener,noreferrer'); window.setTimeout(() => URL.revokeObjectURL(url), 60_000); }
    catch (reason) { setError(reason instanceof Error ? reason.message : 'No se pudo abrir el PDF.'); }
  }
  function maskWhatsappPhone(phone: string) {
    const digits = phone.replace(/\D/g, '');
    return digits.length === 9 ? `${digits[0]}•• ••• ${digits.slice(-3)}` : `••• ••• ${digits.slice(-3)}`;
  }
  if (loading) return <State text="Cargando el mapa del viaje…" />;
  if (result) return <main className="mx-auto max-w-3xl space-y-5 p-6"><section className="rounded-3xl border border-neutral-200 bg-white p-8 text-center shadow-sm"><span className="mx-auto grid h-14 w-14 place-items-center rounded-full bg-green-100 text-green-700"><Check size={26} /></span><p className="mt-4 text-sm font-semibold text-green-700">Venta emitida</p><h1 className="mt-1 font-display text-3xl font-bold">{result.saleCode}</h1><p className="mt-2 text-neutral-600">{result.tickets.length} {result.tickets.length === 1 ? 'pasaje emitido' : 'pasajes emitidos'} · {methodLabel(result.paymentMethod)} · {result.saleCode}</p><div className="mt-3 space-y-1 text-sm text-neutral-600">{whatsappConsent ? whatsappRecipients.map(phone => <p key={phone}>Pasaje enviado por WhatsApp a {maskWhatsappPhone(phone)}</p>) : <p>No se envió por WhatsApp</p>}</div><div className="mt-6 flex flex-wrap justify-center gap-3"><button className={`${buttonClass} bg-primary-700 text-white`} onClick={() => void printPdf()} type="button"><Download size={16} /> Imprimir / descargar PDF</button><button className={`${buttonClass} border border-neutral-200 bg-white text-neutral-700`} onClick={() => navigate('/agente')} type="button">Nueva venta <kbd>F2</kbd></button></div></section><section aria-label="Pasajes emitidos" className="space-y-3">{result.tickets.map(ticket => <article className="rounded-2xl border border-neutral-200 bg-white p-5" key={ticket.code}><div className="flex justify-between gap-4"><div><p className="text-xs text-neutral-500">Código de pasaje</p><h2 className="font-bold">{ticket.code}</h2></div><p className="text-sm font-semibold">Asiento {ticket.seatNumber} · Piso {ticket.floor ?? 1}</p></div><p className="mt-3 text-sm text-neutral-700">{`${ticket.passengerFirstNames ?? ''} ${ticket.passengerLastNames ?? ''}`.trim()}{ticket.passengerDni ? ` · DNI: ${ticket.passengerDni}` : ''}</p></article>)}</section></main>;
  if (!map) return <State alert text={error || 'No se encontró el mapa de asientos.'} />;
  if (!departure) return <main className="mx-auto max-w-2xl space-y-4 p-6"><h1 className="font-display text-2xl font-bold">No encontramos esta salida</h1><p role="alert" className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">No encontramos esta salida. Vuelve a la ventanilla. No se puede cobrar sin confirmar el precio y la disponibilidad.</p><SeatLayoutView ariaLabel="Mapa de asientos del viaje" seats={seats} modelName={map.vehicleDisplayName} mode="preview" disabled /><p className="text-sm text-neutral-600">Cobrar no está disponible porque falta la información de esta salida.</p><button className={`${buttonClass} bg-primary-700 text-white`} disabled type="button">Cobrar</button><button className="inline-flex items-center gap-2 text-sm font-semibold text-primary-700" onClick={() => navigate('/agente')} type="button"><ArrowLeft size={16} /> Volver a ventanilla</button></main>;
  return <main className="mx-auto max-w-[1200px] min-w-0 space-y-5 p-6"><button className="inline-flex items-center gap-2 text-sm font-semibold text-primary-700" onClick={() => navigate('/agente')} type="button"><ArrowLeft size={16} /> Volver a ventanilla</button><div><p className="text-sm text-neutral-500">Nueva venta · {agencyName}</p><h1 className="mt-1 font-display text-3xl font-bold">{stage === 'seats' ? 'Venta de pasajes' : 'Cobro y emisión'}</h1><div className="mt-2 flex flex-wrap gap-x-5 gap-y-1 text-sm text-neutral-600"><span>Salida: {formatLimaTripDateTime(departure.departureAtUtc)}</span><span>Ruta: {departure.origin} – {departure.destination}</span><span>Vehículo: {departure.vehicleDisplayName}{departure.vehicleModelName !== departure.vehicleDisplayName ? ` · ${departure.vehicleModelName}` : ''}</span><span>Precio: {money(departure.price)}</span><span>Libres: {departure.availableSeats}</span></div></div>
    {error ? error.toLocaleLowerCase('es-PE').includes('asiento')
      ? <div role="status" className="fixed right-5 top-20 z-30 rounded-xl bg-red-700 px-4 py-3 text-sm font-medium text-white shadow-lg">{error}</div>
      : <div role="alert" className="rounded-xl border border-red-200 bg-red-50 p-3 text-sm text-red-800">{error}</div> : null}
    {stage === 'seats' ? <section className="grid gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(340px,420px)]">
      <div className="overflow-auto rounded-2xl border border-neutral-200 bg-white p-5"><SeatLayoutView ariaLabel="Mapa de asientos para venta" seats={seats} modelName={departure?.vehicleModelName ?? ''} mode="select" selectedNumbers={selected} onSeatToggle={toggleSeat} />
        <div aria-label="Leyenda de asientos" className="mt-4 flex flex-wrap justify-center gap-4 text-xs text-neutral-600">
          <span className="inline-flex items-center gap-2"><span aria-hidden="true" className="h-7 w-7 rounded-t-xl rounded-b-md border-2 border-primary-600 bg-white" />Libre</span>
          <span className="inline-flex items-center gap-2"><span aria-hidden="true" className="h-7 w-7 rounded-t-xl rounded-b-md border-2 border-primary-700 bg-primary-700" />Seleccionado</span>
          <span className="inline-flex items-center gap-2"><span aria-hidden="true" className="h-7 w-7 rounded-t-xl rounded-b-md border-2 border-dashed border-accent-500 bg-accent-100" />Retenido</span><span className="inline-flex items-center gap-2"><span aria-hidden="true" className="h-7 w-7 rounded-t-xl rounded-b-md border-2 border-neutral-200 bg-neutral-200 line-through" />Ocupado</span>
        </div><p className="mt-2 text-center text-xs text-neutral-500">Actualización automática cada 10 s</p>
      </div>
      <form className="space-y-3" onSubmit={event => { event.preventDefault(); setStage('payment'); }}>
        <div className="rounded-2xl border border-neutral-200 bg-white p-4"><h2 className="font-semibold">Datos de pasajeros</h2>
          {selected.length === 0 ? <p className="mt-3 text-sm text-neutral-500">Selecciona asientos para registrar a cada pasajero.</p> : null}
          {selected.length >= 2 ? <fieldset className="mt-3 space-y-2"><legend className="text-sm font-medium">¿Cómo quieres llenar los datos?</legend>
            <label className="flex cursor-pointer gap-2 text-sm"><input checked={passengerMode === 'per-seat'} name="passenger-mode" onChange={() => changePassengerMode('per-seat')} type="radio" /> <span><b>Un pasajero por asiento</b><span className="block text-xs text-neutral-500">Ingresa datos distintos para cada asiento.</span></span></label>
            <label className="flex cursor-pointer gap-2 text-sm"><input checked={passengerMode === 'single-holder'} name="passenger-mode" onChange={() => changePassengerMode('single-holder')} type="radio" /> <span><b>Un solo nombre para todos</b><span className="block text-xs text-neutral-500">Usa los mismos datos en los {selected.length} asientos.</span></span></label>
          </fieldset> : null}
          {selected.length > 0 && passengerMode === 'single-holder' && selected.length >= 2 ? <fieldset className="mt-3 grid gap-3 rounded-xl border border-neutral-100 p-3 sm:grid-cols-2"><legend className="px-1 text-sm font-semibold">Titular de los asientos</legend>
            <div className="col-span-full flex flex-wrap items-center gap-2 text-sm"><span>Asientos:</span>{selected.map(seat => <span className="rounded-lg bg-primary-50 px-2 py-1 font-semibold text-primary-800" key={seat}>{seat}</span>)}</div>
            <p className="col-span-full text-sm text-neutral-600">Estos datos se usarán en los {selected.length} asientos ({selected.length === 2 ? `${selected[0]} y ${selected[1]}` : `${selected.slice(0, -1).join(', ')} y ${selected[selected.length - 1]}`}).</p>
            <label className="text-sm">Nombres<input aria-label="Nombres titular" className={`${inputClass} mt-1`} required value={holder.firstNames} onChange={event => updateHolder('firstNames', event.target.value)} /></label>
            <label className="text-sm">Apellidos<input aria-label="Apellidos titular" className={`${inputClass} mt-1`} required value={holder.lastNames} onChange={event => updateHolder('lastNames', event.target.value)} /></label>
            <label className="text-sm">Celular (+51)<input aria-label="Celular titular" className={`${inputClass} mt-1`} inputMode="numeric" maxLength={9} pattern="9[0-9]{8}" required value={holder.phone} onChange={event => updateHolder('phone', event.target.value)} /></label>
            <label className="text-sm">DNI (opcional)<input aria-label="DNI titular" className={`${inputClass} mt-1`} inputMode="numeric" maxLength={8} pattern="[0-9]{8}" value={holder.dni} onChange={event => updateHolder('dni', event.target.value)} /></label>
            <p className="col-span-full text-xs text-neutral-500">Al abordar, la empresa puede pedir el DNI de cada viajero. Si viajan personas distintas, se recomienda un pasajero por asiento.</p>
          </fieldset> : selected.length > 0 ? selected.map(seatNumber => <fieldset className="mt-3 grid gap-3 rounded-xl border border-neutral-100 p-3 sm:grid-cols-2" key={seatNumber}><legend className="px-1 text-sm font-semibold">Asiento {seatNumber}</legend>
            <label className="text-sm">Nombres<input aria-label={`Nombres asiento ${seatNumber}`} className={`${inputClass} mt-1`} required value={passengers[seatNumber]?.firstNames ?? ''} onChange={event => updatePassenger(seatNumber, 'firstNames', event.target.value)} /></label>
            <label className="text-sm">Apellidos<input aria-label={`Apellidos asiento ${seatNumber}`} className={`${inputClass} mt-1`} required value={passengers[seatNumber]?.lastNames ?? ''} onChange={event => updatePassenger(seatNumber, 'lastNames', event.target.value)} /></label>
            <label className="text-sm">Celular (+51)<input aria-label={`Celular asiento ${seatNumber}`} className={`${inputClass} mt-1`} inputMode="numeric" maxLength={9} pattern="9[0-9]{8}" required value={passengers[seatNumber]?.phone ?? ''} onChange={event => updatePassenger(seatNumber, 'phone', event.target.value)} /></label>
            <label className="text-sm">DNI (opcional)<input aria-label={`DNI asiento ${seatNumber}`} className={`${inputClass} mt-1`} inputMode="numeric" maxLength={8} pattern="[0-9]{8}" value={passengers[seatNumber]?.dni ?? ''} onChange={event => updatePassenger(seatNumber, 'dni', event.target.value)} /></label>
          </fieldset>) : null}
        </div><div className="sticky bottom-0 rounded-2xl border border-neutral-200 bg-white p-4 shadow-lg"><p className="font-semibold">{selected.length} {selected.length === 1 ? 'pasaje' : 'pasajes'} × {money(departure?.price ?? 0)} = {money(total)}</p><div className="mt-3 flex justify-between gap-3"><button className={`${buttonClass} border border-neutral-200 bg-white`} onClick={() => navigate('/agente')} type="button">Cancelar <kbd>Esc</kbd></button><button id="go-to-payment" disabled={!selected.length || busy} className={`${buttonClass} bg-primary-700 text-white`} type="submit">Cobrar <kbd>F9</kbd></button></div></div></form></section> : null}
    {stage === 'payment' ? <section className="mx-auto max-w-xl rounded-2xl border border-neutral-200 bg-white p-6"><h2 className="text-xl font-bold">Total · {money(total)}</h2><p className="mt-1 text-sm text-neutral-500">{selected.length} {selected.length === 1 ? 'pasaje' : 'pasajes'} × {money(departure?.price ?? 0)}</p><fieldset className="mt-5"><legend className="text-sm font-medium">Método de pago</legend><div className="mt-2 grid grid-cols-3 gap-2">{([{ value: 'Cash', label: 'Efectivo', icon: <Banknote size={18} /> }, { value: 'YapePlin', label: 'Yape / Plin', icon: <Smartphone size={18} /> }, { value: 'Pos', label: 'Tarjeta POS', icon: <CreditCard size={18} /> }] as const).map(option => <button aria-pressed={method === option.value} className={`${buttonClass} h-auto min-h-16 flex-col border ${method === option.value ? 'border-primary-700 bg-primary-50 text-primary-800' : 'border-neutral-200 bg-white text-neutral-700'}`} key={option.value} onClick={() => setMethod(option.value)} type="button">{option.icon}<span>{option.label}</span></button>)}</div></fieldset><label className="mt-5 flex cursor-pointer items-start gap-3 text-sm text-neutral-700"><input aria-label="El pasajero acepta recibir su pasaje por WhatsApp" checked={whatsappConsent} className="mt-0.5 h-4 w-4 accent-primary-700" onChange={event => setWhatsappConsent(event.target.checked)} type="checkbox" /><span>El pasajero acepta recibir su pasaje por WhatsApp</span></label>{method === 'Cash' ? <><label className="mt-4 block text-sm font-medium">Monto recibido<input className={`${inputClass} mt-1`} min={total} step="0.01" type="number" value={amountReceived} onChange={event => setAmountReceived(event.target.value)} /></label><p className="mt-3 text-sm font-semibold">Vuelto: {Number(amountReceived) >= total ? money(Number(amountReceived) - total) : money(0)}</p></> : <label className="mt-4 block text-sm font-medium">Código de operación<input className={`${inputClass} mt-1`} minLength={4} maxLength={30} required value={operationCode} onChange={event => setOperationCode(event.target.value)} /></label>}<div className="mt-6 flex justify-between"><button className={`${buttonClass} border border-neutral-200 bg-white`} onClick={() => setStage('seats')} type="button">Atrás</button><button id="confirm-counter-sale" className={`${buttonClass} bg-primary-700 text-white`} disabled={busy || (method === 'Cash' ? Number(amountReceived) < total : operationCode.trim().length < 4 || operationCode.trim().length > 30)} onClick={() => void submitSale()} type="button">{busy ? <LoaderCircle className="animate-spin" size={16} /> : <Check size={16} />} Cobrar <kbd>F9</kbd></button></div></section> : null}
  </main>;
}

export function CounterSalesOperationsPage() {
  const { agencyId, session } = useAgentAgency();
  const [date, setDate] = useState(today);
  const [status, setStatus] = useState('');
  const [method, setMethod] = useState('');
  const [data, setData] = useState<CounterSalesDay | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [detail, setDetail] = useState<CounterSaleDetail | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);
  const [detailError, setDetailError] = useState('');
  async function showDetail(saleId: string) {
    if (!session) return;
    setDetailLoading(true); setDetailError('');
    try { setDetail(await getCounterSaleDetail(session.accessToken, agencyId, saleId)); }
    catch (reason) { setDetailError(reason instanceof Error ? reason.message : 'No se pudo cargar el detalle.'); }
    finally { setDetailLoading(false); }
  }
  useEffect(() => { let active = true; setLoading(true); if (!session || !agencyId) return () => { active = false; }; getCounterSales(session.accessToken, agencyId, { date, status, method }).then(result => { if (active) setData(result); }).catch(reason => { if (active) setError(reason instanceof Error ? reason.message : 'No se pudieron cargar las operaciones.'); }).finally(() => { if (active) setLoading(false); }); return () => { active = false; }; }, [agencyId, date, method, session, status]);
  const downloadPdf = async (saleId: string) => { if (!session) return; try { const blob = await downloadCounterSalePdf(session.accessToken, agencyId, saleId); const url = URL.createObjectURL(blob); window.open(url, '_blank', 'noopener,noreferrer'); window.setTimeout(() => URL.revokeObjectURL(url), 60_000); } catch (reason) { setDetailError(reason instanceof Error ? reason.message : 'No se pudo abrir el PDF.'); } };
  return <main className="mx-auto max-w-[1440px] min-w-0 space-y-5 p-6"><div><p className="text-sm text-neutral-500">Ventanilla · Mis operaciones</p><h1 className="mt-1 font-display text-3xl font-bold">Ventas del día</h1><p className="mt-1 text-sm text-neutral-500">{formatLimaDate(date)} · {data?.ticketsIssued ?? 0} {(data?.ticketsIssued ?? 0) === 1 ? 'pasaje' : 'pasajes'} · solo se muestran sus ventas</p></div><section className="grid gap-3 rounded-2xl border border-neutral-200 bg-white p-4 sm:grid-cols-3"><label className="text-sm">Fecha<input className={`${inputClass} mt-1`} type="date" value={date} onChange={event => setDate(event.target.value)} /></label><label className="text-sm">Estado<select className={`${inputClass} mt-1`} value={status} onChange={event => setStatus(event.target.value)}><option value="">Todos</option><option value="Issued">Emitidos</option></select></label><label className="text-sm">Método<select className={`${inputClass} mt-1`} value={method} onChange={event => setMethod(event.target.value)}><option value="">Todos</option><option value="Cash">Efectivo</option><option value="YapePlin">Yape/Plin</option><option value="Pos">Tarjeta POS</option></select></label></section><section className="overflow-hidden rounded-2xl border border-neutral-200 bg-white"><div className="flex flex-wrap gap-5 border-b border-neutral-100 p-4"><b>Total del día: {money(data?.totalSold ?? 0)}</b><span className="text-sm text-neutral-600">Pasajes: {data?.ticketsIssued ?? 0}</span>{Object.entries(data?.totalsByMethod ?? {}).map(([key, value]) => <span className="text-sm text-neutral-600" key={key}>{methodLabel(key)}: {money(value ?? 0)}</span>)}</div>{loading ? <State text="Cargando operaciones…" /> : error ? <State alert text={error} /> : !data?.sales.length ? <State text="No hay ventas para estos filtros." /> : <div className="overflow-x-auto"><table className="w-full min-w-[900px] text-left text-sm"><thead className="bg-neutral-50 text-xs uppercase text-neutral-500"><tr>{['Hora', 'Código', 'Pasajero', 'Viaje', 'Asientos', 'Método', 'Monto', 'Estado', 'Acción'].map(item => <th className="px-4 py-3" key={item}>{item}</th>)}</tr></thead><tbody>{data.sales.map(sale => <tr className="border-t border-neutral-100" key={sale.saleId}><td className="whitespace-nowrap px-4 py-3">{formatLimaTripDateTime(sale.createdAtUtc)}</td><td className="whitespace-nowrap px-4 py-3 font-semibold">{sale.saleCode}</td><td className="px-4 py-3">{sale.mainPassenger}</td><td className="px-4 py-3">{new Intl.DateTimeFormat('es-PE', { timeZone: 'America/Lima', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(new Date(sale.departureAtUtc))} {sale.destination}</td><td className="px-4 py-3">{sale.seatNumbers.join(', ')}</td><td className="px-4 py-3">{methodLabel(sale.method)}</td><td className="px-4 py-3">{money(sale.totalAmount)}</td><td className="px-4 py-3"><StatusBadge label={sale.status === 'Issued' ? 'Emitido' : sale.status} /></td><td className="whitespace-nowrap px-4 py-3 text-right"><div className="flex justify-end gap-2"><button aria-label={`Ver detalle de venta ${sale.saleCode}`} className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-neutral-200 px-2.5 text-xs font-semibold text-neutral-700 hover:bg-neutral-50" onClick={() => void showDetail(sale.saleId)} type="button"><Eye size={15} /> Ver detalle</button><button aria-label={`Descargar PDF de venta ${sale.saleCode}`} className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-neutral-200 px-2.5 text-xs font-semibold text-neutral-700 hover:bg-neutral-50" onClick={() => void downloadPdf(sale.saleId)} type="button"><Download size={15} /> PDF</button></div></td></tr>)}</tbody></table></div>}</section>{detailLoading ? <div role="status" className="fixed right-5 top-20 z-30 rounded-xl bg-neutral-900 px-4 py-3 text-sm text-white shadow-lg">Cargando detalle…</div> : null}{detailError ? <div role="alert" className="fixed right-5 top-20 z-30 rounded-xl bg-red-700 px-4 py-3 text-sm text-white shadow-lg">{detailError}</div> : null}{detail ? <div className="fixed inset-0 z-40 flex justify-end bg-neutral-900/30" onClick={() => setDetail(null)}><section aria-label="Detalle de venta" aria-modal="true" className="h-full w-full max-w-lg overflow-y-auto bg-white p-6 shadow-2xl" onClick={event => event.stopPropagation()} role="dialog"><div className="flex items-start justify-between"><div><p className="text-sm text-neutral-500">Detalle de venta</p><h2 className="mt-1 text-2xl font-bold">{detail.sale.saleCode}</h2></div><button aria-label="Cerrar detalle" className="rounded-lg p-2 hover:bg-neutral-100" onClick={() => setDetail(null)} type="button"><X size={18} /></button></div><dl className="mt-6 grid grid-cols-2 gap-4 text-sm"><div><dt className="text-neutral-500">Pasajero principal</dt><dd className="mt-1 font-medium">{detail.items[0]?.mainPassenger}</dd></div><div><dt className="text-neutral-500">Viaje</dt><dd className="mt-1 font-medium">{detail.items[0] ? `${formatLimaTripDateTime(detail.items[0].departureAtUtc)} · ${detail.items[0].destination}` : '—'}</dd></div><div><dt className="text-neutral-500">Asientos</dt><dd className="mt-1 font-medium">{detail.sale.tickets.map(ticket => ticket.seatNumber).join(', ')}</dd></div><div><dt className="text-neutral-500">Método</dt><dd className="mt-1 font-medium">{methodLabel(detail.sale.paymentMethod)}</dd></div><div><dt className="text-neutral-500">Total</dt><dd className="mt-1 font-medium">{money(detail.sale.totalAmount)}</dd></div></dl><h3 className="mt-6 font-semibold">Pasajes emitidos</h3><ul className="mt-2 divide-y divide-neutral-100">{detail.sale.tickets.map(ticket => <li className="flex justify-between py-3 text-sm" key={ticket.code}><span>Asiento {ticket.seatNumber}</span><b>{ticket.code}</b></li>)}</ul></section></div> : null}</main>;
}

function Kpi({ icon, label, value, detail }: { icon: React.ReactNode; label: string; value: string; detail?: string }) { return <div className="rounded-2xl border border-neutral-200 bg-white p-4 shadow-sm"><div className="flex items-center gap-2 text-sm text-neutral-500">{icon}{label}</div><p className="mt-3 text-2xl font-bold tabular-nums text-neutral-900">{value}</p>{detail ? <p className="mt-1 text-xs text-neutral-500">{detail}</p> : null}</div>; }
function State({ text, alert = false }: { text: string; alert?: boolean }) { return <div className="p-8 text-center text-sm text-neutral-500" role={alert ? 'alert' : 'status'}>{text}</div>; }
function StatusBadge({ label }: { label: string }) { const issued = label === 'Emitido' || label === 'Issued'; const cancelled = label === 'Cancelado'; return <span className={`inline-flex items-center gap-1 rounded-full px-2.5 py-1 text-xs font-semibold ${issued ? 'bg-green-100 text-green-700' : cancelled ? 'bg-red-100 text-red-700' : 'bg-neutral-100 text-neutral-600'}`}>{issued ? <Check aria-hidden="true" size={13} /> : cancelled ? <X aria-hidden="true" size={13} /> : <Clock3 aria-hidden="true" size={13} />}{label}</span>; }
