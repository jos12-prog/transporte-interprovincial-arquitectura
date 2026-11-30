import { fireEvent, render, screen } from '@testing-library/react';
import { AuthProvider, useAuth } from '@/auth/AuthContext';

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
    fireEvent.click(screen.getByRole('button', { name: 'salir' }));
    expect(sessionStorage.getItem('ra.session')).toBeNull();
    expect(localStorage.getItem('ra.session')).toBeNull();
    expect(sessionStorage.getItem('ra.hold.reservation-1')).toBeNull();
  });
});
