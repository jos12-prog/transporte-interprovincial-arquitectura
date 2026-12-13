import { CITIES, CITY_CODES, DEFAULT_DESTINATION, DEFAULT_ORIGIN, POPULAR_ROUTES, cityCode } from '@/lib/passengerCatalog';

describe('passengerCatalog', () => {
  it('ofrece Ayacucho y sus provincias sin Lima', () => {
    expect(CITIES).toHaveLength(9);
    expect(CITIES).not.toContain('Lima');
    const everything = JSON.stringify([CITIES, POPULAR_ROUTES, CITY_CODES]);
    expect(everything).not.toMatch(/lima|LIM/i);
  });

  it('incluye los valores por defecto en la lista de ciudades', () => {
    expect(DEFAULT_ORIGIN).toBe('Ayacucho');
    expect(DEFAULT_DESTINATION).toBe('Huanta');
    expect(CITIES).toContain(DEFAULT_ORIGIN);
    expect(CITIES).toContain(DEFAULT_DESTINATION);
  });

  it('define rutas populares desde Ayacucho, con Cangallo como salidas diarias', () => {
    expect(POPULAR_ROUTES.every(route => route.origin === 'Ayacucho')).toBe(true);
    expect(POPULAR_ROUTES.every(route => CITIES.includes(route.destination))).toBe(true);
    expect(POPULAR_ROUTES).toContainEqual({ origin: 'Ayacucho', destination: 'Cangallo', detail: 'Salidas diarias' });
  });

  it('entrega un código corto para cada ciudad y un respaldo para otras', () => {
    CITIES.forEach(city => expect(cityCode(city)).toBe(CITY_CODES[city]));
    expect(new Set(Object.values(CITY_CODES)).size).toBe(CITIES.length);
    expect(cityCode('Ñuñoa')).toBe('NUN');
  });
});
