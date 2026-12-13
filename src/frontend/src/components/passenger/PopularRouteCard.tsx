import type { PopularRoute } from '@/lib/passengerCatalog';

export interface RouteImage { src: string; width: number; height: number }

interface PopularRouteCardProps {
  route: PopularRoute;
  image: RouteImage;
  /** La ruta destacada ocupa más espacio; las demás se muestran como filas compactas. */
  featured?: boolean;
  onSelect: (route: PopularRoute) => void;
}

const pressClass = 'transition-[transform,box-shadow] duration-press ease-brand-out active:scale-[.98] focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-600';

function RouteName({ route, className }: { route: PopularRoute; className: string }) {
  return (
    <span className={className}>
      {route.origin}<span aria-hidden="true"> → </span><span className="sr-only"> a </span>{route.destination}
    </span>
  );
}

export function PopularRouteCard({ route, image, featured = false, onSelect }: PopularRouteCardProps) {
  if (featured) {
    return (
      <button type="button" onClick={() => onSelect(route)} className={`group flex h-full flex-col overflow-hidden rounded-card border border-neutral-200 bg-white text-left shadow-md hover-fine:shadow-lg ${pressClass}`}>
        <span className="relative block aspect-[16/10] w-full overflow-hidden bg-primary-100 lg:aspect-auto lg:min-h-[14rem] lg:flex-1">
          <img src={image.src} width={image.width} height={image.height} loading="lazy" decoding="async" alt={`Paisaje en la ruta de ${route.origin} a ${route.destination}`} className="absolute inset-0 h-full w-full object-cover transition-transform duration-drawer ease-brand-out group-hover-fine:scale-[1.03]" />
        </span>
        <span className="block p-5">
          <RouteName route={route} className="block font-display text-2xl font-extrabold leading-tight tracking-tight text-neutral-900" />
          <span className="mt-1 block text-sm text-neutral-600">{route.detail}</span>
          <span className="mt-3 inline-flex min-h-11 items-center text-sm font-semibold text-primary-700 underline decoration-primary-600/40 underline-offset-4">Ver salidas de hoy</span>
        </span>
      </button>
    );
  }

  return (
    <button type="button" onClick={() => onSelect(route)} className={`flex min-h-[5.5rem] items-center gap-4 overflow-hidden rounded-card border border-neutral-200 bg-white p-2 pr-4 text-left shadow-sm hover-fine:shadow-md ${pressClass}`}>
      <img src={image.src} width={image.width} height={image.height} loading="lazy" decoding="async" alt={`Paisaje en la ruta de ${route.origin} a ${route.destination}`} className="aspect-square h-20 w-20 shrink-0 rounded-button object-cover" />
      <span className="min-w-0">
        <RouteName route={route} className="block font-display text-base font-bold leading-tight text-neutral-900" />
        <span className="mt-0.5 block text-sm text-neutral-600">{route.detail}</span>
      </span>
    </button>
  );
}
