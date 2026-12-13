import { render, screen, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerPurchaseCompletePage } from '@/pages/PassengerCheckoutPages';

const ticket = (seatNumber: number, passengerKey: string, firstNames: string) => ({ reservationSeatId: `seat-${seatNumber}`, seatNumber, floor: 1, ticketCode: `RA-T00000${seatNumber}`, status: 'Issued', passengerKey, documentType: 'Dni', documentNumber: '12345678', firstNames, lastNames: 'Quispe' });
const reservation = (tickets: unknown[]) => ({ reservationId: 'reservation-1', tripId: 'trip-1', status: 'Confirmed', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: null, departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', price: 10, companyName: 'Andes Express', agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', tickets });

async function renderIssued(tickets: unknown[]) {
  Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValue({ ok: true, status: 200, json: async () => [reservation(tickets)], text: async () => '<svg xmlns="http://www.w3.org/2000/svg"/>' }) });
  render(<MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }} initialEntries={['/pasajero/reservas/reservation-1/emitido']}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/reservas/:reservationId/emitido" element={<PassengerPurchaseCompletePage />} /></Routes></AuthProvider></MemoryRouter>);
  expect((await screen.findAllByRole('img', { name: /Código QR/ })).length).toBe(tickets.length);
}

describe('QR del pasaje emitido', () => {
  afterEach(() => jest.restoreAllMocks());

  it('con varios asientos del mismo pasajero van en una franja inferior de la tarjeta, cada uno con su asiento y código', async () => {
    await renderIssued([ticket(3, 'k1', 'Ana'), ticket(4, 'k1', 'Ana'), ticket(5, 'k1', 'Ana')]);
    const card = screen.getByRole('article', { name: /Ana Quispe · Asientos 3, 4 y 5/ });
    const strip = within(card).getByTestId('ticket-qr-strip');
    expect(within(card).queryByTestId('ticket-qr-side')).not.toBeInTheDocument();
    expect(card).not.toHaveClass('sm:grid-cols-[minmax(0,1fr)_200px]');
    expect(card.lastElementChild).toBe(strip);
    expect(strip.querySelector('.grid')).toHaveClass('grid-cols-2', 'sm:grid-cols-3');
    for (const seat of [3, 4, 5]) {
      const item = within(strip).getByRole('group', { name: `Asiento ${seat}` });
      expect(item).toHaveTextContent(`Asiento ${seat}`);
      expect(item).toHaveTextContent(`RA-T00000${seat}`);
      expect(within(item).getByRole('img', { name: `Código QR RA-T00000${seat}` })).toBeInTheDocument();
    }
    expect(within(strip).getAllByRole('group')).toHaveLength(3);
  });

  it('dos asientos usan dos columnas también en pantallas anchas, sin columna vacía', async () => {
    await renderIssued([ticket(3, 'k1', 'Ana'), ticket(4, 'k1', 'Ana')]);
    const strip = screen.getByTestId('ticket-qr-strip');
    const grid = strip.querySelector('.grid') as HTMLElement;
    expect(grid).toHaveClass('grid-cols-2', 'sm:grid-cols-2');
    expect(grid).not.toHaveClass('sm:grid-cols-3');
  });

  it('con un solo asiento por tarjeta se mantiene la columna lateral', async () => {
    await renderIssued([ticket(3, 'k1', 'Ana'), ticket(4, 'k2', 'Luis')]);
    expect(screen.queryByTestId('ticket-qr-strip')).not.toBeInTheDocument();
    const sides = screen.getAllByTestId('ticket-qr-side');
    expect(sides).toHaveLength(2);
    const card = screen.getByRole('article', { name: /Ana Quispe · Asiento 3/ });
    expect(card).toHaveClass('sm:grid-cols-[minmax(0,1fr)_200px]');
    expect(within(card).getByTestId('ticket-qr-side')).toHaveTextContent('RA-T000003');
    expect(card.lastElementChild).toBe(within(card).getByTestId('ticket-qr-side'));
  });
});
