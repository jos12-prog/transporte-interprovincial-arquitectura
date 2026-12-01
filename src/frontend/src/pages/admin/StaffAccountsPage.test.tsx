import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { createAgencyAdministrator, getAdministrativeStaff, updateAgencyAdministrator } from '@/api/staff-accounts';
import { getPlatformAgencies, getPlatformCompanies } from '@/api/platform-admin';
import { useAuth } from '@/auth/AuthContext';
import { RequireRole } from '@/auth/RequireRole';
import { StaffShell } from '@/layouts/StaffShell';
import type { AuthSession } from '@/api/identity';
import { StaffAccountsPage } from './StaffAccountsPage';

jest.mock('@/api/staff-accounts', () => ({ getAdministrativeStaff: jest.fn(), createAgencyAdministrator: jest.fn(), updateAgencyAdministrator: jest.fn(), setAgencyAdministratorActive: jest.fn(), resetAgencyAdministratorPassword: jest.fn() }));
jest.mock('@/api/platform-admin', () => ({ getPlatformAgencies: jest.fn(), getPlatformCompanies: jest.fn() }));
jest.mock('@/auth/AuthContext', () => ({ useAuth: jest.fn() }));

const session: AuthSession = {
  accessToken: 'admin-token', expiresAtUtc: '2099-01-01T00:00:00Z',
  user: { id: 'admin', role: 'super_admin', fullName: 'Super Admin' },
};
const company = { companyId: 'company-1', name: 'Andes Express', taxId: null, contactName: null, contactPhone: null, isActive: true };
const agency = { agencyId: 'agency-1', companyId: 'company-1', name: 'Terminal Huamanga', city: 'Ayacucho', address: null, phone: null, isActive: true };
const admin = { id: 'admin-1', firstNames: 'Ana', lastNames: 'Pérez', dni: null, email: 'ana@example.test', phoneNumber: '999111222', role: 'agency_admin', isActive: true, mustChangePassword: false, companyId: 'company-1', agencyIds: ['agency-1'] };

function renderPage(role: AuthSession['user']['role'] = 'super_admin') {
  (useAuth as jest.Mock).mockReturnValue({ session: { ...session, user: { ...session.user, role } }, signOut: jest.fn() });
  return render(<MemoryRouter initialEntries={['/superadmin/usuarios']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><Routes>
    <Route element={<RequireRole allowed={['super_admin']} />}><Route element={<StaffShell role="Superadministrador" />} path="/superadmin"><Route element={<StaffAccountsPage />} path="usuarios" /></Route></Route>
    <Route element={<h1>Panel de agente</h1>} path="/agente" />
    <Route element={<h1>Login personal</h1>} path="/personal/login" />
  </Routes></MemoryRouter>);
}

describe('StaffAccountsPage', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    (getAdministrativeStaff as jest.Mock).mockResolvedValue([]);
    (getPlatformCompanies as jest.Mock).mockResolvedValue([]);
    (getPlatformAgencies as jest.Mock).mockResolvedValue([]);
  });

  it('adds a protected superadmin route and loads company and agency catalogs', async () => {
    renderPage();

    expect(await screen.findByRole('heading', { name: 'Usuarios administrativos' })).toBeInTheDocument();
    expect(await screen.findByText('No hay administradores de agencia registrados.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Usuarios administrativos' })).toHaveAttribute('aria-current', 'page');
    expect(getAdministrativeStaff).toHaveBeenCalledWith('admin-token');
    expect(getPlatformCompanies).toHaveBeenCalledWith('admin-token');
  });

  it('redirects a role without superadmin access to its own home', async () => {
    renderPage('agent');

    expect(await screen.findByRole('heading', { name: 'Panel de agente' })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: 'Usuarios administrativos' })).not.toBeInTheDocument();
  });

  it('creates an administrator with selected company/agencies and handles the temporary password once', async () => {
    (getPlatformCompanies as jest.Mock).mockResolvedValue([company]);
    (getPlatformAgencies as jest.Mock).mockResolvedValue([agency]);
    (createAgencyAdministrator as jest.Mock).mockResolvedValue({ user: admin, temporaryPassword: 'Abc123!xyZ89' });
    renderPage();
    await screen.findByText('No hay administradores de agencia registrados.');
    fireEvent.click(await screen.findByRole('button', { name: 'Nuevo administrador' }));
    await screen.findByRole('checkbox', { name: /Terminal Huamanga/ });
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Ana' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Pérez' } });
    fireEvent.change(screen.getByLabelText('Correo'), { target: { value: 'ana@example.test' } });
    fireEvent.change(screen.getByLabelText('Celular'), { target: { value: '999111222' } });
    fireEvent.click(screen.getByRole('checkbox', { name: /Terminal Huamanga/ }));
    fireEvent.click(screen.getByRole('button', { name: 'Crear cuenta' }));
    expect(await screen.findByRole('dialog', { name: 'Contraseña temporal' })).toBeInTheDocument();
    expect(createAgencyAdministrator).toHaveBeenCalledWith('admin-token', 'company-1', ['agency-1'], expect.objectContaining({ firstNames: 'Ana', email: 'ana@example.test' }), false);
    fireEvent.click(screen.getByRole('button', { name: 'Ya la copié' }));
    expect(screen.queryByText('Abc123!xyZ89')).not.toBeInTheDocument();
  });

  it('edits administrator details and agency assignments from the drawer', async () => {
    (getAdministrativeStaff as jest.Mock).mockResolvedValue([admin]);
    (getPlatformCompanies as jest.Mock).mockResolvedValue([company]);
    (getPlatformAgencies as jest.Mock).mockResolvedValue([agency]);
    (updateAgencyAdministrator as jest.Mock).mockResolvedValue(admin);
    renderPage();
    fireEvent.click(await screen.findByRole('button', { name: 'Editar administrador Ana Pérez' }));
    expect(screen.getByLabelText('Nombres')).toHaveValue('Ana');
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Ana María' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar cambios' }));
    await waitFor(() => expect(updateAgencyAdministrator).toHaveBeenCalledWith('admin-token', 'admin-1', ['agency-1'], expect.objectContaining({ firstNames: 'Ana María' })));
  });
});
