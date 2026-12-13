import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerDetailsPage, PassengerPurchaseCompletePage, PaymentPage } from '@/pages/PassengerCheckoutPages';
import { saveTripContext } from '@/lib/tripContextSession';
import { fakeObservers, installFakeIntersectionObserver, uninstallFakeIntersectionObserver } from '@/test/fakeIntersectionObserver';

const checkoutState = {
  hold: { reservationId: 'reservation-1', holdToken: 'opaque-hold-token', expiresAtUtc: '2099-12-01T10:10:00Z', seatNumbers: [3] },
  trip: { tripId: 'trip-1', companyId: 'company-1', companyName: 'Andes Express', agencyId: 'agency-1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 5 },
  search: '?origin=Ayacucho&destination=Huanta&date=2026-12-01',
};

function apiResponse(body: unknown, status = 200) {
  return { ok: status >= 200 && status < 300, status, json: async () => body };
}

function RouteStateDump() {
  const location = useLocation();
  return <output aria-label="Estado de navegación">{JSON.stringify(location.state)}</output>;
}

function renderCheckout() {
  return render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/pasajeros', state: checkoutState }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger', fullName: 'Ana Lucía Quispe Palomino', email: 'ana@example.test' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} /><Route path="/pasajero/reservas/:reservationId/pago" element={<h1>Pago seguro</h1>} /><Route path="/pasajero/viajes/:tripId/asientos" element={<h1>Mapa de asientos</h1>} /></Routes></AuthProvider></MemoryRouter>);
}

const stepHeading = (text: string) => (_: string, element: Element | null) => element?.tagName === 'P' && element.textContent === text;

