import { fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { AppRoutes } from '@/App';
import { AuthProvider } from '@/auth/AuthContext';
import { limaToday, type TripSearchResult } from '@/api/trips';
import { getTripContext } from '@/lib/tripContextSession';

const sampleTrip: TripSearchResult = {
  tripId: 'trip-1',
  companyId: 'company-1',
  companyName: 'Andes Express',
  agencyId: 'agency-1',
  agencyName: 'Agencia Ayacucho',
  agencyCity: 'Ayacucho',
  origin: 'Ayacucho',
  destination: 'Huanta',
  departureAtUtc: '2026-11-23T13:00:00Z',
  arrivalAtUtc: '2026-11-23T22:00:00Z',
  vehicleModelName: 'Bus 1 piso',
  price: 75,
  currency: 'PEN',
  availableSeats: 21,
};

function renderRoutes(path: string, initialSession: import('@/api/identity').AuthSession | null = null) {
  return render(
    <MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }} initialEntries={[path]}>
      <AuthProvider initialSession={initialSession}><AppRoutes /></AuthProvider>
    </MemoryRouter>,
  );
}

function mockApiResponse(body: unknown, ok = true, status = 200) {
  (global.fetch as jest.Mock).mockResolvedValue({
    ok,
    status,
    json: async () => body,
  });
}

function apiResponse(body: unknown) {
  return { ok: true, status: 200, json: async () => body };
}

