/**
 * Catálogo de presentación del pasajero: la plataforma opera desde Ayacucho
 * (Huamanga) hacia sus provincias, con viajes de ida y de regreso. Origen y
 * destino se eligen de esta misma lista.
 */
export const CITIES = [
  'Ayacucho',
  'Huanta',
  'San Miguel',
  'Cangallo',
  'Vilcas Huamán',
  'Puquio',
  'Coracora',
  'Huancapi',
  'Querobamba',
] as const;

export type City = (typeof CITIES)[number];

export const DEFAULT_ORIGIN: City = 'Ayacucho';
export const DEFAULT_DESTINATION: City = 'Huanta';

export interface PopularRoute {
  origin: City;
  destination: City;
  detail: string;
}

export const POPULAR_ROUTES: readonly PopularRoute[] = [
  { origin: 'Ayacucho', destination: 'Huanta', detail: 'Salidas frecuentes' },
  { origin: 'Ayacucho', destination: 'Cangallo', detail: 'Salidas diarias' },
  { origin: 'Ayacucho', destination: 'San Miguel', detail: 'Conecta con La Mar' },
  { origin: 'Ayacucho', destination: 'Puquio', detail: 'Descubre Lucanas' },
];

export const CITY_CODES: Readonly<Record<City, string>> = {
  Ayacucho: 'AYC',
  Huanta: 'HUA',
  'San Miguel': 'SMI',
  Cangallo: 'CAN',
  'Vilcas Huamán': 'VIL',
  Puquio: 'PUQ',
  Coracora: 'COR',
  Huancapi: 'HCP',
  Querobamba: 'QUE',
};

export function cityCode(city: string): string {
  const known = (CITY_CODES as Readonly<Record<string, string>>)[city];
  if (known) return known;
  return city.normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/[^a-zA-Z]/g, '').slice(0, 3).toUpperCase();
}
