import { BusFront, Users } from 'lucide-react';
import { Link } from 'react-router-dom';
import { formatDuration, formatLimaTime, formatPrice, type TripSearchResult } from '@/api/trips';
import { saveTripContext } from '@/lib/tripContextSession';
import { RouteLine } from '@/components/passenger/RouteLine';

/** Altura mínima compartida con TripCardSkeleton para que la carga no desplace el contenido. */
export const TRIP_CARD_MIN_HEIGHT = 'min-h-[272px] lg:min-h-[152px]';

const cardClass = `rounded-card border border-neutral-200 bg-white p-4 shadow-sm sm:p-5 lg:grid lg:grid-cols-[190px_minmax(0,1fr)_200px] lg:items-center lg:gap-6 ${TRIP_CARD_MIN_HEIGHT}`;

function seatsLabel(count: number) {
  return count === 1 ? '1 asiento libre' : `${count} asientos libres`;
}

export function TripCard({ trip, search, index = 0 }: { trip: TripSearchResult; search: string; index?: number }) {
  const initials = trip.companyName.split(/\s+/).map(part => part[0]).join('').slice(0, 2).toUpperCase();
  const vehicle = trip.vehicleDisplayName && trip.vehicleDisplayName !== trip.vehicleModelName ? `${trip.vehicleDisplayName} · ${trip.vehicleModelName}` : trip.vehicleModelName;
  const lowSeats = trip.availableSeats <= 4;

  return (
    <article className={`${cardClass} motion-safe:animate-fade-up`} style={{ animationDelay: `${Math.min(index, 5) * 50}ms` }}>
      <div className="flex items-start gap-3">
        <span aria-hidden="true" className="grid h-11 w-11 shrink-0 place-items-center rounded-button bg-primary-800 font-display text-sm font-extrabold text-white">{initials}</span>
        <div className="min-w-0">
          <h2 className="font-display text-base font-bold leading-tight text-neutral-900">{trip.companyName}</h2>
          <p className="mt-0.5 text-sm text-neutral-600">{trip.agencyName}</p>
          <p className="text-xs text-neutral-600">{trip.agencyCity}</p>
        </div>
      </div>

      <div className="mt-4 lg:mt-0">
        <div className="grid grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-3">
          <p className="font-display text-2xl font-extrabold leading-none tracking-tight tabular-nums text-neutral-900">{formatLimaTime(trip.departureAtUtc)}</p>
          <RouteLine />
          <p className="font-display text-2xl font-extrabold leading-none tracking-tight tabular-nums text-neutral-900">{formatLimaTime(trip.arrivalAtUtc)}</p>
          <p className="mt-1 min-w-0 truncate text-sm text-neutral-600">{trip.origin}</p>
          <p className="mt-1 whitespace-nowrap px-1 text-center text-xs font-medium tabular-nums text-neutral-600">{formatDuration(trip.departureAtUtc, trip.arrivalAtUtc)}</p>
          <p className="mt-1 truncate text-right text-sm text-neutral-600">{trip.destination}</p>
        </div>
        <div className="mt-3 flex flex-wrap items-center gap-2">
          <span className="inline-flex min-h-8 items-center gap-1.5 rounded-pill bg-neutral-50 px-3 py-1 text-sm text-neutral-700">
            <BusFront aria-hidden="true" size={16} className="shrink-0 text-primary-700" /> {vehicle}
          </span>
          <span className={`inline-flex min-h-8 items-center gap-1.5 rounded-pill px-3 py-1 text-sm font-medium ${lowSeats ? 'bg-accent-100 text-neutral-900' : 'bg-primary-100 text-primary-800'}`}>
            <Users aria-hidden="true" size={15} className="shrink-0" /> {seatsLabel(trip.availableSeats)}
          </span>
        </div>
      </div>

      <div className="mt-4 flex items-center justify-between gap-4 border-t border-dashed border-neutral-200 pt-4 lg:mt-0 lg:h-full lg:flex-col lg:items-end lg:justify-center lg:gap-3 lg:border-l lg:border-t-0 lg:pl-6 lg:pt-0">
        <div className="lg:text-right">
          <p className="font-display text-3xl font-extrabold leading-none tracking-tight tabular-nums text-neutral-900">{formatPrice(trip.price, trip.currency)}</p>
          <p className="mt-1 text-xs text-neutral-600">por pasajero</p>
        </div>
        <Link
          to={`/pasajero/viajes/${encodeURIComponent(trip.tripId)}/asientos`}
          state={{ trip, search }}
          onClick={() => saveTripContext(trip, search)}
          className="inline-flex h-12 min-w-[9.5rem] items-center justify-center rounded-button bg-accent-500 px-5 text-base font-bold text-neutral-900 transition-[transform,background-color] duration-press ease-brand-out hover-fine:bg-accent-600 active:scale-[.97] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-900"
        >
          Elegir asiento
        </Link>
      </div>
    </article>
  );
}

export function TripCardSkeleton() {
  const bar = 'rounded bg-neutral-200';
  return (
    <div aria-hidden="true" className={`relative overflow-hidden ${cardClass}`}>
      <div className="flex items-start gap-3">
        <span className="h-11 w-11 shrink-0 rounded-button bg-neutral-200" />
        <div className="space-y-2 pt-0.5"><span className={`block h-4 w-36 ${bar}`} /><span className={`block h-3.5 w-28 ${bar}`} /><span className={`block h-3 w-20 ${bar}`} /></div>
      </div>
      <div className="mt-4 lg:mt-0">
        <div className="flex items-center justify-between gap-4"><span className={`h-6 w-14 ${bar}`} /><span className="h-0.5 flex-1 bg-neutral-200" /><span className={`h-6 w-14 ${bar}`} /></div>
        <div className="mt-2 flex justify-between"><span className={`h-3.5 w-20 ${bar}`} /><span className={`h-3.5 w-20 ${bar}`} /></div>
        <div className="mt-3 flex gap-2"><span className="h-8 w-32 rounded-pill bg-neutral-200" /><span className="h-8 w-28 rounded-pill bg-neutral-200" /></div>
      </div>
      <div className="mt-4 flex items-center justify-between gap-4 border-t border-dashed border-neutral-200 pt-4 lg:mt-0 lg:h-full lg:flex-col lg:items-end lg:justify-center lg:gap-3 lg:border-l lg:border-t-0 lg:pl-6 lg:pt-0">
        <div className="space-y-2"><span className={`block h-8 w-28 ${bar}`} /><span className={`block h-3 w-20 ${bar}`} /></div>
        <span className="h-12 w-[9.5rem] rounded-button bg-neutral-200" />
      </div>
      <span className="pointer-events-none absolute inset-0 bg-gradient-to-r from-transparent via-white/70 to-transparent motion-safe:animate-shimmer" />
    </div>
  );
}
