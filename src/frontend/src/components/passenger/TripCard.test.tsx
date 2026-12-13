import { fireEvent, render, screen, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import type { TripSearchResult } from '@/api/trips';
import { TripCard, TripCardSkeleton } from '@/components/passenger/TripCard';
import { getTripContext } from '@/lib/tripContextSession';

const trip: TripSearchResult = {
  tripId: 'trip-9', companyId: 'c1', companyName: 'Andes Express', agencyId: 'a1', agencyName: 'Agencia Ayacucho', agencyCity: 'Ayacucho',
  origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-11-23T13:00:00Z', arrivalAtUtc: '2026-11-23T15:30:00Z',
  vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 25, currency: 'PEN', availableSeats: 3,
};

function renderCard(value: TripSearchResult = trip) {
  return render(<MemoryRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><TripCard trip={value} search="?origin=Ayacucho&destination=Huanta&date=2026-11-23" /></MemoryRouter>);
}

describe('TripCard', () => {
  it('muestra horario, duración, empresa, vehículo, precio y asientos libres', () => {
    renderCard();
    const card = screen.getByRole('article');
    expect(within(card).getByRole('heading', { name: 'Andes Express' })).toBeInTheDocument();
    expect(within(card).getByText('08:00')).toBeInTheDocument();
    expect(within(card).getByText('10:30')).toBeInTheDocument();
    expect(within(card).getByText('2 h 30 min')).toBeInTheDocument();
    expect(within(card).getByText('Toyota Avanza · Avanza')).toBeInTheDocument();
    expect(within(card).getByText('3 asientos libres')).toBeInTheDocument();
    expect(within(card).getByText(/25\.00/)).toBeInTheDocument();
    expect(within(card).getByText('por pasajero')).toBeInTheDocument();
  });

  it('usa el singular cuando queda un asiento', () => {
    renderCard({ ...trip, availableSeats: 1 });
    expect(screen.getByText('1 asiento libre')).toBeInTheDocument();
  });

  it('guarda el contexto del viaje al elegir asiento', () => {
    sessionStorage.clear();
    renderCard();
    const link = screen.getByRole('link', { name: 'Elegir asiento' });
    expect(link).toHaveAttribute('href', '/pasajero/viajes/trip-9/asientos');
    fireEvent.click(link);
    expect(getTripContext('trip-9')).toEqual({ trip, search: '?origin=Ayacucho&destination=Huanta&date=2026-11-23' });
  });
});

describe('TripCardSkeleton', () => {
  it('se oculta a lectores de pantalla y comparte la altura mínima de la tarjeta', () => {
    const { container } = render(<TripCardSkeleton />);
    const skeleton = container.firstElementChild as HTMLElement;
    expect(skeleton).toHaveAttribute('aria-hidden', 'true');
    expect(skeleton.className).toContain('min-h-[272px]');
    expect(skeleton.className).toContain('lg:min-h-[152px]');
  });
});
