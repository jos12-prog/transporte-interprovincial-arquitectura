import { act, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerDetailsPage, PassengerPurchaseCompletePage, PaymentPage } from '@/pages/PassengerCheckoutPages';
import { SeatSelectionPage } from '@/pages/SeatSelectionPage';
import { activeObserver, installFakeIntersectionObserver, uninstallFakeIntersectionObserver } from '@/test/fakeIntersectionObserver';

/**
 * Barra compacta de la compra (8.1): en cada pantalla el IntersectionObserver debe vigilar el
 * centinela que está justo encima del stepper grande, y la barra solo se muestra al salir por arriba.
 * Un observador sobre el bloque entero del stepper (o sobre otro nodo) haría fallar estas pruebas.
 */
const trip = { tripId: 'trip-1', companyId: 'c1', companyName: 'Andes Express', agencyId: 'a1', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 5 };
const hold = { reservationId: 'reservation-1', holdToken: 'opaque-hold-token', expiresAtUtc: '2099-12-01T10:10:00Z', seatNumbers: [3] };
const passengers = [{ reservationSeatId: 'reservation-seat-1', documentType: 'Dni' as const, documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }];
const state = { hold, trip, search: '?origin=Ayacucho', passengers, contact: { email: 'ana@example.test', firstName: 'Ana', lastName: 'Quispe' } };
const held = { reservationId: 'reservation-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: hold.expiresAtUtc, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] };
const confirmed = { ...held, status: 'Confirmed', expiresAtUtc: null, tickets: [{ reservationSeatId: 'reservation-seat-1', seatNumber: 3, floor: 1, ticketCode: 'RA-T000001', status: 'Issued', passengerKey: 'k1', documentType: 'Dni', documentNumber: '12345678', firstNames: 'Ana', lastNames: 'Quispe' }] };
const seatMap = { tripId: 'trip-1', seats: [{ tripSeatId: 'seat-1', number: 1, row: 1, column: 1, floor: 1, status: 'Available' }] };

const ok = (body: unknown) => ({ ok: true, status: 200, json: async () => body, text: async () => '' });
const future = { v7_startTransition: true, v7_relativeSplatPath: true };
const session = { accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' as const } };

function mount(path: string, pattern: string, element: JSX.Element) {
  return render(<MemoryRouter future={future} initialEntries={[{ pathname: path, state }]}><AuthProvider initialSession={session}><Routes><Route path={pattern} element={element} /></Routes></AuthProvider></MemoryRouter>);
}

const screens = [
  { name: 'Asientos', step: 1, ready: 'Elige tus asientos', back: 'Volver a los horarios', fetch: () => ok(seatMap), render: () => mount('/pasajero/viajes/trip-1/asientos', '/pasajero/viajes/:tripId/asientos', <SeatSelectionPage />) },
  { name: 'Pasajeros', step: 2, ready: '¿Quiénes viajan?', back: 'Cambiar asientos', fetch: () => ok([held]), render: () => mount('/pasajero/reservas/reservation-1/pasajeros', '/pasajero/reservas/:reservationId/pasajeros', <PassengerDetailsPage />) },
  { name: 'Pago', step: 3, ready: 'Pago', back: 'Editar datos de pasajeros', fetch: () => ok({ provider: 'Fake', publicKey: '', currency: 'PEN', amountUnit: 'decimal' }), render: () => mount('/pasajero/reservas/reservation-1/pago', '/pasajero/reservas/:reservationId/pago', <PaymentPage />) },
] as const;

describe('barra compacta de la compra por pantalla', () => {
  beforeEach(() => {
    sessionStorage.clear();
    installFakeIntersectionObserver();
  });
  afterEach(() => { jest.restoreAllMocks(); uninstallFakeIntersectionObserver(); });

  it.each(screens)('$name: observa el centinela sobre el stepper, oculta al inicio, visible al salir por arriba y oculta al volver', async screenCase => {
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValue(screenCase.fetch()) });
    screenCase.render();
    expect(await screen.findByRole('heading', { name: screenCase.ready })).toBeInTheDocument();

    const sentinel = screen.getByTestId('checkout-stepper-sentinel');
    expect(activeObserver().targets).toEqual([sentinel]);
    expect(sentinel.nextElementSibling).toBe(screen.getByRole('navigation', { name: 'Pasos de compra' }));

    const bar = screen.getByTestId('checkout-top-bar');
    expect(bar).toHaveAttribute('aria-hidden', 'true');
    expect(screen.getAllByRole('link', { name: screenCase.back })).toHaveLength(1);

    act(() => activeObserver().trigger(false, -80));
    expect(bar).not.toHaveAttribute('aria-hidden');
    expect(screen.getByText(`Paso ${screenCase.step} de 4`, { selector: 'p.tabular-nums' })).toBeVisible();
    expect(screen.getAllByRole('link', { name: screenCase.back })).toHaveLength(2);

    act(() => activeObserver().trigger(true, 10));
    expect(bar).toHaveAttribute('aria-hidden', 'true');
    expect(screen.getAllByRole('link', { name: screenCase.back })).toHaveLength(1);
  });

  it('Pasaje emitido: muestra los 4 pasos completos y «Ir a mis viajes» en lugar de «Volver»', async () => {
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValue(ok([confirmed])) });
    mount('/pasajero/reservas/reservation-1/emitido', '/pasajero/reservas/:reservationId/emitido', <PassengerPurchaseCompletePage />);
    expect(await screen.findByRole('heading', { name: /Tu viaje está confirmado/ })).toBeInTheDocument();

    expect(await screen.findByAltText('Código QR RA-T000001')).toBeInTheDocument();
    const sentinel = screen.getByTestId('checkout-stepper-sentinel');
    expect(activeObserver().targets).toEqual([sentinel]);
    expect(sentinel.nextElementSibling).toBe(screen.getByRole('navigation', { name: 'Pasos de compra' }));

    const bar = screen.getByTestId('checkout-top-bar');
    expect(bar).toHaveAttribute('aria-hidden', 'true');
    act(() => activeObserver().trigger(false, -80));
    expect(bar).not.toHaveAttribute('aria-hidden');
    expect(screen.getByText('Compra completa', { selector: 'p.tabular-nums' })).toBeVisible();
    expect(screen.queryByRole('link', { name: /Volver/ })).not.toBeInTheDocument();
    const links = screen.getAllByRole('link', { name: 'Ir a mis viajes' });
    expect(links).toHaveLength(2);
    links.forEach(link => expect(link).toHaveAttribute('href', '/pasajero/pasajes'));
    const items = [...bar.querySelectorAll('ol > li')];
    expect(items).toHaveLength(4);
    items.forEach(item => { expect(item).not.toHaveAttribute('aria-current'); expect(item.querySelector('svg')).not.toBeNull(); });

    act(() => activeObserver().trigger(true, 10));
    expect(bar).toHaveAttribute('aria-hidden', 'true');
    expect(screen.getAllByRole('link', { name: 'Ir a mis viajes' })).toHaveLength(1);
  });
});
