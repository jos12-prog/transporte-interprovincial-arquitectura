import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { LoginPage } from '@/pages/auth/LoginPage';
import { RegisterPage } from '@/pages/auth/RegisterPage';
import * as identityApi from '@/api/identity';
import { safePassengerReturnTo, safeRoleReturnTo } from '@/auth/returnTo';

jest.mock('@/api/identity', () => ({
  ...jest.requireActual('@/api/identity'),
  login: jest.fn(),
  registerPassenger: jest.fn(),
}));

function renderPage(page: React.ReactNode, initialEntries: Parameters<typeof MemoryRouter>[0]['initialEntries'] = ['/']) {
  return render(<MemoryRouter initialEntries={initialEntries} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider><Routes><Route path="/" element={page} /><Route path="/pasajero" element={<h1>Inicio pasajero</h1>} /><Route path="/pasajero/login" element={<h1>Login pasajero</h1>} /><Route path="/pasajero/viajes/:tripId/asientos" element={<h1>Asientos del viaje</h1>} /></Routes></AuthProvider></MemoryRouter>);
}

describe('authentication forms', () => {
  beforeEach(() => jest.clearAllMocks());

  it('allows only internal passenger return routes', () => {
    expect(safePassengerReturnTo({ pathname: '/pasajero/viajes/trip-1/asientos', search: '?x=1' }))
      .toBe('/pasajero/viajes/trip-1/asientos?x=1');
    expect(safePassengerReturnTo('https://evil.example/path')).toBeNull();
    expect(safePassengerReturnTo('/admin-agencia/rutas')).toBeNull();
    expect(safePassengerReturnTo('//evil.example')).toBeNull();
    expect(safeRoleReturnTo({ pathname: '/agente/venta/trip-1', search: '?fecha=2026-12-01' }, 'agent')).toBe('/agente/venta/trip-1?fecha=2026-12-01');
    expect(safeRoleReturnTo('/superadmin', 'agent')).toBeNull();
    expect(safeRoleReturnTo('/agente/../superadmin', 'agent')).toBeNull();
  });

  it('submits passenger credentials and redirects by technical role', async () => {
    jest.mocked(identityApi.login).mockResolvedValue({
      accessToken: 'token', expiresAtUtc: '2026-11-25T13:00:00Z', user: { id: 'u1', role: 'passenger' },
    });
    renderPage(<LoginPage />);
    fireEvent.change(screen.getByLabelText('Correo o DNI'), { target: { value: '12345678' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'password123' } });
    fireEvent.click(screen.getByRole('button', { name: 'Iniciar sesión' }));
    await waitFor(() => expect(screen.getByRole('heading', { name: 'Inicio pasajero' })).toBeInTheDocument());
    expect(identityApi.login).toHaveBeenCalledWith('12345678', 'password123');
  });

  it('returns the passenger to a safe internal checkout route after login', async () => {
    jest.mocked(identityApi.login).mockResolvedValue({
      accessToken: 'token', expiresAtUtc: '2026-11-25T13:00:00Z', user: { id: 'u1', role: 'passenger' },
    });
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/login', state: { from: { pathname: '/pasajero/viajes/trip-1/asientos', search: '?x=1' } } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider><Routes><Route path="/pasajero/login" element={<LoginPage />} /><Route path="/pasajero/viajes/:tripId/asientos" element={<h1>Asientos del viaje</h1>} /><Route path="/pasajero" element={<h1>Inicio pasajero</h1>} /></Routes></AuthProvider></MemoryRouter>);
    fireEvent.change(screen.getByLabelText('Correo o DNI'), { target: { value: '12345678' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'password123' } });
    fireEvent.click(screen.getByRole('button', { name: 'Iniciar sesión' }));
    expect(await screen.findByRole('heading', { name: 'Asientos del viaje' })).toBeInTheDocument();
  });

  it('preserves the selected seat map through both registration and login links', async () => {
    const password = `E2e-${Date.now()}-${Math.random().toString(36).slice(2)}!`;
    jest.mocked(identityApi.registerPassenger).mockResolvedValue({ userId: 'new-passenger', user: { id: 'new-passenger', fullName: 'Ana Pérez', firstNames: 'Ana', lastNames: 'Pérez', email: 'new-passenger@example.test', role: 'passenger', documentType: 'Dni', documentNumber: '12345678', phoneNumber: '999111222' } });
    jest.mocked(identityApi.login).mockResolvedValue({ accessToken: 'token', expiresAtUtc: '2099-11-30T13:00:00Z', user: { id: 'new-passenger', role: 'passenger' } });
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/login', state: { from: { pathname: '/pasajero/viajes/trip-1/asientos', search: '?source=results' } } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider><Routes><Route path="/pasajero/login" element={<LoginPage />} /><Route path="/pasajero/registro" element={<RegisterPage />} /><Route path="/pasajero/viajes/:tripId/asientos" element={<h1>Asientos del viaje</h1>} /><Route path="/pasajero" element={<h1>Inicio pasajero</h1>} /></Routes></AuthProvider></MemoryRouter>);

    fireEvent.click(screen.getByRole('link', { name: 'Regístrate gratis' }));
    fireEvent.change(await screen.findByLabelText('Nombres'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Pérez' } });
    fireEvent.change(screen.getByLabelText('Número'), { target: { value: '12345678' } });
    fireEvent.change(screen.getByLabelText('Celular (+51)'), { target: { value: '999111222' } });
    fireEvent.change(screen.getByLabelText('Correo'), { target: { value: 'new-passenger@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: password } });
    fireEvent.click(screen.getByLabelText(/Acepto los términos/));
    fireEvent.click(screen.getByRole('button', { name: /Crear cuenta/ }));

    expect(await screen.findByRole('heading', { name: 'Inicia sesión' })).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Correo o DNI'), { target: { value: 'new-passenger@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: password } });
    fireEvent.click(screen.getByRole('button', { name: 'Iniciar sesión' }));
    expect(await screen.findByRole('heading', { name: 'Asientos del viaje' })).toBeInTheDocument();
  });

  it('preserves the passenger return route when the register page login link is used', async () => {
    const password = `test-${Date.now()}-${Math.random().toString(36).slice(2)}`;
    jest.mocked(identityApi.login).mockResolvedValue({
      accessToken: 'token', expiresAtUtc: '2099-11-30T13:00:00Z', user: { id: 'new-passenger', role: 'passenger' },
    });
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/registro', state: { returnTo: '/pasajero/viajes/trip-2/asientos?origin=Ayacucho' } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider><Routes><Route path="/pasajero/registro" element={<RegisterPage />} /><Route path="/pasajero/login" element={<LoginPage />} /><Route path="/pasajero/viajes/:tripId/asientos" element={<h1>Mapa conservado</h1>} /><Route path="/pasajero" element={<h1>Inicio pasajero</h1>} /></Routes></AuthProvider></MemoryRouter>);

    fireEvent.click(screen.getByRole('link', { name: 'Inicia sesión' }));
    fireEvent.change(await screen.findByLabelText('Correo o DNI'), { target: { value: 'passenger@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: password } });
    fireEvent.click(screen.getByRole('button', { name: 'Iniciar sesión' }));
    expect(await screen.findByRole('heading', { name: 'Mapa conservado' })).toBeInTheDocument();
  });

  it('does not carry an external return destination through registration and login', async () => {
    const password = `E2e-${Date.now()}-${Math.random().toString(36).slice(2)}!`;
    jest.mocked(identityApi.registerPassenger).mockResolvedValue({ userId: 'new-passenger', user: { id: 'new-passenger', fullName: 'Ana Pérez', firstNames: 'Ana', lastNames: 'Pérez', email: 'external-test@example.test', role: 'passenger', documentType: 'Dni', documentNumber: '12345679', phoneNumber: '999111223' } });
    jest.mocked(identityApi.login).mockResolvedValue({ accessToken: 'token', expiresAtUtc: '2099-11-30T13:00:00Z', user: { id: 'new-passenger', role: 'passenger' } });
    render(<MemoryRouter initialEntries={[{ pathname: '/pasajero/login', state: { from: 'https://evil.example/steal' } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider><Routes><Route path="/pasajero/login" element={<LoginPage />} /><Route path="/pasajero/registro" element={<RegisterPage />} /><Route path="/pasajero" element={<h1>Inicio pasajero</h1>} /><Route path="/pasajero/viajes/:tripId/asientos" element={<h1>Asientos del viaje</h1>} /></Routes></AuthProvider></MemoryRouter>);

    fireEvent.click(screen.getByRole('link', { name: 'Regístrate gratis' }));
    fireEvent.change(await screen.findByLabelText('Nombres'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Pérez' } });
    fireEvent.change(screen.getByLabelText('Número'), { target: { value: '12345679' } });
    fireEvent.change(screen.getByLabelText('Celular (+51)'), { target: { value: '999111223' } });
    fireEvent.change(screen.getByLabelText('Correo'), { target: { value: 'external-test@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: password } });
    fireEvent.click(screen.getByLabelText(/Acepto los términos/));
    fireEvent.click(screen.getByRole('button', { name: /Crear cuenta/ }));

    expect(await screen.findByRole('heading', { name: 'Inicia sesión' })).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Correo o DNI'), { target: { value: 'external-test@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: password } });
    fireEvent.click(screen.getByRole('button', { name: 'Iniciar sesión' }));
    expect(await screen.findByRole('heading', { name: 'Inicio pasajero' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Asientos del viaje' })).not.toBeInTheDocument();
  });

  it('shows the expired-session notice and returns staff only to their own role area', async () => {
    jest.mocked(identityApi.login).mockResolvedValue({
      accessToken: 'token', expiresAtUtc: '2099-11-30T13:00:00Z', user: { id: 'agent-1', role: 'agent' },
    });
    render(<MemoryRouter initialEntries={[{ pathname: '/personal/login', state: { reason: 'expired', from: { pathname: '/agente/venta/trip-1', search: '?fecha=2026-12-01' } } }]} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider><Routes><Route path="/personal/login" element={<LoginPage staff />} /><Route path="/agente/venta/:tripId" element={<h1>Venta recuperada</h1>} /><Route path="/agente" element={<h1>Panel de agencia</h1>} /></Routes></AuthProvider></MemoryRouter>);
    expect(screen.getByRole('status')).toHaveTextContent('Tu sesión expiró. Vuelve a iniciar sesión.');
    fireEvent.change(screen.getByLabelText('Correo corporativo'), { target: { value: 'agent@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'password123' } });
    fireEvent.click(screen.getByRole('button', { name: 'Entrar al portal' }));
    expect(await screen.findByRole('heading', { name: 'Venta recuperada' })).toBeInTheDocument();
  });

  it('sends a staff account with pwd_change to the mandatory password route', async () => {
    const claims = btoa(JSON.stringify({ pwd_change: 1 })).replace(/=/g, '');
    jest.mocked(identityApi.login).mockResolvedValue({ accessToken: `header.${claims}.signature`, expiresAtUtc: '2099-11-30T13:00:00Z', user: { id: 'admin-1', role: 'agency_admin' } });
    render(<MemoryRouter initialEntries={['/personal/login']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider><Routes><Route path="/personal/login" element={<LoginPage staff />} /><Route path="/personal/cambiar-contrasena" element={<h1>Cambiar contraseña obligatoriamente</h1>} /><Route path="/admin-agencia" element={<h1>Panel de agencia</h1>} /></Routes></AuthProvider></MemoryRouter>);
    fireEvent.change(screen.getByLabelText('Correo corporativo'), { target: { value: 'admin@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'temporary123' } });
    fireEvent.click(screen.getByRole('button', { name: 'Entrar al portal' }));
    expect(await screen.findByRole('heading', { name: 'Cambiar contraseña obligatoriamente' })).toBeInTheDocument();
  });

  it('shows API errors accessibly', async () => {
    jest.mocked(identityApi.login).mockRejectedValue(new Error('Credenciales incorrectas.'));
    renderPage(<LoginPage staff />);
    fireEvent.change(screen.getByLabelText('Correo corporativo'), { target: { value: 'agent@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'password123' } });
    fireEvent.click(screen.getByRole('button', { name: 'Entrar al portal' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Credenciales incorrectas.');
  });

  it('links passenger login to the agency staff login', () => {
    renderPage(<LoginPage />);
    expect(screen.getByRole('link', { name: 'Portal de agencias' })).toHaveAttribute('href', '/personal/login');
  });

  it('matches the passenger login layout and keeps its password controls accessible', () => {
    renderPage(<LoginPage />);
    expect(screen.getByRole('heading', { name: 'Inicia sesión' })).toBeInTheDocument();
    expect(screen.getByText('Reserva tu asiento y revisa tus pasajes en un solo lugar.')).toBeInTheDocument();
    expect(screen.getByLabelText('Correo o DNI')).toHaveAttribute('placeholder', 'nombre@correo.com');
    expect(screen.getByLabelText('Contraseña')).toHaveAttribute('placeholder', 'Mínimo 8 caracteres');
    expect(screen.getByRole('link', { name: '¿La olvidaste?' })).toHaveClass('text-accent-500');
    expect(screen.getByRole('checkbox', { name: /Mantener la sesión iniciada/ })).toHaveClass('accent-accent-500');
    expect(screen.getByRole('button', { name: 'Mostrar contraseña' })).toHaveAttribute('aria-pressed', 'false');
    fireEvent.click(screen.getByRole('button', { name: 'Mostrar contraseña' }));
    expect(screen.getByLabelText('Contraseña')).toHaveAttribute('type', 'text');
    expect(screen.queryByText('Volver a buscar viajes')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Google/i })).not.toBeInTheDocument();
    expect(screen.getByText('Carretera interprovincial · Ayacucho')).toBeInTheDocument();
  });

  it('updates registration placeholders and keeps the development flow free of Google', () => {
    renderPage(<RegisterPage />);
    expect(screen.getByRole('heading', { name: 'Crea tu cuenta' })).toBeInTheDocument();
    expect(screen.getByText('Con tu cuenta reservas en minutos y tienes tus pasajes siempre a la mano.')).toBeInTheDocument();
    expect(screen.getByLabelText('Nombres')).toHaveAttribute('placeholder', 'Ana Lucía');
    expect(screen.getByLabelText('Apellidos')).toHaveAttribute('placeholder', 'Quispe Palomino');
    expect(screen.getByLabelText('Número')).toHaveAttribute('placeholder', '8 dígitos');
    fireEvent.change(screen.getByLabelText('Documento'), { target: { value: 'Ce' } });
    expect(screen.getByLabelText('Número')).toHaveAttribute('placeholder', '9 caracteres');
    fireEvent.change(screen.getByLabelText('Documento'), { target: { value: 'Passport' } });
    expect(screen.getByLabelText('Número')).toHaveAttribute('placeholder', 'Hasta 12 caracteres');
    expect(screen.getByText('Usa al menos 8 caracteres.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'términos' })).toHaveClass('text-accent-500');
    expect(screen.getByRole('link', { name: 'política de privacidad' })).toHaveClass('text-accent-500');
    expect(screen.getByRole('link', { name: 'Inicia sesión' })).toHaveAttribute('href', '/pasajero/login');
    expect(screen.queryByRole('button', { name: /Google/i })).not.toBeInTheDocument();
    expect(screen.getByText('Enviarme el pasaje y recordatorios por WhatsApp (opcional).')).toBeInTheDocument();
  });

  it('registers the supplied passenger fields and redirects to login', async () => {
    jest.mocked(identityApi.registerPassenger).mockResolvedValue({ userId: 'user-1', user: { id: 'user-1', fullName: 'Ana Pérez', firstNames: 'Ana', lastNames: 'Pérez', email: 'ana@example.test', role: 'passenger', documentType: 'Dni', documentNumber: '12345678', phoneNumber: '999111222' } });
    renderPage(<RegisterPage />);
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Pérez' } });
    fireEvent.change(screen.getByLabelText('Número'), { target: { value: '12345678' } });
    fireEvent.change(screen.getByLabelText('Celular (+51)'), { target: { value: '999111222' } });
    fireEvent.change(screen.getByLabelText('Correo'), { target: { value: 'ana@example.test' } });
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'password123' } });
    fireEvent.click(screen.getByLabelText(/Acepto los términos/));
    fireEvent.click(screen.getByRole('button', { name: /Crear cuenta/ }));
    await waitFor(() => expect(screen.getByRole('heading', { name: 'Login pasajero' })).toBeInTheDocument());
    expect(identityApi.registerPassenger).toHaveBeenCalledWith({
      firstNames: 'Ana', lastNames: 'Pérez', documentType: 'Dni', documentNumber: '12345678', phoneNumber: '999111222', email: 'ana@example.test', password: 'password123', termsAccepted: true, whatsappConsent: false,
    });
  });

  it('requires terms and exposes the password control and strength feedback', () => {
    renderPage(<RegisterPage />);
    expect(screen.getByLabelText(/Acepto los términos/)).toBeRequired();
    expect(screen.getByRole('button', { name: 'Mostrar contraseña' })).toHaveAttribute('aria-pressed', 'false');
    fireEvent.click(screen.getByRole('button', { name: 'Mostrar contraseña' }));
    expect(screen.getByRole('textbox', { name: 'Contraseña' })).toHaveAttribute('type', 'text');
    fireEvent.change(screen.getByLabelText('Contraseña'), { target: { value: 'Weakpass1!' } });
    expect(screen.getByText('Contraseña fuerte. Puedes continuar.')).toBeInTheDocument();
    expect(screen.getByLabelText('Documento')).toHaveValue('Dni');
    expect(screen.getByLabelText('Celular (+51)')).toHaveAttribute('pattern', '9[0-9]{8}');
  });
});
