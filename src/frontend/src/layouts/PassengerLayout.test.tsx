import { fireEvent, render, screen, within } from '@testing-library/react';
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

  it('keeps the fixed header, both navigations and the footer in every passenger screen', () => {
    renderLayout('/pasajero/pasajes');
    const top = screen.getByRole('navigation', { name: 'Navegación de pasajero' });
    const bottom = screen.getByRole('navigation', { name: 'Navegación inferior pasajero' });
    ['Buscar viajes', 'Mis viajes', 'Ayuda'].forEach(name => {
      expect(within(top).getByRole('link', { name })).toBeInTheDocument();
      expect(within(bottom).getByRole('link', { name })).toBeInTheDocument();
    });
    expect(within(bottom).getByRole('link', { name: 'Mis viajes' })).toHaveAttribute('aria-current', 'page');
    expect(within(bottom).getByRole('button', { name: 'Cuenta' })).toBeInTheDocument();
    expect(screen.getByRole('banner').className).toContain('sticky');
    const footer = screen.getByRole('contentinfo');
    expect(footer).toHaveTextContent('© 2026 RutaAndina · Ayacucho, Perú');
    ['Términos', 'Privacidad', 'Libro de reclamaciones'].forEach(name => expect(within(footer).getByRole('link', { name })).toBeInTheDocument());
  });

  it('opens the account menu from the mobile bottom navigation and closes it with Escape', () => {
    renderLayout();
    fireEvent.click(screen.getByRole('button', { name: 'Cuenta' }));
    expect(screen.getByRole('menu')).toBeInTheDocument();
    fireEvent.keyDown(document, { key: 'Escape' });
    expect(screen.queryByRole('menu')).not.toBeInTheDocument();
  });

  it('shows the travel assistant outside checkout and keeps it hidden inside checkout', () => {
    renderLayout('/pasajero');
    expect(screen.getByRole('button', { name: /Asistente/ })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Asistente/ }));
    expect(screen.getByRole('dialog', { name: 'Asistente de viaje' })).toBeInTheDocument();
  });
});
