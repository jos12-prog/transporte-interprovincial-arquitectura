import { FormEvent, KeyboardEvent, useEffect, useRef, useState } from 'react';
import { ArrowRight, BusFront, LoaderCircle, Send, Sparkles, Users, X } from 'lucide-react';
import { Link } from 'react-router-dom';
import { formatLimaTime, formatPrice } from '@/api/trips';
import { queryTravelAssistant, TravelAssistantApiError, type TravelAssistantContext, type TravelAssistantResponse } from '@/api/travelAssistant';
import { saveTripContext } from '@/lib/tripContextSession';
import { userFacingMessage } from '@/lib/userFacingError';
import { ErrorState } from '@/components/passenger/ErrorState';

const EXAMPLES = ['Mañana a Huanta en la tarde', 'El sábado a Puquio, máximo 30 soles', '¿Qué buses hay hoy a San Miguel?', '¿Cómo hago la reserva?'];
interface Turn { prompt: string; response?: TravelAssistantResponse; error?: string; }

export function AssistantPanel({ onClose }: { onClose: () => void }) {
  const [message, setMessage] = useState('');
  const [turns, setTurns] = useState<Turn[]>([]);
  const [loading, setLoading] = useState(false);
  const [context, setContext] = useState<TravelAssistantContext | null>(null);
  const dialogRef = useRef<HTMLElement>(null);
  const inputRef = useRef<HTMLTextAreaElement>(null);
  const triggerRef = useRef<HTMLElement | null>(null);

  useEffect(() => {
    triggerRef.current = document.activeElement as HTMLElement | null;
    inputRef.current?.focus();
    return () => triggerRef.current?.focus();
  }, []);
  useEffect(() => {
    const keydown = (event: globalThis.KeyboardEvent) => {
      if (event.key === 'Escape') { event.preventDefault(); onClose(); return; }
      if (event.key !== 'Tab' || !dialogRef.current) return;
      const nodes = [...dialogRef.current.querySelectorAll<HTMLElement>('button:not([disabled]),textarea:not([disabled]),a[href]')];
      if (!nodes.length) return;
      if (event.shiftKey && document.activeElement === nodes[0]) { event.preventDefault(); nodes.at(-1)?.focus(); }
      else if (!event.shiftKey && document.activeElement === nodes.at(-1)) { event.preventDefault(); nodes[0].focus(); }
    };
    document.addEventListener('keydown', keydown);
    return () => document.removeEventListener('keydown', keydown);
  }, [onClose]);

  async function submit(event?: FormEvent, value = message, useContext = true) {
    event?.preventDefault();
    const prompt = value.trim();
    if (prompt.length < 3 || prompt.length > 300 || loading) return;
    const index = turns.length;
    setMessage(''); setLoading(true); setTurns(current => [...current, { prompt }]);
    try {
      const response = await queryTravelAssistant(prompt, useContext ? context ?? undefined : undefined);
      if (!response.clarificationQuestion && response.interpretation.destination && response.interpretation.date)
        setContext(response.interpretation);
      setTurns(current => current.map((turn, turnIndex) => turnIndex === index ? { ...turn, response } : turn));
    } catch (error) {
      const text = error instanceof TravelAssistantApiError
        ? error.status === 429 ? 'Hiciste muchas consultas. Espera un minuto.' : error.status === 503 ? 'El asistente no está disponible ahora. Usa el buscador.' : 'No pudimos interpretar tu consulta. Inténtalo otra vez.'
        : userFacingMessage(error, 'No pudimos conectar con el asistente. Inténtalo otra vez.');
      setTurns(current => current.map((turn, turnIndex) => turnIndex === index ? { ...turn, error: text } : turn));
    } finally { setLoading(false); }
  }

  function inputKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key === 'Enter' && !event.shiftKey) { event.preventDefault(); void submit(undefined, message); }
  }

  return <>
    <div aria-hidden="true" className="fixed inset-0 z-40 bg-neutral-950/30" />
    <section ref={dialogRef} role="dialog" aria-modal="true" aria-labelledby="assistant-title" className="fixed inset-x-0 bottom-0 top-0 z-50 flex flex-col bg-white shadow-layered motion-safe:animate-menu-in motion-reduce:animate-none sm:inset-y-4 sm:left-auto sm:right-4 sm:w-[min(28rem,calc(100vw-2rem))] sm:rounded-card sm:border sm:border-neutral-200">
      <header className="flex items-center justify-between border-b border-neutral-200 px-5 py-4">
        <div className="flex items-center gap-3"><span className="grid h-10 w-10 place-items-center rounded-button bg-primary-100 text-primary-800"><Sparkles aria-hidden="true" size={20} /></span><div><h2 id="assistant-title" className="font-display text-lg font-bold text-neutral-900">Asistente de viaje</h2><p className="text-xs text-neutral-600">Encuentra una salida con tus palabras</p></div></div>
        <button type="button" onClick={onClose} aria-label="Cerrar asistente" className="grid h-11 w-11 place-items-center rounded-button text-neutral-600 hover:bg-neutral-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-primary-600"><X aria-hidden="true" size={20} /></button>
      </header>
      <div className="min-h-0 flex-1 space-y-4 overflow-y-auto px-5 py-4" role="log" aria-live="polite" aria-label="Conversación con el asistente">
        {!turns.length ? <div><p className="text-sm leading-relaxed text-neutral-700">Cuéntame a dónde quieres viajar y te mostraré las salidas disponibles.</p><p className="mt-4 text-xs font-semibold text-neutral-500">PRUEBA CON</p><div className="mt-2 flex flex-wrap gap-2">{EXAMPLES.map(example => <button key={example} type="button" disabled={loading} onClick={() => void submit(undefined, example)} className="rounded-pill border border-neutral-200 px-3 py-2 text-left text-sm text-neutral-700 hover:border-primary-300 hover:bg-primary-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-primary-600">{example}</button>)}</div></div> : null}
        {turns.map((turn, index) => <div key={`${turn.prompt}-${index}`} className="space-y-3">
          <p className="ml-auto max-w-[90%] rounded-card bg-primary-800 px-4 py-3 text-sm text-white">{turn.prompt}</p>
          {turn.response ? <div className="max-w-full rounded-card bg-neutral-50 p-4 text-sm text-neutral-800">
            <div className="flex items-start gap-2"><Sparkles aria-hidden="true" className="mt-0.5 shrink-0 text-primary-700" size={15} /><p className="leading-relaxed">{turn.response.reply}</p></div>
            {turn.response.faqTopic ? <Link to="/pasajero/ayuda" className="mt-2 inline-flex min-h-8 items-center text-sm font-semibold text-primary-700 underline underline-offset-4">Ver ayuda</Link> : null}
            {!turn.response.trips.length && !turn.response.clarificationQuestion && !turn.response.faqTopic ? <div className="mt-3 flex flex-wrap gap-2">
              <button type="button" onClick={() => void submit(undefined, '¿Y para mañana?')} className="rounded-pill border border-primary-200 bg-white px-3 py-1.5 text-xs font-semibold text-primary-800 hover:bg-primary-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-primary-600">Probar mañana</button>
              <button type="button" onClick={() => { setContext(null); setMessage('Quiero viajar a '); inputRef.current?.focus(); }} className="rounded-pill border border-neutral-300 bg-white px-3 py-1.5 text-xs font-semibold text-neutral-700 hover:bg-neutral-100 focus-visible:outline focus-visible:outline-2 focus-visible:outline-primary-600">Ver otra ruta</button>
            </div> : null}
            {turn.response.trips.map(trip => {
              const interpretation = turn.response!.interpretation;
              const origin = interpretation.origin ?? 'Ayacucho'; const destination = interpretation.destination ?? trip.destination; const date = interpretation.date ?? '';
              const params = new URLSearchParams({ origin, destination, date });
              if (interpretation.departureFrom) params.set('departureFrom', interpretation.departureFrom);
              if (interpretation.departureTo) params.set('departureTo', interpretation.departureTo);
              if (interpretation.maxPrice) params.set('maxPrice', String(interpretation.maxPrice));
              return <article key={trip.tripId} className="mt-3 rounded-button border border-neutral-200 bg-white p-3">
                <div className="flex items-center justify-between gap-2"><div className="min-w-0"><h3 className="truncate font-semibold text-neutral-900">{trip.companyName}</h3><p className="truncate text-xs text-neutral-600">{trip.origin} – {trip.destination}</p></div><span className="shrink-0 font-display text-lg font-bold">{formatPrice(trip.price, trip.currency)}</span></div>
                <p className="mt-2 flex items-center gap-2 text-sm text-neutral-700"><span>{formatLimaTime(trip.departureAtUtc)} – {formatLimaTime(trip.arrivalAtUtc)}</span><span className="truncate">{trip.vehicleDisplayName && trip.vehicleDisplayName !== trip.vehicleModelName ? `${trip.vehicleDisplayName} · ` : ''}{trip.vehicleModelName}</span></p>
                <p className="mt-1 flex items-center gap-1.5 text-xs text-neutral-600"><Users aria-hidden="true" size={14} />{trip.availableSeats} asientos libres</p>
                <Link to={`/pasajero/viajes/${encodeURIComponent(trip.tripId)}/asientos`} state={{ trip, search: params.toString() }} onClick={() => saveTripContext(trip, params.toString())} className="mt-3 inline-flex min-h-10 items-center justify-center gap-2 rounded-button bg-accent-500 px-4 text-sm font-bold text-neutral-900 hover:bg-accent-600 focus-visible:outline focus-visible:outline-2 focus-visible:outline-primary-700"><BusFront aria-hidden="true" size={16} />Elegir asiento</Link>
              </article>;
            })}
            {turn.response.trips.length ? <Link to={`/pasajero/resultados?${new URLSearchParams({ origin: turn.response.interpretation.origin ?? 'Ayacucho', destination: turn.response.interpretation.destination ?? '', date: turn.response.interpretation.date ?? '', ...(turn.response.interpretation.departureFrom ? { departureFrom: turn.response.interpretation.departureFrom } : {}), ...(turn.response.interpretation.departureTo ? { departureTo: turn.response.interpretation.departureTo } : {}), ...(turn.response.interpretation.maxPrice ? { maxPrice: String(turn.response.interpretation.maxPrice) } : {}) }).toString()}`} className="mt-3 inline-flex items-center gap-1 text-sm font-semibold text-primary-700 underline underline-offset-4">Ver todos en resultados <ArrowRight aria-hidden="true" size={15} /></Link> : null}
          </div> : null}
          {turn.error ? <ErrorState title={turn.error.startsWith('Hiciste') ? 'Espera un momento' : turn.error.startsWith('El asistente') ? 'Asistente no disponible' : 'No pudimos completar la consulta'} message={turn.error} action={turn.error.includes('Usa el buscador') ? <Link className="font-semibold text-primary-700 underline" to="/pasajero">Ir al buscador</Link> : undefined} /> : null}
        </div>)}
        {loading ? <p className="flex items-center gap-2 text-sm text-neutral-600"><LoaderCircle aria-hidden="true" className="animate-spin motion-reduce:animate-none" size={16} />Buscando viajes…</p> : null}
      </div>
      <form onSubmit={event => void submit(event)} className="border-t border-neutral-200 px-5 pb-[max(1rem,env(safe-area-inset-bottom))] pt-4">
        <label htmlFor="assistant-message" className="sr-only">¿A dónde quieres viajar?</label>
        <textarea id="assistant-message" ref={inputRef} rows={3} maxLength={300} value={message} onChange={event => setMessage(event.target.value)} onKeyDown={inputKeyDown} placeholder="Ej.: Quiero ir mañana a Huanta…" className="w-full resize-none rounded-button border border-neutral-200 p-3 text-base text-neutral-900 outline-none focus:border-primary-600 focus:ring-4 focus:ring-primary-100" />
        <div className="mt-2 flex items-center justify-between"><span className="text-xs tabular-nums text-neutral-500">{message.length}/300</span><button type="submit" disabled={loading || message.trim().length < 3} className="inline-flex min-h-11 items-center gap-2 rounded-button bg-primary-800 px-4 text-sm font-bold text-white hover:bg-primary-900 disabled:cursor-not-allowed disabled:opacity-50 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600"><Send aria-hidden="true" size={16} />Enviar</button></div>
        <p className="mt-3 text-center text-xs leading-relaxed text-neutral-500">Respuestas interpretadas con IA. Verifica el viaje antes de pagar.</p>
      </form>
    </section>
  </>;
}
