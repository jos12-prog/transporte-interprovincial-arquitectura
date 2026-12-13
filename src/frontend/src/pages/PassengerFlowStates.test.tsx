import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerLayout } from '@/layouts/PassengerLayout';
import { PassengerDetailsPage, PaymentPage } from '@/pages/PassengerCheckoutPages';
import { PassengerHelpPage } from '@/pages/PassengerHelpPage';
import { PassengerTripsPage } from '@/pages/PassengerTripsPage';
import { SeatSelectionPage } from '@/pages/SeatSelectionPage';

const trip = { tripId: 'trip-1', companyId: 'c1', companyName: 'Andes Express', agencyId: 'a1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 5 };
const search = '?origin=Ayacucho&destination=Huanta&date=2026-12-01';
const passengers = [{ reservationSeatId: 'seat-res-1', documentType: 'Dni' as const, documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }];
const session = { accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' as const, fullName: 'Ana Quispe' } };
const future = { v7_startTransition: true, v7_relativeSplatPath: true };

function response(body: unknown, status = 200) { return { ok: status >= 200 && status < 300, status, json: async () => body, text: async () => '' }; }

function renderAt(entry: string | { pathname: string; state: unknown }, routes: JSX.Element) {
  return render(<MemoryRouter initialEntries={[entry]} future={future}><AuthProvider initialSession={session}><Routes>{routes}</Routes></AuthProvider></MemoryRouter>);
}

beforeEach(() => {
  sessionStorage.clear();
  localStorage.clear();
  Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn() });
  Object.defineProperty(globalThis, 'crypto', { configurable: true, value: { randomUUID: () => 'request-1' } });
});
afterEach(() => jest.restoreAllMocks());

describe('selección de asiento: estados', () => {
  const seatRoutes = <><Route path="/pasajero/viajes/:tripId/asientos" element={<SeatSelectionPage />} /></>;

  it('muestra un esqueleto mientras carga el mapa', () => {
    (global.fetch as jest.Mock).mockReturnValue(new Promise(() => undefined));
    renderAt({ pathname: '/pasajero/viajes/trip-1/asientos', state: { trip, search } }, seatRoutes);
    expect(screen.getByRole('status', { name: 'Cargando mapa' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Continuar' })).toBeDisabled();
  });

  it('explica el error de carga y ofrece ver otros horarios', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response({ title: 'Error', detail: 'Servicio no disponible.' }, 503));
    renderAt({ pathname: '/pasajero/viajes/trip-1/asientos', state: { trip, search } }, seatRoutes);
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('No pudimos cargar el mapa de asientos');
    expect(alert).toHaveTextContent('Servicio no disponible.');
    expect(within(alert).getByRole('link', { name: 'Ver otros horarios' })).toHaveAttribute('href', `/pasajero/resultados${search}`);
  });

  it('muestra el estado vacío cuando el viaje no tiene mapa', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response({ tripId: 'trip-1', seats: [] }));
    renderAt({ pathname: '/pasajero/viajes/trip-1/asientos', state: { trip, search } }, seatRoutes);
    expect(await screen.findByRole('heading', { name: 'No hay un mapa disponible para este viaje' })).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Volver a los horarios' }).length).toBeGreaterThan(1);
  });

  it('antes de elegir asientos el resumen lo indica y el total es cero', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response({ tripId: 'trip-1', seats: [{ tripSeatId: 's1', number: 1, row: 1, column: 1, floor: 1, status: 'Available' }] }));
    renderAt({ pathname: '/pasajero/viajes/trip-1/asientos', state: { trip, search } }, seatRoutes);
    await screen.findByRole('button', { name: 'Asiento 1, Libre' });
    expect(screen.getAllByText('Aún no eliges asientos').length).toBeGreaterThan(0);
    expect(screen.getByRole('button', { name: 'Continuar' })).toBeDisabled();
    fireEvent.click(screen.getByRole('button', { name: 'Asiento 1, Libre' }));
    expect(screen.getByText('1 asiento seleccionado')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Continuar' })).toBeEnabled();
  });
});

