import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import ayacuchoImage from '@/assets/search/fondo.jpg';
import cangalloImage from '@/assets/search/fondo-2.jpg';
import huantaImage from '@/assets/search/fondo-3.jpg';
import puquioImage from '@/assets/search/fondo-4.jpg';
import { limaToday } from '@/api/trips';
import { useAuth } from '@/auth/AuthContext';
import { getMyReservations, type PassengerReservationSummary } from '@/api/reservations';
import { HowItWorks } from '@/components/passenger/HowItWorks';
import { PopularRouteCard, type RouteImage } from '@/components/passenger/PopularRouteCard';
import { RouteMap } from '@/components/passenger/RouteLine';
import { SearchForm, type SearchValues } from '@/components/passenger/SearchForm';
import { TrustStrip } from '@/components/passenger/TrustStrip';
import { formatLimaTripDateTime } from '@/lib/format';
import { DEFAULT_DESTINATION, DEFAULT_ORIGIN, POPULAR_ROUTES, type PopularRoute } from '@/lib/passengerCatalog';

const routeImages: Record<string, RouteImage> = {
  Huanta: { src: huantaImage, width: 1280, height: 960 },
  Cangallo: { src: cangalloImage, width: 960, height: 1440 },
  'San Miguel': { src: ayacuchoImage, width: 960, height: 1440 },
  Puquio: { src: puquioImage, width: 1200, height: 1600 },
};
const heroImage: RouteImage = { src: huantaImage, width: 1280, height: 960 };

