import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerTripsPage } from '@/pages/PassengerTripsPage';

describe('passenger trips page', () => {
  beforeEach(() => {
    const rows = [
      { reservationId: 'held-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: '2099-12-01T10:10:00Z', departureAtUtc: '2099-12-01T10:00:00Z', origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', tickets: [{ reservationSeatId: 'seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] },
      { reservationId: 'old-1', tripId: 'trip-2', status: 'Confirmed', createdAtUtc: '2024-01-01T10:00:00Z', expiresAtUtc: null, departureAtUtc: '2024-01-02T10:00:00Z', origin: 'Ayacucho', destination: 'Lima', vehicleName: 'Bus', vehicleModelName: 'Bus 1 piso', tickets: [{ reservationSeatId: 'seat-2', seatNumber: 6, floor: 1, ticketCode: 'RA-T000456', status: 'Confirmed' }] },
      { reservationId: 'cancel-1', tripId: 'trip-3', status: 'Cancelled', createdAtUtc: '2024-01-01T10:00:00Z', expiresAtUtc: null, tickets: [] },
    ];
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValue({ ok: true, json: async () => rows }) });
  });

  it('separates upcoming, past and cancelled reservations and resumes only own held payment', async () => {
    render(<MemoryRouter initialEntries={['/pasajero/pasajes']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }}><Routes><Route path="/pasajero/pasajes" element={<PassengerTripsPage />} /><Route path="/pasajero/reservas/:reservationId/pago" element={<h1>Pago reanudado</h1>} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByText('Ayacucho → Huanta')).toBeInTheDocument();
    expect(screen.getByText('Revisa tus pasajes y reservas.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Buscar viaje' })).toBeInTheDocument();
    expect(screen.getByText(/05:00 · Empresa · Asientos 3/)).toBeInTheDocument();
    expect(screen.queryByText(/Toyota Avanza|Ayacucho · Asientos/)).not.toBeInTheDocument();
    expect(screen.getByText('DIC')).toBeInTheDocument();
    expect(screen.getByRole('timer')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('tab', { name: /Pasados/ }));
    expect(await screen.findByText('Ayacucho → Lima')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ver pasaje' })).toHaveAttribute('href', '/pasajero/reservas/old-1/emitido');
    expect(screen.getByRole('link', { name: 'Ver pasaje' })).toHaveClass('border-primary-700');
    fireEvent.click(screen.getByRole('tab', { name: /Cancelados/ }));
    expect(await screen.findByText('Cancelado')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('tab', { name: /Próximos/ }));
    fireEvent.click(screen.getByRole('button', { name: 'Completar pago' }));
    expect(await screen.findByRole('heading', { name: 'Pago reanudado' })).toBeInTheDocument();
  });
});
