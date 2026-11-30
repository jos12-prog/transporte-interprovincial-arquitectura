import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { PassengerLayout } from '@/layouts/PassengerLayout';
import { PassengerHelpPage } from '@/pages/PassengerHelpPage';

function renderLayout(initialEntry = '/pasajero/pasajes') {
  return render(<MemoryRouter initialEntries={[initialEntry]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'token', expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'p1', role: 'passenger', fullName: 'Ana Quispe', email: 'ana@example.test' } }}><Routes><Route path="/pasajero" element={<PassengerLayout />}><Route index element={<h1>Buscar viajes</h1>} /><Route path="pasajes" element={<h1>Mis viajes</h1>} /></Route><Route path="/ayuda" element={<PassengerLayout />}><Route index element={<PassengerHelpPage />} /></Route><Route path="/pasajero/login" element={<h1>Iniciar sesión</h1>} /></Routes></AuthProvider></MemoryRouter>);
}

describe('PassengerLayout navigation and account menu', () => {
  beforeEach(() => { sessionStorage.clear(); localStorage.clear(); });

  it('marks passenger trip navigation active and shows account actions', () => {
    renderLayout();
    expect(screen.getByRole('heading', { name: 'Mis viajes' })).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Mis viajes' }).some(link => link.getAttribute('aria-current') === 'page')).toBe(true);
    fireEvent.click(screen.getByRole('button', { name: /Ana Quispe/ }));
    expect(screen.getByRole('menuitem', { name: 'Mis viajes' })).toBeInTheDocument();
    expect(screen.getByRole('menuitem', { name: 'Cerrar sesión' })).toBeInTheDocument();
  });

  it('shows text navigation with the current search destination and static help FAQs', () => {
    renderLayout('/pasajero');
    expect(screen.getAllByRole('link', { name: 'Buscar viajes' }).some(link => link.getAttribute('aria-current') === 'page')).toBe(true);
    fireEvent.click(screen.getAllByRole('link', { name: 'Ayuda' })[0]);
    expect(screen.getByRole('heading', { name: '¿En qué podemos ayudarte?' })).toBeInTheDocument();
    expect(screen.getByText(/retienen por 10 minutos/i)).toBeInTheDocument();
  });

  it('clears both storage scopes and returns to passenger login on sign out', () => {
    sessionStorage.setItem('ra.session', 'session');
    localStorage.setItem('ra.session', 'persistent');
    renderLayout();
    fireEvent.click(screen.getByRole('button', { name: /Ana Quispe/ }));
    fireEvent.click(screen.getByRole('menuitem', { name: 'Cerrar sesión' }));
    expect(screen.getByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument();
    expect(sessionStorage.getItem('ra.session')).toBeNull();
    expect(localStorage.getItem('ra.session')).toBeNull();
  });
});
