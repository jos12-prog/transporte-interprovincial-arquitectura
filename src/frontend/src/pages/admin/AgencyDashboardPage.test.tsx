import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Outlet, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { getAgencyDashboard, type AgencyDashboard } from '@/api/agency-dashboard';
import { AgencyDashboardPage } from './AgencyDashboardPage';

jest.mock('@/api/agency-dashboard', () => ({ getAgencyDashboard: jest.fn() }));

const token = 'agency-dashboard-token';
const agencyId = 'agency-1';
const session = { accessToken: token, expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'admin-1', role: 'agency_admin' as const } };
const data: AgencyDashboard = {
  salesToday: 100, salesThisMonth: 2500, ticketsIssuedToday: 4, averageUpcomingOccupancy: 68.5,
  salesByChannelToday: [{ channel: 'Ventanilla', amount: 75 }, { channel: 'Online', amount: 25 }],
  salesByDay: Array.from({ length: 14 }, (_, index) => ({ localDate: `2026-12-${String(index + 1).padStart(2, '0')}`, totalAmount: index * 10, issuedTickets: index })),
  upcomingTrips: Array.from({ length: 8 }, (_, index) => ({ tripId: `trip-${index}`, origin: 'Ayacucho', destination: `Destino ${index}`, vehicleName: 'Toyota Avanza', vehicleModelName: 'Avanza', departureAtUtc: `2026-12-${String(index + 2).padStart(2, '0')}T13:00:00Z`, capacity: 6, confirmedSeats: index === 0 ? 5 : 2, occupancyPercent: index === 0 ? 83 : 33 })),
  alerts: [{ tripId: 'trip-0', destination: 'Huanta', departureAtUtc: '2026-12-02T13:00:00Z', confirmedSeats: 5, capacity: 6, occupancyPercent: 83 }],
};

function renderPage() {
  return render(<MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={session}><Routes><Route element={<Outlet context={{ agencyId, agencyName: 'Terminal Huamanga', companyName: 'Andes Express' }} />}><Route path="/" element={<AgencyDashboardPage />} /></Route></Routes></AuthProvider></MemoryRouter>);
}

describe('AgencyDashboardPage', () => {
  beforeEach(() => { jest.clearAllMocks(); jest.mocked(getAgencyDashboard).mockResolvedValue(data); });

  it('loads four KPIs, eight departures, local dates, the 70% alert and the 14-day chart', async () => {
    renderPage();
    await waitFor(() => expect(getAgencyDashboard).toHaveBeenCalledWith(session, agencyId));
    expect(await screen.findByRole('heading', { name: 'Panel de agencia' }, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'Indicadores' }).querySelectorAll('article')).toHaveLength(4);
    expect(screen.getByText('Ventas de hoy').closest('article')).toHaveTextContent('S/ 100.00');
    expect(screen.getByText('Próximas salidas').parentElement).toHaveTextContent('Destino 7');
    expect(screen.getByRole('region', { name: 'Alertas de ocupación' })).toHaveTextContent('83 %');
    expect(screen.getByRole('img', { name: 'Ventas por día' }).querySelectorAll('rect')).toHaveLength(14);
    expect(screen.getByText('Próximas salidas').parentElement).toHaveTextContent('mié 02 dic · 08:00');
  });

  it('shows loading and error states accessibly', async () => {
    jest.mocked(getAgencyDashboard).mockRejectedValueOnce(new Error('No se pudo cargar el panel.'));
    renderPage();
    expect(screen.getByRole('status', { name: 'Cargando panel' })).toBeInTheDocument();
    expect(await screen.findByRole('alert', {}, { timeout: 5000 })).toHaveTextContent('No se pudo cargar el panel.');
  });
});