describe('datos de pasajeros: retención expirada', () => {
  it('informa la expiración, ofrece elegir asientos otra vez y no muestra Lima', async () => {
    const hold = { reservationId: 'reservation-1', holdToken: 'tok', expiresAtUtc: '2020-01-01T00:00:00Z', seatNumbers: [3] };
    (global.fetch as jest.Mock).mockResolvedValue(response([]));
    renderAt({ pathname: '/pasajero/reservas/reservation-1/pasajeros', state: { hold, trip, search } }, <Route path="/pasajero/reservas/:reservationId/pasajeros" element={<PassengerDetailsPage />} />);
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('La retención de tus asientos expiró');
    expect(within(alert).getByRole('link', { name: 'Elegir asientos' })).toHaveAttribute('href', `/pasajero/viajes/trip-1/asientos${search}`);
    expect(screen.queryByRole('timer')).not.toBeInTheDocument();
    expect(document.body.textContent).not.toMatch(/lima/i);
  });
});

describe('pago: estados', () => {
  const payRoutes = <Route path="/pasajero/reservas/:reservationId/pago" element={<PaymentPage />} />;
  const payState = (expiresAtUtc: string) => ({ pathname: '/pasajero/reservas/reservation-1/pago', state: { hold: { reservationId: 'reservation-1', holdToken: 'tok', expiresAtUtc, seatNumbers: [3] }, trip, search, passengers, contact: { email: 'ana@example.test', firstName: 'Ana', lastName: 'Quispe' } } });
  const fake = response({ provider: 'Fake', publicKey: '', currency: 'PEN', amountUnit: 'decimal' });

  it('con la retención vencida bloquea Pagar y ofrece volver a elegir asientos', async () => {
    (global.fetch as jest.Mock).mockResolvedValueOnce(fake);
    renderAt(payState('2020-01-01T00:00:00Z'), payRoutes);
    expect(await screen.findByRole('alert')).toHaveTextContent('La retención de tus asientos expiró');
    expect(screen.getByRole('link', { name: 'Elegir asientos' })).toHaveAttribute('href', `/pasajero/viajes/trip-1/asientos${search}`);
    await waitFor(() => expect(screen.getByRole('button', { name: 'Pagar S/ 10.00' })).toBeDisabled());
  });

  it('muestra el tiempo para pagar con una retención vigente', async () => {
    (global.fetch as jest.Mock).mockResolvedValueOnce(fake);
    renderAt(payState('2099-12-01T10:10:00Z'), payRoutes);
    expect(await screen.findByRole('timer')).toHaveTextContent('Paga antes de');
  });

  it('mientras confirma el pago muestra el estado de proceso y bloquea la acción', async () => {
    (global.fetch as jest.Mock).mockResolvedValueOnce(fake).mockReturnValueOnce(new Promise(() => undefined));
    renderAt(payState('2099-12-01T10:10:00Z'), payRoutes);
    fireEvent.click(await screen.findByRole('button', { name: 'Simular pago aprobado' }));
    expect(await screen.findByRole('status')).toHaveTextContent('Confirmando tu pago');
    expect(screen.getByRole('button', { name: 'Confirmando pago…' })).toBeDisabled();
  });

  it('ante un rechazo dice qué pasó y cómo seguir sin perder el botón de pago', async () => {
    (global.fetch as jest.Mock).mockResolvedValueOnce(fake).mockResolvedValueOnce(response({ paymentId: 'p1', status: 'Rejected', userMessage: 'Tarjeta rechazada' }));
    renderAt(payState('2099-12-01T10:10:00Z'), payRoutes);
    fireEvent.click(await screen.findByRole('button', { name: 'Simular rechazo' }));
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('No se completó el pago');
    expect(alert).toHaveTextContent('Tarjeta rechazada');
    expect(alert).toHaveTextContent('usa otra tarjeta');
    expect(screen.getByRole('button', { name: 'Pagar S/ 10.00' })).toBeEnabled();
  });
});

