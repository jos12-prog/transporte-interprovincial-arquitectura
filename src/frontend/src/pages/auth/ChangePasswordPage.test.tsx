import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { AuthProvider } from '@/auth/AuthContext';
import { changePassword } from '@/api/identity';
import { ChangePasswordPage } from './ChangePasswordPage';

jest.mock('@/api/identity', () => ({ ...jest.requireActual('@/api/identity'), changePassword: jest.fn() }));

describe('ChangePasswordPage', () => {
  beforeEach(() => jest.clearAllMocks());
  it('validates confirmation, updates the session and returns to the role home', async () => {
    const updated = { accessToken: 'fresh-token', expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'admin', role: 'agency_admin' as const } };
    jest.mocked(changePassword).mockResolvedValue(updated);
    render(<MemoryRouter initialEntries={['/personal/cambiar-contrasena']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'old-token', expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'admin', role: 'agency_admin' } }}><Routes><Route path="/personal/cambiar-contrasena" element={<ChangePasswordPage />} /><Route path="/admin-agencia" element={<h1>Panel de agencia</h1>} /></Routes></AuthProvider></MemoryRouter>);
    fireEvent.change(screen.getByLabelText('Contraseña actual'), { target: { value: 'old-password' } });
    fireEvent.change(screen.getByLabelText('Nueva contraseña'), { target: { value: 'new-password' } });
    fireEvent.change(screen.getByLabelText('Confirma la contraseña nueva'), { target: { value: 'new-password' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar contraseña' }));
    await waitFor(() => expect(changePassword).toHaveBeenCalledWith('old-token', 'old-password', 'new-password'));
    expect(await screen.findByRole('heading', { name: 'Panel de agencia' })).toBeInTheDocument();
  });

  it('does not call the API when confirmation differs', async () => {
    render(<MemoryRouter initialEntries={['/personal/cambiar-contrasena']} future={{ v7_startTransition: true, v7_relativeSplatPath: true }}><AuthProvider initialSession={{ accessToken: 'token', expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'admin', role: 'agency_admin' } }}><Routes><Route path="/personal/cambiar-contrasena" element={<ChangePasswordPage />} /></Routes></AuthProvider></MemoryRouter>);
    fireEvent.change(screen.getByLabelText('Contraseña actual'), { target: { value: 'old-password' } });
    fireEvent.change(screen.getByLabelText('Nueva contraseña'), { target: { value: 'new-password' } });
    fireEvent.change(screen.getByLabelText('Confirma la contraseña nueva'), { target: { value: 'different-password' } });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar contraseña' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('La confirmación no coincide.');
    expect(changePassword).not.toHaveBeenCalled();
  });
});