describe('passenger details step', () => {
  beforeEach(() => { sessionStorage.clear(); localStorage.clear(); Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn() }); });
  afterEach(() => { jest.restoreAllMocks(); uninstallFakeIntersectionObserver(); });

  it('shows per-seat details, hold countdown, and updates the hold before continuing', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] }]))
      .mockResolvedValueOnce(apiResponse(null, 204));
    renderCheckout();

    expect(await screen.findByRole('heading', { name: 'Asiento 3' })).toBeInTheDocument();
    expect(screen.getByText(stepHeading('Paso 2 de 4 · Pasajeros'))).toBeInTheDocument();
    expect(screen.getByText('Datos de cada viajero')).toBeInTheDocument();
    expect(screen.getAllByRole('timer')).toHaveLength(1);
    expect(screen.queryByText(/Piso/)).not.toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole('button', { name: 'Ir a pagar' })).toBeEnabled());
    expect(screen.getByRole('timer')).toHaveTextContent('Tus asientos están reservados');
    expect(screen.getByText('mar 01 dic · 05:00')).toBeInTheDocument();
    expect(screen.getByText('Toyota Avanza · Avanza')).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Número de documento'), { target: { value: '12345678' } });
    fireEvent.change(screen.getByLabelText('Celular (+51)'), { target: { value: '999111222' } });
    fireEvent.change(screen.getByLabelText('Correo'), { target: { value: 'ana@example.test' } });
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));

    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
    expect(await screen.findByRole('heading', { name: 'Pago seguro' })).toBeInTheDocument();
    const [url, request] = fetchMock.mock.calls[1];
    expect(url).toBe('/api/v1/reservations/reservation-1/passengers');
    expect(JSON.parse(request.body as string)).toEqual({
      contactPhone: '999111222', contactEmail: 'ana@example.test', whatsappConsent: false,
      passengers: [{ reservationSeatId: 'reservation-seat-1', documentType: 'Dni', documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }],
    });
    expect(new Headers(request.headers).get('Authorization')).toBe('Bearer passenger-token');
  });

  it('uses the shared Lima date and time format on payment and the issued ticket', async () => {
    const checkoutStateWithPassengers = {
      ...checkoutState,
      passengers: [{ reservationSeatId: 'reservation-seat-1', documentType: 'Dni' as const, documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }],
      contact: { email: 'ana@example.test', firstName: 'Ana', lastName: 'Quispe' },
    };
    (global.fetch as jest.Mock).mockResolvedValueOnce(apiResponse({ provider: 'Fake', publicKey: '', currency: 'PEN', amountUnit: 'decimal' }));
    const paymentView = render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/pago', state: checkoutStateWithPassengers }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pago" element={<PaymentPage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByText('mar 01 dic · 05:00')).toBeInTheDocument();
    paymentView.unmount();

    const confirmed = { reservationId: 'reservation-1', tripId: 'trip-1', status: 'Confirmed', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: null, departureAtUtc: checkoutState.trip.departureAtUtc, arrivalAtUtc: checkoutState.trip.arrivalAtUtc, origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', price: 10, companyName: 'Andes Express', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: 'RA-T000001', status: 'Issued', documentType: 'Dni', documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }] };
    (global.fetch as jest.Mock).mockReset().mockResolvedValue(apiResponse([confirmed]));
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/emitido', state: checkoutStateWithPassengers }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByText('mar 01 dic · 05:00')).toBeInTheDocument();
  });

  it('muestra la barra compacta con «Paso 2 de 4» solo cuando el stepper sale de vista', async () => {
    installFakeIntersectionObserver();
    (global.fetch as jest.Mock).mockResolvedValue(apiResponse([]));
    renderCheckout();
    expect(await screen.findByRole('heading', { name: '¿Quiénes viajan?' })).toBeInTheDocument();
    const bar = screen.getByTestId('checkout-top-bar');
    expect(bar).toHaveAttribute('aria-hidden', 'true');
    expect(screen.getAllByRole('link', { name: 'Cambiar asientos' })).toHaveLength(1);
    act(() => fakeObservers[0].trigger(false, -80));
    expect(bar).not.toHaveAttribute('aria-hidden');
    expect(screen.getByText('Paso 2 de 4', { selector: 'p.tabular-nums' })).toBeVisible();
    expect(screen.getAllByRole('link', { name: 'Cambiar asientos' })).toHaveLength(2);
    act(() => fakeObservers[0].trigger(true, 10));
    expect(bar).toHaveAttribute('aria-hidden', 'true');
  });

  it('no muestra la barra compacta sin IntersectionObserver', async () => {
    uninstallFakeIntersectionObserver();
    (global.fetch as jest.Mock).mockResolvedValue(apiResponse([]));
    renderCheckout();
    expect(await screen.findByRole('heading', { name: '¿Quiénes viajan?' })).toBeInTheDocument();
    expect(screen.getByTestId('checkout-top-bar')).toHaveAttribute('aria-hidden', 'true');
  });

  it('releases the hold when the passenger chooses to change seats', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] }]))
      .mockResolvedValueOnce(apiResponse(null, 204));
    const storageSpy = jest.spyOn(Storage.prototype, 'setItem');
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/pasajeros', state: checkoutState }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} /><Route path="/pasajero/viajes/:tripId/asientos" element={<RouteStateDump />} /></Routes></AuthProvider></MemoryRouter>);
    fireEvent.click(await screen.findByRole('link', { name: 'Cambiar asientos' }));
    expect(await screen.findByLabelText('Estado de navegación')).toHaveTextContent(checkoutState.trip.destination);
    expect(screen.getByLabelText('Estado de navegación')).not.toHaveTextContent('reservation-1');
    expect(screen.getByLabelText('Estado de navegación')).not.toHaveTextContent('opaque-hold-token');
    expect(new Headers(fetchMock.mock.calls[1][1].headers).get('X-Hold-Token')).toBe('opaque-hold-token');
    expect(storageSpy).not.toHaveBeenCalled();
  });

  it('prefills the passenger name and email when choosing Soy yo', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] }]));
    renderCheckout();
    fireEvent.click(await screen.findByLabelText('Soy yo'));
    expect(screen.getByLabelText('Nombres')).toHaveValue('Ana Lucía Quispe');
    expect(screen.getByLabelText('Apellidos')).toHaveValue('Palomino');
    expect(screen.getByLabelText('Correo')).toHaveValue('ana@example.test');
  });

  it('prefills all available profile fields, including document and phone', async () => {
    (global.fetch as jest.Mock).mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] }]));
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/pasajeros', state: checkoutState }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger', fullName: 'Ana Lucía Quispe', firstNames: 'Ana Lucía', lastNames: 'Quispe', documentType: 'Dni', documentNumber: '12345678', phoneNumber: '999111222', email: 'ana@example.test' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} /></Routes></AuthProvider></MemoryRouter>);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Ir a pagar' })).toBeEnabled());
    fireEvent.click(await screen.findByLabelText('Soy yo'));
    await waitFor(() => expect(screen.getByLabelText('Nombres')).toHaveValue('Ana Lucía'));
    expect(screen.getByLabelText('Apellidos')).toHaveValue('Quispe');
    expect(screen.getByLabelText('Número de documento')).toHaveValue('12345678');
    expect(screen.getByLabelText('Celular (+51)')).toHaveValue('999111222');
    expect(screen.getByLabelText('Correo')).toHaveValue('ana@example.test');
  });

  it('restores passenger and trip details on refresh from the authenticated reservation list', async () => {
    sessionStorage.setItem('ra.hold.reservation-1', 'restored-hold-token');
    (global.fetch as jest.Mock).mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, departureAtUtc: checkoutState.trip.departureAtUtc, arrivalAtUtc: checkoutState.trip.arrivalAtUtc, origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', price: 10, contactEmail: 'ana@example.test', tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held', documentType: 'Dni', documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }] }]));
    render(<MemoryRouter initialEntries={['/pasajero/reservas/reservation-1/pasajeros']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} /><Route path="/pasajero/resultados" element={<h1>Resultados</h1>} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByLabelText('Nombres')).toHaveValue('Ana');
    expect(screen.getByLabelText('Apellidos')).toHaveValue('Quispe');
    expect(screen.getByLabelText('Número de documento')).toHaveValue('12345678');
    expect(screen.getByLabelText('Correo')).toHaveValue('ana@example.test');
    expect(screen.getByRole('heading', { name: 'Tu viaje' })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('link', { name: 'Cambiar asientos' }));
    await waitFor(() => expect(new Headers((global.fetch as jest.Mock).mock.calls[1][1].headers).get('X-Hold-Token')).toBe('restored-hold-token'));
  });

  it('restores a held reservation when navigation has the hold but no trip', async () => {
    saveTripContext(checkoutState.trip, checkoutState.search);
    (global.fetch as jest.Mock).mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] }]));
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/reservas/reservation-1/pasajeros', state: { hold: checkoutState.hold } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByRole('heading', { name: 'Asiento 3' })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Tu viaje' })).toBeInTheDocument();
    expect(screen.getByText('Ayacucho → Huanta')).toBeInTheDocument();
    expect(screen.queryByText('No encontramos la retención activa')).not.toBeInTheDocument();
  });

  it('applies one passenger profile to every selected seat', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, tickets: [
      { reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' },
      { reservationSeatId: 'reservation-seat-2', seatNumber: 4, floor: 1, ticketCode: null, status: 'Held' },
    ] }])).mockResolvedValueOnce(apiResponse(null, 204));
    renderCheckout();
    fireEvent.click(await screen.findByRole('radio', { name: /Un solo nombre para todos/ }));
    expect(screen.getByText('Titular de los asientos')).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Número de documento'), { target: { value: '12345678' } });
    fireEvent.change(screen.getByLabelText('Celular (+51)'), { target: { value: '999111222' } });
    fireEvent.change(screen.getByLabelText('Correo'), { target: { value: 'ana@example.test' } });
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
    const payload = JSON.parse(fetchMock.mock.calls[1][1].body as string);
    expect(payload.passengers).toHaveLength(2);
    expect(payload.passengers[0]).toMatchObject({ firstNames: 'Ana', lastNames: 'Quispe' });
    expect(payload.passengers[1]).toMatchObject({ reservationSeatId: 'reservation-seat-2', firstNames: 'Ana', lastNames: 'Quispe' });
  });

  it('reemplaza un error en inglés del servidor al guardar los datos de los pasajeros', async () => {
    const fetchMock = global.fetch as jest.Mock;
    fetchMock.mockResolvedValueOnce(apiResponse([{ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: checkoutState.hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] }]))
      .mockResolvedValueOnce(apiResponse({ title: 'Internal Server Error', detail: 'The reservation was not found.' }, 500));
    renderCheckout();
    await screen.findByRole('heading', { name: 'Asiento 3' });
    await waitFor(() => expect(screen.getByRole('button', { name: 'Ir a pagar' })).toBeEnabled());
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Número de documento'), { target: { value: '12345678' } });
    fireEvent.change(screen.getByLabelText('Celular (+51)'), { target: { value: '999111222' } });
    fireEvent.change(screen.getByLabelText('Correo'), { target: { value: 'ana@example.test' } });
    fireEvent.click(screen.getByRole('button', { name: 'Ir a pagar' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('No pudimos guardar los datos. Inténtalo de nuevo.');
    expect(screen.queryByText(/was not found/)).not.toBeInTheDocument();
  });
});
