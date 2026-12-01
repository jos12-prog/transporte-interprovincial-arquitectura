import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { AuthProvider, useAuth } from '@/auth/AuthContext';
import { SessionExpiryBoundary } from '@/auth/SessionExpiryBoundary';
import { SESSION_EXPIRED_EVENT } from '@/api/authenticatedFetch';

function CurrentLocation() {
  const location = useLocation();
  const { session } = useAuth();
  return <><output aria-label="Ruta actual">{location.pathname}</output><output aria-label="Estado de retorno">{JSON.stringify(location.state)}</output><output aria-label="Estado de sesión">{session ? 'activa' : 'cerrada'}</output><button onClick={() => window.dispatchEvent(new Event(SESSION_EXPIRED_EVENT))}>Expirar sesión</button></>;
}

describe('SessionExpiryBoundary', () => {
  it('signs out and sends staff to the personal login with the full protected location', () => {
    render(<MemoryRouter initialEntries={[{ pathname: '/agente/venta/trip-1', search: '?fecha=2026-12-01', hash: '#pago' }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'token', expiresAtUtc: '2099-12-01T00:00:00Z', user: { id: 'a1', role: 'agent' } }}><SessionExpiryBoundary /><Routes><Route path="/agente/venta/:tripId" element={<CurrentLocation />} /><Route path="/personal/login" element={<CurrentLocation />} /></Routes></AuthProvider></MemoryRouter>);
    fireEvent.click(screen.getByRole('button', { name: 'Expirar sesión' }));
    expect(screen.getByLabelText('Ruta actual')).toHaveTextContent('/personal/login');
    expect(screen.getByLabelText('Estado de sesión')).toHaveTextContent('cerrada');
    expect(screen.getByLabelText('Estado de retorno')).toHaveTextContent('"reason":"expired"');
    expect(screen.getByLabelText('Estado de retorno')).toHaveTextContent('"pathname":"/agente/venta/trip-1"');
    expect(screen.getByLabelText('Estado de retorno')).toHaveTextContent('"search":"?fecha=2026-12-01"');
    expect(screen.getByLabelText('Estado de retorno')).toHaveTextContent('"hash":"#pago"');
  });
});
