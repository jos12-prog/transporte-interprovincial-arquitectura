import { authenticatedFetch } from '@/api/authenticatedFetch';

export type TechnicalRole = 'passenger' | 'agent' | 'agency_admin' | 'super_admin';

export interface AuthUser {
  id: string;
  role: TechnicalRole;
  fullName?: string;
  email?: string;
  firstNames?: string;
  lastNames?: string;
  documentType?: 'Dni' | 'Ce' | 'Passport' | null;
  documentNumber?: string | null;
  phoneNumber?: string;
  mustChangePassword?: boolean;
}

export interface AuthSession {
  accessToken: string;
  expiresAtUtc: string;
  user: AuthUser;
}

const baseUrl = '';

async function request<T>(path: string, body: unknown): Promise<T> {
  const response = await fetch(`${baseUrl}/api/v1${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  const payload = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(payload.detail ?? payload.title ?? 'No se pudo completar la solicitud.');
  return payload as T;
}

export function login(identifier: string, password: string): Promise<AuthSession> {
  return request('/auth/login', { identifier, password });
}

export function sessionNeedsPasswordChange(session: AuthSession): boolean {
  if (session.user.mustChangePassword !== undefined) return session.user.mustChangePassword;
  try {
    const payload = session.accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const claims = JSON.parse(atob(payload.padEnd(Math.ceil(payload.length / 4) * 4, '='))) as Record<string, unknown>;
    return claims.pwd_change === 1 || claims.pwd_change === '1' || claims.pwd_change === true;
  } catch { return false; }
}

export async function changePassword(accessToken: string, currentPassword: string, newPassword: string): Promise<AuthSession> {
  const response = await fetch(`${baseUrl}/api/v1/auth/change-password`, { method: 'POST', headers: { Authorization: `Bearer ${accessToken}`, 'Content-Type': 'application/json' }, body: JSON.stringify({ currentPassword, newPassword }) });
  const payload = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(payload.detail ?? payload.title ?? 'No se pudo cambiar la contraseña.');
  return payload as AuthSession;
}

export function registerPassenger(input: {
  firstNames: string;
  lastNames: string;
  documentType: 'Dni' | 'Ce' | 'Passport';
  documentNumber: string;
  email: string;
  phoneNumber: string;
  password: string;
  termsAccepted: boolean;
  whatsappConsent: boolean;
}): Promise<{ userId: string; user: { id: string; fullName: string; firstNames: string; lastNames: string; email: string; role: TechnicalRole; documentType: 'Dni' | 'Ce' | 'Passport' | null; documentNumber: string | null; phoneNumber: string } }> {
  return request('/auth/register', input);
}

export interface StaffAgencySummary { agencyId: string; agencyName: string; companyName: string; city: string }

export async function getStaffAgencies(accessToken: string): Promise<StaffAgencySummary[]> {
  const response = await authenticatedFetch(`${baseUrl}/api/v1/staff/agencies`, accessToken);
  if (!response.ok) throw new Error('No se pudieron cargar las agencias.');
  return response.json();
}

export function roleLabel(role: TechnicalRole): string {
  return {
    passenger: 'Pasajero',
    agent: 'Agente/Vendedor',
    agency_admin: 'Administrador de Agencia',
    super_admin: 'Superadministrador',
  }[role];
}

export function roleHome(role: TechnicalRole): string {
  return {
    passenger: '/pasajero',
    agent: '/agente',
    agency_admin: '/admin-agencia',
    super_admin: '/superadmin',
  }[role];
}

