import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { SeatSelectionPage } from '@/pages/SeatSelectionPage';
import type { TripSeatMap } from '@/api/reservations';
import { AuthProvider } from '@/auth/AuthContext';
import { saveTripContext } from '@/lib/tripContextSession';
import { fakeObservers, installFakeIntersectionObserver, uninstallFakeIntersectionObserver } from '@/test/fakeIntersectionObserver';

const trip = { tripId: 'trip-1', companyId: 'c1', companyName: 'Andes Express', agencyId: 'a1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-11-30T10:00:00Z', arrivalAtUtc: '2026-11-30T19:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 80, currency: 'PEN', availableSeats: 3 };

const seatMap: TripSeatMap = {
  tripId: 'trip-1',
  seats: [
    { tripSeatId: 'seat-1', number: 1, row: 1, column: 1, floor: 1, status: 'Available' },
    { tripSeatId: 'seat-2', number: 2, row: 1, column: 2, floor: 1, status: 'Available' },
    { tripSeatId: 'seat-3', number: 3, row: 2, column: 1, floor: 1, status: 'Held' },
    { tripSeatId: 'seat-4', number: 4, row: 2, column: 2, floor: 2, status: 'Occupied' },
  ],
};

function response(body: unknown, ok = true, status = 200) {
  return { ok, status, json: async () => body };
}

function renderSeatPage() {
  return render(
    <MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }} initialEntries={[{ pathname: '/pasajero/viajes/trip-1/asientos', search: '?origin=Ayacucho&destination=Huanta&date=2026-11-30', state: { search: '?origin=Ayacucho&destination=Huanta&date=2026-11-30', trip } }]}>
      <AuthProvider initialSession={{ accessToken: 'test-passenger-token', expiresAtUtc: '2026-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}>
      <Routes>
        <Route path="/pasajero/viajes/:tripId/asientos" element={<SeatSelectionPage />} />
        <Route path="/pasajero/reservas/:reservationId/pasajeros" element={<h1>Datos de pasajeros</h1>} />
      </Routes>
      </AuthProvider>
    </MemoryRouter>,
  );
}

describe('seat selection page', () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn() });
  });

  afterEach(() => { jest.restoreAllMocks(); uninstallFakeIntersectionObserver(); });

  it('renders the seat map by floor and communicates available, held, and occupied states accessibly', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response(seatMap));

    renderSeatPage();

    expect(await screen.findByRole('button', { name: 'Asiento 1, Libre' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Asiento 3, Retenido · otra persona lo está pagando' })).toBeDisabled();
    expect(screen.getByText('Disponibilidad en tiempo real')).toBeInTheDocument();
    expect(screen.getByText(/lun 30 nov.*05:00/)).toBeInTheDocument();
    expect(screen.getByText(/Andes Express · Toyota Avanza/)).toBeInTheDocument();
    expect(screen.getByText('05:00')).toBeInTheDocument();
    expect(screen.getByText('14:00')).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Tu viaje' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Actualizar mapa/i })).not.toBeInTheDocument();
    expect(screen.getByText('Tócalo para elegirlo')).toBeInTheDocument();
    expect(screen.getByText('Asientos que estás comprando')).toBeInTheDocument();
    expect(screen.getByText('Otra persona lo está pagando')).toBeInTheDocument();
    expect(screen.getByText('Ya pagado, no disponible')).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('El asiento 3 está retenido: otra persona lo está pagando. Si no completa el pago, se libera y podrás elegirlo.');
    expect(screen.getByRole('region', { name: 'Piso 1' })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('tab', { name: /Piso 2/ }));
    expect(screen.getByRole('button', { name: 'Asiento 4, Ocupado' })).toBeDisabled();
    expect(screen.getByRole('region', { name: 'Piso 2' })).toBeInTheDocument();
  });

  it('restores the trip summary and calculated total from saved context without route state', async () => {
    saveTripContext(trip, '?origin=Ayacucho&destination=Huanta&date=2026-11-30');
    (global.fetch as jest.Mock).mockResolvedValue(response(seatMap));
    render(<MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }} initialEntries={['/pasajero/viajes/trip-1/asientos']}><AuthProvider initialSession={{ accessToken: 'test-passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/viajes/:tripId/asientos" element={<SeatSelectionPage />} /></Routes></AuthProvider></MemoryRouter>);
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    expect(screen.getByText(/Ayacucho → Huanta/)).toBeInTheDocument();
    expect(screen.getAllByText(/80\.00/).length).toBeGreaterThan(0);
  });

  it('keeps the map and results link available without state or saved trip context', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response(seatMap));
    render(<MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }} initialEntries={['/pasajero/viajes/trip-1/asientos']}><AuthProvider initialSession={{ accessToken: 'test-passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/viajes/:tripId/asientos" element={<SeatSelectionPage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByRole('button', { name: 'Asiento 1, Libre' })).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Volver a los horarios' })[0]).toHaveAttribute('href', '/pasajero/resultados');
    fireEvent.click(screen.getByRole('button', { name: 'Asiento 1, Libre' }));
    expect(screen.getAllByText('Precio no disponible').length).toBeGreaterThan(0);
    expect(screen.queryByText('S/ 0.00')).not.toBeInTheDocument();
  });

  it('selects multiple seats and creates a hold with trip seat IDs', async () => {
    jest.spyOn(Date, 'now').mockReturnValue(Date.parse('2026-11-23T12:00:00Z'));
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response(seatMap))
      .mockResolvedValueOnce(response({ reservationId: 'hold-1', holdToken: 'opaque-token', expiresAtUtc: '2026-11-23T12:10:00Z' }))
      .mockResolvedValueOnce(response(seatMap));
    renderSeatPage();

    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    fireEvent.click(screen.getByRole('button', { name: 'Asiento 2, Libre' }));
    expect(screen.getByText('2 asientos seleccionados')).toBeInTheDocument();
    fireEvent.click(screen.getAllByRole('button', { name: 'Continuar' })[0]);

    expect(await screen.findByRole('heading', { name: 'Datos de pasajeros' })).toBeInTheDocument();
    const holdCall = fetchMock.mock.calls[1];
    expect(holdCall[0]).toBe('/api/v1/reservations/holds');
    expect(JSON.parse(holdCall[1].body as string)).toEqual({ tripId: 'trip-1', tripSeatIds: ['seat-1', 'seat-2'] });
    expect(new Headers(holdCall[1].headers).get('Authorization')).toBe('Bearer test-passenger-token');
    expect(sessionStorage.getItem('ra.hold.hold-1')).toBe('opaque-token');
    expect(localStorage.getItem('ra.hold.hold-1')).toBeNull();
  });

  it('limits selection to ten seats', async () => {
    const tenSeats: TripSeatMap = {
      tripId: 'trip-1',
      seats: Array.from({ length: 11 }, (_, index) => ({
        tripSeatId: `seat-${index + 1}`, number: index + 1, row: index + 1, column: 1, floor: 1, status: 'Available' as const,
      })),
    };
    (global.fetch as jest.Mock).mockResolvedValue(response(tenSeats));
    renderSeatPage();

    for (let number = 1; number <= 11; number += 1) {
      const seat = await screen.findByRole('button', { name: `Asiento ${number}, Libre` });
      fireEvent.click(seat);
    }

    expect(screen.getByText('10 asientos seleccionados')).toBeInTheDocument();
    expect(screen.getByText('Alcanzaste el máximo de 10 asientos por retención.')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Asiento 11, Libre' })).toHaveAttribute('aria-pressed', 'false');
  });

  it('refreshes after a 409 conflict and displays the API problem', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response(seatMap))
      .mockResolvedValueOnce(response({ title: 'Seat conflict', detail: 'Uno de los asientos ya no está libre.' }, false, 409))
      .mockResolvedValueOnce(response(seatMap));
    renderSeatPage();
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    fireEvent.click(screen.getAllByRole('button', { name: 'Continuar' })[0]);

    expect(await screen.findByRole('alert')).toHaveTextContent('Uno de los asientos ya no está libre.');
    expect(fetchMock).toHaveBeenCalledTimes(3);
  });

  it('creates the hold only on continue and navigates to passenger details', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response(seatMap))
      .mockResolvedValueOnce(response({ reservationId: 'hold-1', holdToken: 'opaque-token', expiresAtUtc: '2099-11-23T12:10:00Z' }))
      .mockResolvedValueOnce(response(seatMap));
    renderSeatPage();
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    fireEvent.click(screen.getAllByRole('button', { name: 'Continuar' })[0]);

    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
    expect(await screen.findByRole('heading', { name: 'Datos de pasajeros' })).toBeInTheDocument();
    expect(fetchMock.mock.calls[1][0]).toBe('/api/v1/reservations/holds');
  });
  it('hides every floor label when the vehicle has a single floor', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response({ ...seatMap, seats: seatMap.seats.map(seat => ({ ...seat, floor: 1 })) }));
    renderSeatPage();
    expect(await screen.findByRole('button', { name: 'Asiento 1, Libre' })).toBeInTheDocument();
    expect(screen.queryByRole('tablist', { name: 'Piso del vehículo' })).not.toBeInTheDocument();
    expect(screen.queryByText(/Piso 1/)).not.toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: /Piso/ })).not.toBeInTheDocument();
  });

  it('muestra arriba el stepper grande con la ayuda de la etapa y la barra compacta solo al salir de vista', async () => {
    installFakeIntersectionObserver();
    (global.fetch as jest.Mock).mockResolvedValue(response(seatMap));
    renderSeatPage();
    expect(await screen.findByRole('button', { name: 'Asiento 1, Libre' })).toBeInTheDocument();
    expect(screen.getByText('Elige dónde viajar')).toBeInTheDocument();
    expect(screen.getByText('Disponibilidad en tiempo real')).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Volver a los horarios' })).toHaveLength(1);
    expect(screen.getAllByRole('navigation', { name: 'Pasos de compra' })).toHaveLength(1);
    expect(screen.getByTestId('checkout-top-bar')).toHaveAttribute('aria-hidden', 'true');

    act(() => fakeObservers[0].trigger(false, -120));
    expect(screen.getAllByRole('navigation', { name: 'Pasos de compra' })).toHaveLength(2);
    expect(screen.getByTestId('checkout-top-bar')).not.toHaveAttribute('aria-hidden');
    expect(screen.getByText('Paso 1 de 4', { selector: 'p.tabular-nums' })).toBeVisible();
    expect(screen.getAllByRole('link', { name: 'Volver a los horarios' })).toHaveLength(2);

    act(() => fakeObservers[0].trigger(true, 40));
    expect(screen.getAllByRole('navigation', { name: 'Pasos de compra' })).toHaveLength(1);
    expect(screen.getByTestId('checkout-top-bar')).toHaveAttribute('aria-hidden', 'true');
  });

  it('no muestra la barra compacta sin IntersectionObserver', async () => {
    uninstallFakeIntersectionObserver();
    (global.fetch as jest.Mock).mockResolvedValue(response(seatMap));
    renderSeatPage();
    expect(await screen.findByRole('button', { name: 'Asiento 1, Libre' })).toBeInTheDocument();
    expect(screen.getAllByRole('navigation', { name: 'Pasos de compra' })).toHaveLength(1);
    expect(screen.getByTestId('checkout-top-bar')).toHaveAttribute('aria-hidden', 'true');
  });

  it('no muestra textos técnicos en inglés del servidor al cargar el mapa ni al retener', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(response({ title: 'Internal Server Error', detail: "Value cannot be null. (Parameter 'tripId')" }, false, 500));
    const failedMap = renderSeatPage();
    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos cargar el mapa de asientos. Inténtalo de nuevo.');
    expect(screen.queryByText(/Parameter/)).not.toBeInTheDocument();
    failedMap.unmount();

    fetchMock.mockReset();
    fetchMock.mockResolvedValueOnce(response(seatMap))
      .mockResolvedValueOnce(response({ title: 'Conflict', detail: 'The seat is not available.' }, false, 409))
      .mockResolvedValueOnce(response(seatMap));
    renderSeatPage();
    fireEvent.click(await screen.findByRole('button', { name: 'Asiento 1, Libre' }));
    fireEvent.click(screen.getAllByRole('button', { name: 'Continuar' })[0]);
    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos retener tus asientos. Elige otros o inténtalo de nuevo.');
    expect(fetchMock).toHaveBeenCalledTimes(3);
  });
});
