import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerTripsPage } from '@/pages/PassengerTripsPage';

describe('passenger trips page', () => {
  beforeEach(() => {
    const rows = [
      { reservationId: 'held-1', tripId: 'trip-1', status: 'Held', createdAtUtc: '2026-12-01T10:00:00Z', expiresAtUtc: '2099-12-01T10:10:00Z', departureAtUtc: '2099-12-01T10:00:00Z', origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', tickets: [{ reservationSeatId: 'seat-1', seatNumber: 3, floor: 1, ticketCode: null, status: 'Held' }] },
      { reservationId: 'old-1', tripId: 'trip-2', status: 'Confirmed', createdAtUtc: '2024-01-01T10:00:00Z', expiresAtUtc: null, departureAtUtc: '2024-01-02T10:00:00Z', origin: 'Ayacucho', destination: 'Huanta', vehicleName: 'Bus', vehicleModelName: 'Bus 1 piso', tickets: [{ reservationSeatId: 'seat-2', seatNumber: 6, floor: 1, ticketCode: 'RA-T000456', status: 'Confirmed' }] },
      { reservationId: 'cancel-1', tripId: 'trip-3', status: 'Cancelled', createdAtUtc: '2024-01-01T10:00:00Z', expiresAtUtc: null, tickets: [] },
    ];
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValue({ ok: true, json: async () => rows }) });
  });

  it('las pestañas no muestran barra de desplazamiento visible ni scroll vertical', async () => {
    render(<MemoryRouter initialEntries={['/pasajero/pasajes']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'passenger-1', role: 'passenger' } }}><Routes><Route path="/pasajero/pasajes" element={<PassengerTripsPage />} /></Routes></AuthProvider></MemoryRouter>);
    const tabs = await screen.findByRole('tablist', { name: 'Mis viajes' });
    expect(tabs).toHaveClass('grid', 'grid-cols-3');
    expect(tabs.className).not.toMatch(/overflow-(auto|y-auto|scroll|x)/);
    screen.getAllByRole('tab').forEach(tab => expect(tab).not.toHaveClass('-mb-px'));
    expect(await screen.findByText('Ayacucho → Huanta')).toBeInTheDocument();
  });

  it('separates upcoming, past and cancelled reservations and resumes only own held payment', async () => {
    render(<MemoryRouter initialEntries={['/pasajero/pasajes']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }}><Routes><Route path="/pasajero/pasajes" element={<PassengerTripsPage />} /><Route path="/pasajero/reservas/:reservationId/pago" element={<h1>Pago reanudado</h1>} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByText('Ayacucho → Huanta')).toBeInTheDocument();
    expect(screen.getByText('Revisa tus pasajes y reservas.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Buscar viaje' })).toBeInTheDocument();
    expect(screen.getByText('05:00')).toBeInTheDocument();
    expect(screen.getByText(/Asiento 3/)).toBeInTheDocument();
    expect(screen.queryByText(/Toyota Avanza/)).not.toBeInTheDocument();
    expect(screen.getByText('DIC')).toBeInTheDocument();
    expect(screen.getByRole('timer')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('tab', { name: /Pasados/ }));
    expect(await screen.findByText('Ayacucho → Huanta')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ver pasaje' })).toHaveAttribute('href', '/pasajero/reservas/old-1/emitido');
    expect(screen.getByRole('link', { name: 'Ver pasaje' })).toHaveClass('border-primary-700');
    expect(screen.getAllByRole('button', { name: 'Descargar pasajes' })).toHaveLength(1);
    expect(screen.getByText(/Asiento 6/)).toBeInTheDocument();
    expect(screen.queryByText(/Piso/)).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('tab', { name: /Cancelados/ }));
    expect(await screen.findByText('Cancelado')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('tab', { name: /Próximos/ }));
    fireEvent.click(screen.getByRole('button', { name: 'Completar pago' }));
    expect(await screen.findByRole('heading', { name: 'Pago reanudado' })).toBeInTheDocument();
  });

  it('muestra un mensaje en español cuando el servidor responde con texto técnico en inglés', async () => {
    Object.defineProperty(globalThis, 'fetch', { configurable: true, writable: true, value: jest.fn().mockResolvedValue({ ok: false, status: 500, json: async () => ({ title: 'Internal Server Error', detail: 'The request was invalid.' }) }) });
    render(<MemoryRouter initialEntries={['/pasajero/pasajes']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }}><Routes><Route path="/pasajero/pasajes" element={<PassengerTripsPage />} /></Routes></AuthProvider></MemoryRouter>);
    expect(await screen.findByText(/No pudimos cargar tus viajes\. Inténtalo de nuevo\./)).toBeInTheDocument();
    expect(screen.queryByText(/request was invalid/i)).not.toBeInTheDocument();
  });

  it('las tres pestañas caben en una grilla de 3 columnas sin desplazamiento horizontal', async () => {
    render(<MemoryRouter initialEntries={['/pasajero/pasajes']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'passenger-token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }}><Routes><Route path="/pasajero/pasajes" element={<PassengerTripsPage />} /></Routes></AuthProvider></MemoryRouter>);
    const list = await screen.findByRole('tablist', { name: 'Mis viajes' });
    expect(list).toHaveClass('grid', 'grid-cols-3');
    expect(list.className).not.toMatch(/overflow-x/);
    await screen.findByText('Ayacucho → Huanta');
    const tabs = screen.getAllByRole('tab');
    expect(tabs).toHaveLength(3);
    expect(tabs.map(tab => tab.textContent)).toEqual(['Próximos1', 'Pasados1', 'Cancelados1']);
    tabs.forEach(tab => { expect(tab).toHaveClass('min-h-11', 'min-w-0'); expect(tab.className).not.toMatch(/truncate|shrink-0/); });
    expect(screen.getByRole('tabpanel')).toBeInTheDocument();
  });
});