export function TripSearchPage() {
  const navigate = useNavigate();
  const { session } = useAuth();
  const [nextTrip, setNextTrip] = useState<PassengerReservationSummary | null>(null);
  const [selection, setSelection] = useState<Pick<SearchValues, 'origin' | 'destination'>>({ origin: DEFAULT_ORIGIN, destination: DEFAULT_DESTINATION });
  const firstName = session?.user.fullName?.split(/\s+/)[0];

  useEffect(() => {
    if (!session) { setNextTrip(null); return; }
    let active = true;
    getMyReservations(session.accessToken).then(rows => {
      const upcoming = rows.filter(row => row.status === 'Confirmed' && row.departureAtUtc && new Date(row.departureAtUtc).getTime() >= Date.now())
        .sort((a, b) => new Date(a.departureAtUtc!).getTime() - new Date(b.departureAtUtc!).getTime())[0];
      if (active) setNextTrip(upcoming ?? null);
    }).catch(() => { if (active) setNextTrip(null); });
    return () => { active = false; };
  }, [session]);

  const goToResults = useCallback(({ origin, destination, date }: SearchValues) => {
    const query = new URLSearchParams({ origin, destination, date });
    navigate(`/pasajero/resultados?${query.toString()}`);
  }, [navigate]);

  const trackSelection = useCallback(({ origin, destination }: SearchValues) => {
    setSelection(current => current.origin === origin && current.destination === destination ? current : { origin, destination });
  }, []);

  const openRoute = (route: PopularRoute) => goToResults({ origin: route.origin, destination: route.destination, date: limaToday() });
  const [featured, ...others] = POPULAR_ROUTES;

  return (
    <div>
      <section aria-labelledby="hero-title" className="relative isolate overflow-hidden bg-primary-900 text-white">
        <div aria-hidden="true" className="pointer-events-none absolute inset-x-0 top-0 -z-10 h-[380px] sm:h-[420px] lg:bottom-0 lg:right-auto lg:h-auto lg:w-[65%]">
          <img src={cangalloImage} width={960} height={1440} alt="" aria-hidden="true" decoding="async" className="h-full w-full object-cover object-[50%_65%]" />
          <span className="absolute inset-0 bg-[linear-gradient(to_bottom,rgba(6,63,54,.62)_0%,rgba(6,63,54,.72)_50%,#063F36_100%)] lg:bg-[linear-gradient(to_right,rgba(6,63,54,.62)_0%,rgba(6,63,54,.6)_40%,rgba(6,63,54,.82)_75%,#063F36_100%)]" />
        </div>
        <div className="mx-auto grid max-w-container gap-8 px-page-gutter pb-10 pt-6 sm:pb-14 sm:pt-12 lg:grid-cols-[minmax(0,1.05fr)_minmax(0,.95fr)] lg:gap-12 lg:pb-16 lg:pt-16">
          <div className="motion-safe:animate-fade-up">
            {firstName ? <p className="mb-2 text-base font-semibold text-primary-100">Hola, {firstName}</p> : null}
            <h1 id="hero-title" className="max-w-xl font-display text-[clamp(1.75rem,6.2vw,3.5rem)] font-extrabold leading-[1.04] tracking-[-0.028em]">
              Tu pasaje de Huamanga a las provincias
            </h1>
            <p className="mt-3 hidden max-w-lg text-base leading-relaxed text-primary-100 sm:block sm:text-lg">
              Compara horarios y precios de varias empresas, elige tu asiento en el plano y recibe tu pasaje con QR.
            </p>
            <div className="mt-4 sm:mt-8">
              <SearchForm onSubmit={goToResults} onChange={trackSelection} />
            </div>
          </div>

          <figure className="relative min-h-[260px] self-stretch overflow-hidden rounded-card bg-primary-950 lg:min-h-[440px] lg:mt-10">
            <img src={heroImage.src} width={heroImage.width} height={heroImage.height} alt="" decoding="async" className="absolute inset-0 h-full w-full object-cover object-[30%_60%]" />
            <span aria-hidden="true" className="absolute inset-0 bg-primary-900/70" />
            <div className="relative flex h-full flex-col justify-center gap-4 p-5 sm:p-6">
              <RouteMap origin={selection.origin} destination={selection.destination} className="mx-auto max-w-lg" />
              <figcaption className="text-sm text-primary-100">Huamanga y las provincias que conectamos por carretera.</figcaption>
            </div>
          </figure>
        </div>
      </section>

      <TrustStrip />

      {session && nextTrip ? (
        <section aria-label="Tu próximo viaje" className="mx-auto max-w-container px-page-gutter pt-8">
          <article className="flex flex-wrap items-center justify-between gap-4 rounded-card border border-primary-100 bg-primary-50 p-5">
            <div>
              <h2 className="font-display text-sm font-bold text-primary-700">Tu próximo viaje</h2>
              <p className="mt-1 font-display text-lg font-bold">{nextTrip.origin} → {nextTrip.destination}</p>
              <p className="mt-1 text-sm text-neutral-700">{nextTrip.departureAtUtc ? formatLimaTripDateTime(nextTrip.departureAtUtc) : ''} · {nextTrip.vehicleName}</p>
            </div>
            <Link to="/pasajero/pasajes" className="inline-flex min-h-11 items-center font-semibold text-primary-700 underline underline-offset-4 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600">Ver mis viajes</Link>
          </article>
        </section>
      ) : null}

      <section aria-labelledby="popular-routes-title" className="mx-auto max-w-container px-page-gutter pb-16 pt-12">
        <h2 id="popular-routes-title" className="font-display text-[clamp(1.5rem,3.5vw,2rem)] font-extrabold tracking-tight text-neutral-900">Rutas populares desde Ayacucho</h2>
        <p className="mt-1 text-neutral-600">Elige una ruta y mira las salidas de hoy.</p>
        <div className="mt-6 grid gap-4 lg:grid-cols-[1.25fr_1fr]">
          <PopularRouteCard route={featured} image={routeImages[featured.destination]} featured onSelect={openRoute} />
          <div className="flex flex-col gap-4">
            {others.map(route => <PopularRouteCard key={route.destination} route={route} image={routeImages[route.destination]} onSelect={openRoute} />)}
          </div>
        </div>
      </section>

      <HowItWorks />
    </div>
  );
}