describe('passenger trip search screens', () => {
  beforeEach(() => {
    Object.defineProperty(globalThis, 'fetch', {
      configurable: true,
      writable: true,
      value: jest.fn(),
    });
  });

  it('shows a loading skeleton while the real search request is pending', () => {
    (global.fetch as jest.Mock).mockReturnValue(new Promise(() => undefined));

    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');

    expect(screen.getByRole('status', { name: 'Cargando viajes' })).toBeInTheDocument();
  });

  it('renders the company, agency, route, vehicle, fare, and free-seat count from the API', async () => {
    mockApiResponse([sampleTrip]);

    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');

    expect(await screen.findByRole('heading', { name: 'Andes Express' })).toBeInTheDocument();
    const tripCard = screen.getByRole('article');
    expect(within(tripCard).getByText('Agencia Ayacucho')).toBeInTheDocument();
    expect(within(tripCard).getByText('Bus 1 piso')).toBeInTheDocument();
    expect(within(tripCard).getByText('21 asientos libres')).toBeInTheDocument();
    expect(within(tripCard).getByRole('link', { name: 'Elegir asiento' })).toHaveAttribute(
      'href',
      '/pasajero/viajes/trip-1/asientos',
    );
    expect(within(tripCard).getAllByText('Ayacucho')).toHaveLength(2);
    expect(within(tripCard).getByText('Huanta')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'Ayacucho a Huanta' })).toBeInTheDocument();
  });

  it('saves the public trip context before opening its seat map', async () => {
    sessionStorage.clear();
    mockApiResponse([sampleTrip]);
    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');
    const chooseSeats = await screen.findByRole('link', { name: 'Elegir asiento' });
    fireEvent.click(chooseSeats);
    expect(getTripContext('trip-1')).toEqual({
      trip: sampleTrip,
      search: '?origin=Ayacucho&destination=Huanta&date=2026-11-23',
    });
  });

  it('shows an empty state when the API returns no trips', async () => {
    mockApiResponse([]);

    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');

    expect(await screen.findByRole('heading', { name: 'No encontramos salidas para esta ruta' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Nueva búsqueda' })).toHaveAttribute('href', '/pasajero');
  });

  it('shows the passenger greeting, next confirmed trip, and updated payment trust copy', async () => {
    mockApiResponse([{ reservationId: 'r-1', tripId: 'trip-1', status: 'Confirmed', createdAtUtc: '2026-11-22T10:00:00Z', expiresAtUtc: null, departureAtUtc: '2099-12-01T15:00:00Z', origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', tickets: [] }]);
    renderRoutes('/pasajero', { accessToken: 'passenger-token', expiresAtUtc: '2099-12-02T00:00:00Z', user: { id: 'p-1', role: 'passenger', fullName: 'Ana Quispe', email: 'ana@example.test' } });
    expect(await screen.findByText('Hola, Ana')).toBeInTheDocument();
    expect(await screen.findByText('Tu próximo viaje')).toBeInTheDocument();
    expect(screen.getByText('Pago seguro con tarjeta')).toBeInTheDocument();
    expect(screen.getByText('Pasaje digital con QR')).toBeInTheDocument();
  });

  it('shows a retryable error when the API request fails', async () => {
    (global.fetch as jest.Mock).mockRejectedValue(new Error('API no disponible'));

    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');

    expect(await screen.findByRole('alert')).toHaveTextContent('API no disponible');
    expect(screen.getByRole('button', { name: 'Intentar de nuevo' })).toBeInTheDocument();
  });

  it('submits agency, departure-time, and fare filters to the search API', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(apiResponse([sampleTrip])).mockResolvedValueOnce(apiResponse([]));
    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');
    await screen.findByRole('heading', { name: 'Andes Express' });

    fireEvent.change(screen.getByRole('combobox', { name: 'Agencia' }), { target: { value: 'agency-1' } });
    fireEvent.change(screen.getByLabelText('Salida desde'), { target: { value: '08:00' } });
    fireEvent.change(screen.getByRole('spinbutton', { name: 'Precio mínimo' }), { target: { value: '50' } });
    fireEvent.click(screen.getByRole('button', { name: 'Aplicar filtros' }));

    expect(await screen.findByRole('heading', { name: 'No encontramos salidas para esta ruta' })).toBeInTheDocument();
    const url = new URL(fetchMock.mock.calls[1][0] as string, 'http://localhost');
    expect(url.searchParams.get('agencyId')).toBe('agency-1');
    expect(url.searchParams.get('departureFrom')).toBe('08:00');
    expect(url.searchParams.get('minPrice')).toBe('50');
  });

  it('submits the search form and opens results for the selected route and date', async () => {
    mockApiResponse([sampleTrip]);

    renderRoutes('/pasajero');
    fireEvent.change(screen.getByRole('combobox', { name: 'Origen' }), { target: { value: 'Ayacucho' } });
    fireEvent.change(screen.getByRole('combobox', { name: 'Destino' }), { target: { value: 'Huanta' } });
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pasajes' }));

    expect(await screen.findByRole('heading', { name: 'Andes Express' })).toBeInTheDocument();
  });

  it('opens the home with Ayacucho to Huanta, today, and no Lima anywhere', () => {
    renderRoutes('/pasajero');
    expect(screen.getByRole('combobox', { name: 'Origen' })).toHaveValue('Ayacucho');
    expect(screen.getByRole('combobox', { name: 'Destino' })).toHaveValue('Huanta');
    expect(screen.getByLabelText('Fecha de viaje')).toHaveValue(limaToday());
    expect(document.body).not.toHaveTextContent(/lima/i);
    document.querySelectorAll('img').forEach(image => expect(image.getAttribute('alt') ?? '').not.toMatch(/lima/i));
  });

  it('lists the popular routes from Ayacucho including Cangallo with daily departures', () => {
    renderRoutes('/pasajero');
    const routes = screen.getByRole('region', { name: 'Rutas populares desde Ayacucho' });
    expect(within(routes).getAllByRole('button')).toHaveLength(4);
    expect(within(routes).getByRole('button', { name: /Ayacucho\s+a\s+Cangallo/ })).toHaveTextContent('Salidas diarias');
  });

  it('opens results with today and the chosen origin and destination when picking a popular route', async () => {
    mockApiResponse([]);
    renderRoutes('/pasajero');
    fireEvent.click(screen.getByRole('button', { name: /Ayacucho\s+a\s+Cangallo/ }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Ayacucho a Cangallo' })).toBeInTheDocument();
    const url = new URL((global.fetch as jest.Mock).mock.calls[0][0] as string, 'http://localhost');
    expect(url.searchParams.get('origin')).toBe('Ayacucho');
    expect(url.searchParams.get('destination')).toBe('Cangallo');
    expect(url.searchParams.get('date')).toBe(limaToday());
  });

  it('searches Huanta to Ayacucho after swapping the route', async () => {
    mockApiResponse([]);
    renderRoutes('/pasajero');
    fireEvent.click(screen.getByRole('button', { name: 'Intercambiar origen y destino' }));
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pasajes' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Huanta a Ayacucho' })).toBeInTheDocument();
    const url = new URL((global.fetch as jest.Mock).mock.calls[0][0] as string, 'http://localhost');
    expect(url.searchParams.get('origin')).toBe('Huanta');
    expect(url.searchParams.get('destination')).toBe('Ayacucho');
  });

  it('blocks the search when origin and destination are the same', () => {
    renderRoutes('/pasajero');
    fireEvent.change(screen.getByRole('combobox', { name: 'Destino' }), { target: { value: 'Ayacucho' } });
    fireEvent.click(screen.getByRole('button', { name: 'Buscar pasajes' }));
    expect(screen.getByRole('alert')).toHaveTextContent('El origen y el destino deben ser distintos.');
    expect(global.fetch).not.toHaveBeenCalled();
  });

  it('explains how to buy in four steps and the 10-minute hold', () => {
    renderRoutes('/pasajero');
    const steps = within(screen.getByRole('region', { name: 'Cómo comprar tu pasaje' })).getAllByRole('listitem');
    expect(steps).toHaveLength(4);
    expect(screen.getByText('Asiento retenido 10 minutos')).toBeInTheDocument();
  });

  it('lets the passenger edit the search from the results summary', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValue(apiResponse([sampleTrip]));
    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2099-01-05');
    await screen.findByRole('heading', { name: 'Andes Express' });
    const summary = screen.getByRole('region', { name: 'Resumen de tu búsqueda' });
    fireEvent.change(within(summary).getByRole('combobox', { name: 'Destino' }), { target: { value: 'Puquio' } });
    fireEvent.click(within(summary).getByRole('button', { name: 'Actualizar búsqueda' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Ayacucho a Puquio' })).toBeInTheDocument();
    const url = new URL(fetchMock.mock.calls[1][0] as string, 'http://localhost');
    expect(url.searchParams.get('destination')).toBe('Puquio');
    expect(url.searchParams.get('date')).toBe('2099-01-05');
  });

  it('offers the next day when there are no departures', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValue(apiResponse([]));
    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');
    fireEvent.click(await screen.findByRole('button', { name: 'Ver el día siguiente' }));
    await screen.findByRole('heading', { level: 1, name: 'Ayacucho a Huanta' });
    const url = new URL(fetchMock.mock.calls[1][0] as string, 'http://localhost');
    expect(url.searchParams.get('date')).toBe('2026-11-24');
  });

  it('asks to complete the search when results are opened without parameters', () => {
    renderRoutes('/pasajero/resultados');
    expect(screen.getByRole('heading', { name: 'Prepara tu búsqueda' })).toBeInTheDocument();
    expect(within(screen.getByRole('main')).getByRole('link', { name: /Buscar viajes/ })).toHaveAttribute('href', '/pasajero');
  });

  it('reemplaza un error técnico en inglés del servidor por un mensaje en español', async () => {
    mockApiResponse({ title: 'Bad Request', detail: "Value cannot be null. (Parameter 'origin')" }, false, 400);
    renderRoutes('/pasajero/resultados?origin=Ayacucho&destination=Huanta&date=2026-11-23');
    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos buscar viajes. Inténtalo de nuevo.');
    expect(screen.queryByText(/Parameter/)).not.toBeInTheDocument();
  });
});
