import { ArrowLeftRight, CalendarDays, ChevronDown, MapPin, Search } from 'lucide-react';
import { FormEvent, useEffect, useId, useState } from 'react';
import { limaToday } from '@/api/trips';
import { CITIES, DEFAULT_DESTINATION, DEFAULT_ORIGIN } from '@/lib/passengerCatalog';

export interface SearchValues {
  origin: string;
  destination: string;
  date: string;
}

export interface SearchFormProps {
  initialOrigin?: string;
  initialDestination?: string;
  initialDate?: string;
  onSubmit: (values: SearchValues) => void;
  /** Avisa cada vez que cambia la selección (por ejemplo, para resaltar la ruta en el mapa). */
  onChange?: (values: SearchValues) => void;
  variant?: 'hero' | 'compact';
  submitLabel?: string;
}

export const SAME_CITY_MESSAGE = 'El origen y el destino deben ser distintos.';

/** Suma días a una fecha `AAAA-MM-DD` sin depender de la zona horaria del navegador. */
export function addDays(dateKey: string, days: number): string {
  const date = new Date(`${dateKey}T12:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

const fieldClass = 'h-12 w-full appearance-none rounded-button border border-neutral-200 bg-white pl-10 pr-9 text-base font-normal text-neutral-900 outline-none transition-[border-color,box-shadow] duration-fast focus:border-primary-600 focus:ring-4 focus:ring-primary-100 aria-[invalid=true]:border-danger-600';
const chipClass = 'inline-flex h-11 items-center rounded-pill border px-4 text-sm font-semibold transition-[transform,background-color,color,border-color] duration-press ease-brand-out active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600';

export function SearchForm({ initialOrigin = DEFAULT_ORIGIN, initialDestination = DEFAULT_DESTINATION, initialDate, onSubmit, onChange, variant = 'hero', submitLabel = 'Buscar pasajes' }: SearchFormProps) {
  const id = useId();
  const today = limaToday();
  const tomorrow = addDays(today, 1);
  const [origin, setOrigin] = useState(initialOrigin);
  const [destination, setDestination] = useState(initialDestination);
  const [date, setDate] = useState(initialDate ?? today);
  const [error, setError] = useState<string | null>(null);
  const compact = variant === 'compact';
  const errorId = `${id}-error`;

  useEffect(() => { onChange?.({ origin, destination, date }); }, [origin, destination, date, onChange]);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (origin === destination) {
      setError(SAME_CITY_MESSAGE);
      return;
    }
    setError(null);
    onSubmit({ origin, destination, date });
  }

  function swap() {
    setOrigin(destination);
    setDestination(origin);
    setError(null);
  }

  const invalid = error ? true : undefined;
  const describedBy = error ? errorId : undefined;

  return (
    <form
      onSubmit={handleSubmit}
      aria-label="Buscar viajes"
      className={`grid gap-x-2 gap-y-3 rounded-card border border-neutral-200 bg-white p-4 text-neutral-900 ${compact ? 'shadow-sm lg:grid-cols-[minmax(0,1fr)_44px_minmax(0,1fr)_minmax(0,.9fr)_auto] lg:items-end lg:gap-x-3' : 'shadow-lg sm:p-5'} grid-cols-[minmax(0,1fr)_44px] ${compact ? '' : 'sm:grid-cols-[minmax(0,1fr)_44px_minmax(0,1fr)]'}`}
    >
      <div className={`col-start-1 row-start-1 ${compact ? 'lg:col-start-1' : ''}`}>
        <label htmlFor={`${id}-origin`} className="text-sm font-semibold text-neutral-600">Origen</label>
        <span className="relative mt-1.5 block">
          <MapPin aria-hidden="true" className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-primary-600" size={18} />
          <select id={`${id}-origin`} className={fieldClass} value={origin} aria-invalid={invalid} aria-describedby={describedBy} onChange={event => { setOrigin(event.target.value); setError(null); }}>
            {CITIES.map(city => <option key={city} value={city}>{city}</option>)}
          </select>
          <ChevronDown aria-hidden="true" className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-neutral-500" size={18} />
        </span>
      </div>

      <button
        type="button"
        onClick={swap}
        aria-label="Intercambiar origen y destino"
        className={`col-start-2 row-span-2 row-start-1 grid h-11 w-11 place-items-center self-center rounded-button border border-neutral-200 bg-white text-primary-700 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-50 active:scale-[.94] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600 ${compact ? 'lg:row-span-1 lg:row-start-1 lg:self-end' : 'sm:row-span-1 sm:self-end'}`}
      >
        <ArrowLeftRight aria-hidden="true" className={compact ? 'rotate-90 lg:rotate-0' : 'rotate-90 sm:rotate-0'} size={18} />
      </button>

      <div className={`col-start-1 row-start-2 ${compact ? 'lg:col-start-3 lg:row-start-1' : 'sm:col-start-3 sm:row-start-1'}`}>
        <label htmlFor={`${id}-destination`} className="text-sm font-semibold text-neutral-600">Destino</label>
        <span className="relative mt-1.5 block">
          <MapPin aria-hidden="true" className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-primary-600" size={18} />
          <select id={`${id}-destination`} className={fieldClass} value={destination} aria-invalid={invalid} aria-describedby={describedBy} onChange={event => { setDestination(event.target.value); setError(null); }}>
            {CITIES.map(city => <option key={city} value={city}>{city}</option>)}
          </select>
          <ChevronDown aria-hidden="true" className="pointer-events-none absolute right-3 top-1/2 -translate-y-1/2 text-neutral-500" size={18} />
        </span>
      </div>

      <div className={`col-span-full ${compact ? 'lg:col-span-1 lg:col-start-4 lg:row-start-1' : ''}`}>
        <label htmlFor={`${id}-date`} className="text-sm font-semibold text-neutral-600">Fecha de viaje</label>
        <div className={`mt-1.5 flex flex-wrap items-center gap-2 ${compact ? 'lg:block' : ''}`}>
          <span className="relative block min-w-[11rem] flex-1">
            <CalendarDays aria-hidden="true" className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-primary-600" size={18} />
            <input id={`${id}-date`} type="date" min={today} required value={date} onChange={event => setDate(event.target.value)} className={`${fieldClass} pr-3`} />
          </span>
          {compact ? null : (
            <div className="flex gap-2" role="group" aria-label="Atajos de fecha">
              <button type="button" aria-pressed={date === today} onClick={() => setDate(today)} className={`${chipClass} ${date === today ? 'border-accent-500 bg-accent-50 text-neutral-900' : 'border-neutral-200 bg-white text-neutral-700 hover-fine:bg-neutral-50'}`}>Hoy</button>
              <button type="button" aria-pressed={date === tomorrow} onClick={() => setDate(tomorrow)} className={`${chipClass} ${date === tomorrow ? 'border-accent-500 bg-accent-50 text-neutral-900' : 'border-neutral-200 bg-white text-neutral-700 hover-fine:bg-neutral-50'}`}>Mañana</button>
            </div>
          )}
        </div>
      </div>

      <button
        type="submit"
        className={`col-span-full flex h-12 items-center justify-center gap-2 rounded-button bg-accent-500 px-6 text-base font-bold text-neutral-900 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-accent-600 active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-900 ${compact ? 'lg:col-span-1 lg:col-start-5 lg:row-start-1' : ''}`}
      >
        <Search aria-hidden="true" size={18} /> {submitLabel}
      </button>

      {error ? <p id={errorId} role="alert" className="col-span-full rounded-button bg-danger-50 px-4 py-3 text-sm font-medium text-danger-700">{error}</p> : null}
    </form>
  );
}