describe('Mis viajes: estados', () => {
  const tripsRoutes = <Route path="/pasajero/pasajes" element={<PassengerTripsPage />} />;

  it('muestra esqueletos mientras carga', () => {
    (global.fetch as jest.Mock).mockReturnValue(new Promise(() => undefined));
    renderAt('/pasajero/pasajes', tripsRoutes);
    expect(screen.getByRole('status', { name: 'Cargando tus viajes' })).toBeInTheDocument();
  });

  it('sin viajes ofrece buscar pasajes en cada grupo', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response([]));
    renderAt('/pasajero/pasajes', tripsRoutes);
    expect(await screen.findByRole('heading', { name: 'No tienes viajes próximos' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Buscar pasajes' })).toHaveAttribute('href', '/pasajero');
    fireEvent.click(screen.getByRole('tab', { name: /Pasados/ }));
    expect(screen.getByRole('heading', { name: 'Aún no tienes viajes pasados' })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('tab', { name: /Cancelados/ }));
    expect(screen.getByRole('heading', { name: 'No tienes viajes cancelados' })).toBeInTheDocument();
    expect(screen.getByRole('tabpanel')).toBeInTheDocument();
  });

  it('si falla la carga explica qué pasó y cómo seguir', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response({ detail: 'Sin conexión con el servidor.' }, 500));
    renderAt('/pasajero/pasajes', tripsRoutes);
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('No pudimos cargar tus viajes');
    expect(alert).toHaveTextContent('Actualiza la página');
  });

  it('dibuja la línea de ruta con la duración y el pasaje emitido', async () => {
    (global.fetch as jest.Mock).mockResolvedValue(response([{ reservationId: 'r1', tripId: 't1', status: 'Confirmed', createdAtUtc: '2099-01-01T00:00:00Z', expiresAtUtc: null, departureAtUtc: '2099-12-01T10:00:00Z', arrivalAtUtc: '2099-12-01T12:15:00Z', origin: 'Ayacucho', destination: 'Cangallo', companyName: 'Andes Express', tickets: [{ reservationSeatId: 's1', seatNumber: 7, floor: 1, ticketCode: 'RA-T000777', status: 'Confirmed' }] }]));
    renderAt('/pasajero/pasajes', tripsRoutes);
    expect(await screen.findByText('Ayacucho → Cangallo')).toBeInTheDocument();
    expect(screen.getByText('2 h 15 min')).toBeInTheDocument();
    expect(screen.getByText('05:00')).toBeInTheDocument();
    expect(screen.getByText('07:15')).toBeInTheDocument();
    expect(screen.getByText(/Andes Express/)).toBeInTheDocument();
    expect(screen.getByText('Pasaje RA-T000777')).toBeInTheDocument();
  });
});

describe('ayuda del pasajero', () => {
  it('responde las preguntas frecuentes con acordeones accesibles', () => {
    render(<MemoryRouter future={future}><PassengerHelpPage /></MemoryRouter>);
    expect(screen.getByRole('heading', { name: '¿En qué podemos ayudarte?' })).toBeInTheDocument();
    expect(screen.getByText('¿Cuánto dura la retención?')).toBeInTheDocument();
    expect(screen.getByText(/10 minutos mientras completas el pago/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Buscar viajes' })).toHaveAttribute('href', '/pasajero');
  });
});

describe('navegación inferior en el flujo de compra', () => {
  function renderLayout(path: string) {
    return render(<MemoryRouter initialEntries={[path]} future={future}><AuthProvider initialSession={session}><Routes><Route path="/pasajero" element={<PassengerLayout />}><Route path="viajes/:tripId/asientos" element={<h1>Asientos</h1>} /><Route path="reservas/:id/pago" element={<h1>Pago</h1>} /><Route path="reservas/:id/emitido" element={<h1>Pasaje emitido</h1>} /><Route path="pasajes" element={<h1>Mis viajes</h1>} /></Route></Routes></AuthProvider></MemoryRouter>);
  }

  it.each(['/pasajero/viajes/trip-1/asientos', '/pasajero/reservas/r1/pago', '/pasajero/reservas/r1/emitido'])('oculta la navegación inferior y el asistente en %s', path => {
    renderLayout(path);
    expect(screen.queryByRole('navigation', { name: 'Navegación inferior pasajero' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Asistente/ })).not.toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Navegación de pasajero' })).toBeInTheDocument();
  });

  it('la conserva fuera del flujo de compra', () => {
    renderLayout('/pasajero/pasajes');
    expect(screen.getByRole('navigation', { name: 'Navegación inferior pasajero' })).toBeInTheDocument();
  });
});
