import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Outlet, Route, Routes } from 'react-router-dom';
import { useAuth } from '@/auth/AuthContext';
import { createAgencyAgent, getAgencyAgents, updateAgencyAgent } from '@/api/staff-accounts';
import { AgencyAgentsPage } from './AgencyAgentsPage';

jest.mock('@/auth/AuthContext', () => ({ useAuth: jest.fn() }));
jest.mock('@/api/staff-accounts', () => ({ getAgencyAgents: jest.fn(), createAgencyAgent: jest.fn(), updateAgencyAgent: jest.fn(), resetAgencyAgentPassword: jest.fn(), setAgencyAgentActive: jest.fn() }));

const agent = { id: 'agent-1', firstNames: 'Luis', lastNames: 'Quispe', dni: null, email: 'luis@example.test', phoneNumber: '999111222', role: 'agent', isActive: true, mustChangePassword: false, companyId: 'company-1', agencyIds: ['agency-1'] };
function renderPage() {
  (useAuth as jest.Mock).mockReturnValue({ session: { accessToken: 'token', user: { role: 'agency_admin' } } });
  return render(<MemoryRouter initialEntries={['/admin-agencia/agentes']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><Routes><Route path="/admin-agencia" element={<Outlet context={{ agencyId: 'agency-1', agencyName: 'Terminal Huamanga' }} />}><Route path="agentes" element={<AgencyAgentsPage />} /></Route></Routes></MemoryRouter>);
}

describe('AgencyAgentsPage', () => {
  beforeEach(() => { jest.clearAllMocks(); (getAgencyAgents as jest.Mock).mockResolvedValue([]); });

  it('loads only agents for the active agency and shows the empty state', async () => {
    renderPage();
    expect(await screen.findByText(/No hay agentes registrados/)).toBeInTheDocument();
    expect(getAgencyAgents).toHaveBeenCalledWith('token', 'agency-1');
    expect(screen.getByRole('heading', { name: 'Agentes de ventanilla' })).toBeInTheDocument();
  });

  it('creates a new agent in the active agency and reveals a temporary password once', async () => {
    (createAgencyAgent as jest.Mock).mockResolvedValue({ user: agent, temporaryPassword: 'TmpPass123456' });
    renderPage();
    await screen.findByText(/No hay agentes registrados/);
    fireEvent.click(screen.getByRole('button', { name: 'Nuevo agente' }));
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Luis' } });
    fireEvent.change(screen.getByLabelText('Apellidos'), { target: { value: 'Quispe' } });
    fireEvent.change(screen.getByLabelText('Correo corporativo'), { target: { value: 'luis@example.test' } });
    fireEvent.change(screen.getByLabelText('Celular'), { target: { value: '999111222' } });
    fireEvent.click(screen.getByRole('button', { name: 'Crear agente' }));
    expect(await screen.findByRole('dialog', { name: 'Contraseña temporal' })).toBeInTheDocument();
    expect(createAgencyAgent).toHaveBeenCalledWith('token', 'agency-1', expect.objectContaining({ email: 'luis@example.test' }));
  });

  it('edits an existing agent without changing the agency scope', async () => {
    (getAgencyAgents as jest.Mock).mockResolvedValue([agent]);
    (updateAgencyAgent as jest.Mock).mockResolvedValue(agent);
    renderPage();
    fireEvent.click(await screen.findByRole('button', { name: 'Editar agente Luis Quispe' }));
    fireEvent.change(screen.getByLabelText('Nombres'), { target: { value: 'Luis Alberto' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar cambios' }));
    await waitFor(() => expect(updateAgencyAgent).toHaveBeenCalledWith('token', 'agency-1', 'agent-1', expect.objectContaining({ firstNames: 'Luis Alberto' })));
  });
});
