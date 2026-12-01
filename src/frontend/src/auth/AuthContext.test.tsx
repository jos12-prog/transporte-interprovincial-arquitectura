import { act, fireEvent, render, screen } from '@testing-library/react';
import { AuthProvider, useAuth } from '@/auth/AuthContext';
import { saveTripContext } from '@/lib/tripContextSession';
import { SESSION_EXPIRED_EVENT } from '@/api/authenticatedFetch';

function SessionProbe() {
  const { session, setSession, signOut } = useAuth();
  return <div><output>{session?.user.id ?? 'sin sesión'}</output><button onClick={() => setSession({ accessToken: 'remembered', expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } })}>guardar sesión</button><button onClick={() => setSession({ accessToken: 'remembered', expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'p1', role: 'passenger' } }, true)}>recordar</button><button onClick={signOut}>salir</button></div>;
}

describe('AuthProvider persistence', () => {
  beforeEach(() => { sessionStorage.clear(); localStorage.clear(); });

  it('stores remembered sessions in localStorage and restores after remount', () => {
    const first = render(<AuthProvider><SessionProbe /></AuthProvider>);
    fireEvent.click(screen.getByRole('button', { name: 'recordar' }));
    expect(localStorage.getItem('ra.session')).toContain('remembered');
    first.unmount();
    render(<AuthProvider><SessionProbe /></AuthProvider>);
    expect(screen.getByText('p1')).toBeInTheDocument();
  });

  it('stores default sessions in sessionStorage, discards expired sessions, and clears both stores on sign out', () => {
    localStorage.setItem('ra.session', JSON.stringify({ accessToken: 'old', expiresAtUtc: '2000-01-01T00:00:00Z', user: { id: 'old', role: 'passenger' } }));
    render(<AuthProvider><SessionProbe /></AuthProvider>);
    expect(screen.getByText('sin sesión')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'recordar' }));
    sessionStorage.setItem('ra.hold.reservation-1', 'opaque');
    const trip = { tripId: 'trip-1', companyId: 'c1', companyName: 'Andes Express', agencyId: 'a1', agencyName: 'Terminal', agencyCity: 'Ayacucho', origin: 'Ayacucho', destination: 'Huanta', departureAtUtc: '2026-12-01T10:00:00Z', arrivalAtUtc: '2026-12-01T11:00:00Z', vehicleModelName: 'Avanza', vehicleDisplayName: 'Toyota Avanza', price: 10, currency: 'PEN', availableSeats: 4 };
    saveTripContext(trip, '?origin=Ayacucho');
    saveTripContext({ ...trip, tripId: 'trip-2' }, '?origin=Huanta');
    fireEvent.click(screen.getByRole('button', { name: 'salir' }));
    expect(sessionStorage.getItem('ra.session')).toBeNull();
    expect(localStorage.getItem('ra.session')).toBeNull();
    expect(sessionStorage.getItem('ra.hold.reservation-1')).toBeNull();
    expect(sessionStorage.getItem('ra.trip.trip-1')).toBeNull();
    expect(sessionStorage.getItem('ra.trip.trip-2')).toBeNull();
  });

  it('emits session expiration exactly when expiresAtUtc is reached and clears its timer on unmount', () => {
    jest.useFakeTimers();
    const expiresAtUtc = new Date(Date.now() + 1_000).toISOString();
    const expired = jest.fn();
    window.addEventListener(SESSION_EXPIRED_EVENT, expired);
    const view = render(<AuthProvider initialSession={{ accessToken: 'token', expiresAtUtc, user: { id: 'p1', role: 'passenger' } }}><SessionProbe /></AuthProvider>);
    act(() => { jest.advanceTimersByTime(999); });
    expect(expired).not.toHaveBeenCalled();
    act(() => { jest.advanceTimersByTime(1); });
    expect(expired).toHaveBeenCalledTimes(1);
    view.unmount();
    window.removeEventListener(SESSION_EXPIRED_EVENT, expired);
    jest.useRealTimers();
  });
});
