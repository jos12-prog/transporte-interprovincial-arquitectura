import { ArrowLeft, CalendarDays, ChevronDown, SlidersHorizontal } from 'lucide-react';
import { FormEvent, useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { formatLimaDate, searchTrips, TripSearchCriteria, TripSearchResult } from '@/api/trips';
import { EmptyState } from '@/components/passenger/EmptyState';
import { ErrorState } from '@/components/passenger/ErrorState';
import { addDays, SearchForm, type SearchValues } from '@/components/passenger/SearchForm';
import { TripCard, TripCardSkeleton } from '@/components/passenger/TripCard';
import { userFacingMessage } from '@/lib/userFacingError';

function readCriteria(params: URLSearchParams): TripSearchCriteria {
  return {
    origin: params.get('origin') ?? '',
    destination: params.get('destination') ?? '',
    date: params.get('date') ?? '',
    companyId: params.get('companyId') || undefined,
    agencyId: params.get('agencyId') || undefined,
    departureFrom: params.get('departureFrom') || undefined,
    departureTo: params.get('departureTo') || undefined,
    minPrice: params.get('minPrice') || undefined,
    maxPrice: params.get('maxPrice') || undefined,
  };
}

export function TripResultsPage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const queryString = searchParams.toString();
  const criteria = useMemo(() => readCriteria(new URLSearchParams(queryString)), [queryString]);
  const [trips, setTrips] = useState<TripSearchResult[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [retry, setRetry] = useState(0);
  const [sortBy, setSortBy] = useState<'departure' | 'price'>('departure');
  const [companyId, setCompanyId] = useState(criteria.companyId ?? '');
  const [agencyId, setAgencyId] = useState(criteria.agencyId ?? '');
  const [departureFrom, setDepartureFrom] = useState(criteria.departureFrom ?? '');
  const [departureTo, setDepartureTo] = useState(criteria.departureTo ?? '');
  const [minPrice, setMinPrice] = useState(criteria.minPrice ?? '');
  const [maxPrice, setMaxPrice] = useState(criteria.maxPrice ?? '');
  const [editingSearch, setEditingSearch] = useState(false);
  const [filtersOpen, setFiltersOpen] = useState(false);

  useEffect(() => {
    setCompanyId(criteria.companyId ?? '');
    setAgencyId(criteria.agencyId ?? '');
    setDepartureFrom(criteria.departureFrom ?? '');
    setDepartureTo(criteria.departureTo ?? '');
    setMinPrice(criteria.minPrice ?? '');
    setMaxPrice(criteria.maxPrice ?? '');
  }, [criteria]);

  useEffect(() => {
    const controller = new AbortController();
    if (!criteria.origin || !criteria.destination || !criteria.date) {
      setTrips([]);
      setError('Completa origen, destino y fecha para consultar las salidas.');
      setLoading(false);
      return () => controller.abort();
    }

    setLoading(true);
    setError(null);
    searchTrips(criteria, controller.signal)
      .then(setTrips)
      .catch(reason => {
        if (!controller.signal.aborted) {
          setError(userFacingMessage(reason, 'No pudimos buscar viajes. Inténtalo de nuevo.'));
          setTrips([]);
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [criteria, retry]);

  function applyFilters(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const next = new URLSearchParams({ origin: criteria.origin, destination: criteria.destination, date: criteria.date });
    const filters = { companyId, agencyId, departureFrom, departureTo, minPrice, maxPrice };
    Object.entries(filters).forEach(([key, value]) => {
      if (value) next.set(key, value);
    });
    setSearchParams(next);
  }

  function changeSearch({ origin, destination, date }: SearchValues) {
    setSearchParams(new URLSearchParams({ origin, destination, date }));
    setEditingSearch(false);
  }

  function searchNextDay() {
    setSearchParams(new URLSearchParams({ origin: criteria.origin, destination: criteria.destination, date: addDays(criteria.date, 1) }));
  }

  const sortedTrips = [...trips].sort((left, right) => sortBy === 'price'
    ? left.price - right.price
    : new Date(left.departureAtUtc).getTime() - new Date(right.departureAtUtc).getTime());
  const companies = [...new Map(trips.map(trip => [trip.companyId, trip.companyName])).entries()];
  const agencies = [...new Map(trips.map(trip => [trip.agencyId, trip.agencyName])).entries()];

  if (!criteria.origin || !criteria.destination || !criteria.date) {
    return (
      <section className="mx-auto max-w-container px-page-gutter py-10">
        <EmptyState
          title="Prepara tu búsqueda"
          description="Elige origen, destino y fecha para ver los viajes disponibles."
          action={<Link to="/pasajero" className="inline-flex h-12 items-center gap-2 rounded-button bg-accent-500 px-5 font-bold text-neutral-900 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-accent-600 active:scale-[.97]"><ArrowLeft aria-hidden="true" size={18} /> Buscar viajes</Link>}
        />
      </section>
    );
  }

  const fieldClass = 'mt-1.5 h-11 w-full rounded-button border border-neutral-200 bg-white px-3 text-base font-normal text-neutral-900 outline-none transition-[border-color,box-shadow] duration-fast focus:border-primary-600 focus:ring-4 focus:ring-primary-100';
  const smallFieldClass = 'mt-1 h-11 w-full rounded-button border border-neutral-200 bg-white px-2 text-base text-neutral-900 outline-none transition-[border-color,box-shadow] duration-fast focus:border-primary-600 focus:ring-4 focus:ring-primary-100';
  const toggleClass = 'inline-flex h-11 items-center gap-2 rounded-button border border-neutral-200 bg-white px-4 text-sm font-semibold text-neutral-900 transition-transform duration-press ease-brand-out active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600 lg:hidden';

  return (
    <div className="mx-auto max-w-container px-page-gutter pb-16 pt-6 sm:pt-8">
      <header>
        <h1 className="font-display text-[clamp(1.6rem,4.5vw,2.25rem)] font-extrabold leading-tight tracking-tight text-neutral-900">{criteria.origin} <span aria-hidden="true">→</span><span className="sr-only"> a </span> {criteria.destination}</h1>
        <p className="mt-1 text-neutral-600">
          {formatLimaDate(criteria.date)}{error ? '' : ` · ${loading ? 'Buscando salidas' : `${trips.length} ${trips.length === 1 ? 'salida disponible' : 'salidas disponibles'}`}`}
        </p>
      </header>

      <section aria-label="Resumen de tu búsqueda" className="mt-5">
        <button type="button" aria-expanded={editingSearch} aria-controls="results-search" onClick={() => setEditingSearch(open => !open)} className={`${toggleClass} w-full justify-between`}>
          <span className="inline-flex items-center gap-2"><CalendarDays aria-hidden="true" size={18} className="text-primary-600" />{editingSearch ? 'Ocultar búsqueda' : 'Cambiar ruta o fecha'}</span>
          <ChevronDown aria-hidden="true" size={18} className={`transition-transform duration-base ease-brand-out ${editingSearch ? 'rotate-180' : ''}`} />
        </button>
        <div id="results-search" className={`${editingSearch ? 'mt-3 block' : 'hidden'} lg:mt-0 lg:block`}>
          <SearchForm key={`${criteria.origin}|${criteria.destination}|${criteria.date}`} variant="compact" initialOrigin={criteria.origin} initialDestination={criteria.destination} initialDate={criteria.date} submitLabel="Actualizar búsqueda" onSubmit={changeSearch} />
        </div>
      </section>

      <div className="mt-6 grid gap-5 lg:grid-cols-[260px_minmax(0,1fr)] lg:items-start">
        <div>
          <button type="button" aria-expanded={filtersOpen} aria-controls="results-filters" onClick={() => setFiltersOpen(open => !open)} className={`${toggleClass} w-full justify-between`}>
            <span className="inline-flex items-center gap-2"><SlidersHorizontal aria-hidden="true" size={18} className="text-primary-600" />Filtros</span>
            <ChevronDown aria-hidden="true" size={18} className={`transition-transform duration-base ease-brand-out ${filtersOpen ? 'rotate-180' : ''}`} />
          </button>
          <aside id="results-filters" aria-label="Filtros" className={`${filtersOpen ? 'mt-3 block' : 'hidden'} h-fit rounded-card border border-neutral-200 bg-white shadow-sm lg:mt-0 lg:block`}>
            <form onSubmit={applyFilters}>
              <div className="border-b border-neutral-200 p-5">
                <h2 className="font-display text-base font-bold text-neutral-900">Filtros</h2>
                <label htmlFor="filter-company" className="mt-4 block text-sm font-semibold text-neutral-600">Empresa</label>
                <select id="filter-company" value={companyId} onChange={event => setCompanyId(event.target.value)} className={fieldClass}>
                    <option value="">Todas las empresas</option>
                    {companies.map(([id, name]) => <option key={id} value={id}>{name}</option>)}
                </select>
                <label htmlFor="filter-agency" className="mt-4 block text-sm font-semibold text-neutral-600">Agencia</label>
                <select id="filter-agency" value={agencyId} onChange={event => setAgencyId(event.target.value)} className={fieldClass}>
                    <option value="">Todas las agencias</option>
                    {agencies.map(([id, name]) => <option key={id} value={id}>{name}</option>)}
                </select>
              </div>
              <div className="border-b border-neutral-200 p-5">
                <h3 className="text-sm font-semibold text-neutral-900">Horario de salida</h3>
                <div className="mt-3 grid grid-cols-2 gap-2">
                  <div><label htmlFor="filter-from" className="text-xs text-neutral-600">Salida desde</label><input id="filter-from" type="time" value={departureFrom} onChange={event => setDepartureFrom(event.target.value)} className={`${smallFieldClass} tabular-nums`} /></div>
                  <div><label htmlFor="filter-to" className="text-xs text-neutral-600">Salida hasta</label><input id="filter-to" type="time" value={departureTo} onChange={event => setDepartureTo(event.target.value)} className={`${smallFieldClass} tabular-nums`} /></div>
                </div>
              </div>
              <div className="p-5">
                <h3 className="text-sm font-semibold text-neutral-900">Precio por pasajero</h3>
                <div className="mt-3 grid grid-cols-2 gap-2">
                  <div><label htmlFor="filter-min" className="text-xs text-neutral-600">Precio mínimo</label><input id="filter-min" type="number" inputMode="decimal" min="0" step="0.01" value={minPrice} onChange={event => setMinPrice(event.target.value)} placeholder="S/ mínimo" className={`${smallFieldClass} tabular-nums`} /></div>
                  <div><label htmlFor="filter-max" className="text-xs text-neutral-600">Precio máximo</label><input id="filter-max" type="number" inputMode="decimal" min="0" step="0.01" value={maxPrice} onChange={event => setMaxPrice(event.target.value)} placeholder="S/ máximo" className={`${smallFieldClass} tabular-nums`} /></div>
                </div>
              </div>
              <div className="px-5 pb-5">
                <button type="submit" className="h-11 w-full rounded-button border-2 border-primary-600 px-4 font-semibold text-primary-700 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-primary-50 active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600">Aplicar filtros</button>
              </div>
            </form>
          </aside>
        </div>

        <section aria-label="Resultados de viajes" aria-live="polite" className="min-w-0 space-y-4">
          <div className="flex items-center justify-end gap-2">
            <label htmlFor="results-sort" className="text-sm text-neutral-600">Ordenar por</label>
            <select id="results-sort" value={sortBy} onChange={event => setSortBy(event.target.value as 'departure' | 'price')} className="h-11 rounded-button border border-neutral-200 bg-white px-3 text-base text-neutral-900 outline-none focus:border-primary-600 focus:ring-4 focus:ring-primary-100">
              <option value="departure">Más temprano</option>
              <option value="price">Menor precio</option>
            </select>
          </div>
          {loading && (
            <div role="status" aria-label="Cargando viajes" className="space-y-4">
              {[1, 2, 3].map(item => <TripCardSkeleton key={item} />)}
              <span className="sr-only">Cargando resultados de viajes</span>
            </div>
          )}
          {!loading && error && <ErrorState title="No pudimos completar la búsqueda" message={error} onRetry={() => setRetry(value => value + 1)} />}
          {!loading && !error && sortedTrips.length === 0 && (
            <EmptyState
              title="No encontramos salidas para esta ruta"
              description="No hay viajes con estos datos. Prueba con el día siguiente, quita algún filtro o cambia el origen y el destino."
              action={<>
                <button type="button" onClick={searchNextDay} className="h-12 rounded-button bg-accent-500 px-5 font-bold text-neutral-900 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-accent-600 active:scale-[.97]">Ver el día siguiente</button>
                <Link to="/pasajero" className="inline-flex h-12 items-center rounded-button border-2 border-primary-600 px-5 font-semibold text-primary-700 transition-transform duration-press ease-brand-out active:scale-[.97]">Nueva búsqueda</Link>
              </>}
            />
          )}
          {!loading && !error && sortedTrips.map((trip, index) => <TripCard key={trip.tripId} trip={trip} index={index} search={`?${searchParams.toString()}`} />)}
          {!loading && !error && trips.length > 0 && <p className="px-1 text-xs text-neutral-600">La cantidad de asientos libres es informativa y puede cambiar.</p>}
        </section>
      </div>
    </div>
  );
}
