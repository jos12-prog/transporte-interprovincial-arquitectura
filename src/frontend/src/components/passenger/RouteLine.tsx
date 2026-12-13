import { CITIES, type City } from '@/lib/passengerCatalog';

/**
 * «Línea de ruta»: un trazo de carretera con paradas que une origen y destino.
 * Variante en línea (tarjetas, pasaje) y mapa esquemático (portada).
 */
export function RouteLine({ label, className = '' }: { label?: string; className?: string }) {
  return (
    <div className={`flex min-w-0 items-center gap-1.5 ${className}`}>
      <span aria-hidden="true" className="h-2.5 w-2.5 shrink-0 rounded-full border-2 border-primary-600 bg-white" />
      <span aria-hidden="true" className="h-0 min-w-3 flex-1 border-t-2 border-dotted border-primary-600/50" />
      {label ? (
        <>
          <span className="shrink-0 whitespace-nowrap px-0.5 text-xs font-medium tabular-nums text-neutral-600">{label}</span>
          <span aria-hidden="true" className="h-0 min-w-3 flex-1 border-t-2 border-dotted border-primary-600/50" />
        </>
      ) : null}
      <span aria-hidden="true" className="h-2.5 w-2.5 shrink-0 rounded-full bg-primary-600" />
    </div>
  );
}

interface MapStop { x: number; y: number; anchor: 'start' | 'end' | 'middle'; dx: number; dy: number; bend: [number, number] }

const HUB: Pick<MapStop, 'x' | 'y'> = { x: 170, y: 112 };

// Posiciones esquemáticas (norte arriba); no pretenden ser a escala.
const STOPS: Record<Exclude<City, 'Ayacucho'>, MapStop> = {
  Huanta: { x: 126, y: 48, anchor: 'end', dx: -10, dy: 4, bend: [138, 84] },
  'San Miguel': { x: 252, y: 56, anchor: 'start', dx: 11, dy: 4, bend: [226, 94] },
  Cangallo: { x: 104, y: 138, anchor: 'end', dx: -11, dy: 4, bend: [136, 118] },
  'Vilcas Huamán': { x: 70, y: 176, anchor: 'start', dx: -40, dy: 24, bend: [100, 148] },
  Huancapi: { x: 142, y: 192, anchor: 'start', dx: 11, dy: 4, bend: [150, 150] },
  Querobamba: { x: 204, y: 222, anchor: 'start', dx: 11, dy: 4, bend: [190, 170] },
  Puquio: { x: 306, y: 176, anchor: 'middle', dx: 0, dy: 24, bend: [246, 136] },
  Coracora: { x: 268, y: 244, anchor: 'start', dx: 11, dy: 4, bend: [262, 196] },
};

const PROVINCES = CITIES.filter((city): city is Exclude<City, 'Ayacucho'> => city !== 'Ayacucho');

function roadPath(stop: MapStop) {
  return `M${HUB.x} ${HUB.y} Q${stop.bend[0]} ${stop.bend[1]} ${stop.x} ${stop.y}`;
}

export function RouteMap({ origin = 'Ayacucho', destination = 'Huanta', animate = true, className = '' }: { origin?: string; destination?: string; animate?: boolean; className?: string }) {
  const selected = (city: string) => city === origin || city === destination;
  return (
    <svg
      role="img"
      aria-label="Mapa esquemático de Huamanga y las provincias de Ayacucho unidas por carretera"
      viewBox="0 0 360 268"
      className={`block h-auto w-full ${className}`}
      fill="none"
    >
      {PROVINCES.map((city, index) => {
        const active = selected(city);
        return (
          <path
            key={city}
            d={roadPath(STOPS[city])}
            pathLength={1}
            strokeLinecap="round"
            strokeDasharray={animate ? 1 : undefined}
            className={`${active ? 'stroke-accent-500' : 'stroke-white/40'} ${animate ? 'motion-safe:animate-route-draw' : ''}`}
            strokeWidth={active ? 3 : 2}
            style={animate ? { animationDelay: `${200 + index * 60}ms` } : undefined}
          />
        );
      })}
      {PROVINCES.map((city, index) => {
        const stop = STOPS[city];
        const active = selected(city);
        return (
          <g key={city} className={animate ? 'motion-safe:animate-stop-in' : ''} style={animate ? { animationDelay: `${700 + index * 60}ms`, transformBox: 'fill-box', transformOrigin: 'center' } : undefined}>
            <circle cx={stop.x} cy={stop.y} r={active ? 7 : 5} className={active ? 'fill-primary-900 stroke-accent-500' : 'fill-primary-900 stroke-white'} strokeWidth={2.5} />
            <text x={stop.x + stop.dx} y={stop.y + stop.dy} textAnchor={stop.anchor} className={`${active ? 'fill-white' : 'fill-white/80'} font-sans`} fontSize={13} fontWeight={active ? 700 : 500}>{city}</text>
          </g>
        );
      })}
      <g>
        <circle cx={HUB.x} cy={HUB.y} r={11} className={selected('Ayacucho') ? 'fill-primary-900 stroke-accent-500' : 'fill-primary-900 stroke-white'} strokeWidth={3.5} />
        <circle cx={HUB.x} cy={HUB.y} r={3.5} className="fill-white" />
        <text x={HUB.x + 16} y={HUB.y - 8} className="fill-white font-display" fontSize={15} fontWeight={800}>Huamanga</text>
      </g>
    </svg>
  );
}
