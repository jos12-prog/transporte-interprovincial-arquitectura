import { clearTripContext, getTripContext, saveTripContext } from './tripContextSession';

const trip = {
  tripId: 'trip-1', companyId: 'company-1', companyName: 'Andes Express', agencyId: 'agency-1',
  agencyName: 'Terminal Huamanga', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta',
  departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', vehicleModelName: 'Avanza',
  vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 5,
};

describe('trip context session', () => {
  beforeEach(() => sessionStorage.clear());

  it('stores, reads and clears a public trip context by trip id', () => {
    saveTripContext(trip, '?origin=Ayacucho&destination=Huanta');
    expect(getTripContext('trip-1')).toEqual({ trip, search: '?origin=Ayacucho&destination=Huanta' });
    saveTripContext({ ...trip, tripId: 'trip-2' }, '');
    clearTripContext('trip-1');
    expect(getTripContext('trip-1')).toBeNull();
    expect(getTripContext('trip-2')).not.toBeNull();
    clearTripContext();
    expect(getTripContext('trip-2')).toBeNull();
  });

  it('does not throw or return data when sessionStorage is unavailable', () => {
    const descriptor = Object.getOwnPropertyDescriptor(window, 'sessionStorage');
    Object.defineProperty(window, 'sessionStorage', { configurable: true, get: () => { throw new Error('blocked'); } });
    try {
      expect(() => saveTripContext(trip, '')).not.toThrow();
      expect(getTripContext('trip-1')).toBeNull();
      expect(() => clearTripContext()).not.toThrow();
    } finally {
      if (descriptor) Object.defineProperty(window, 'sessionStorage', descriptor);
      else Reflect.deleteProperty(window, 'sessionStorage');
    }
  });
});
