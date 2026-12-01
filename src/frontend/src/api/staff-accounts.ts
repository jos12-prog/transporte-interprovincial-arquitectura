import { authenticatedFetch } from '@/api/authenticatedFetch';

export interface StaffAccountSummary {
  id: string;
  firstNames: string;
  lastNames: string;
  dni: string | null;
  email: string;
  phoneNumber: string;
  role: 'agency_admin' | 'agent';
  isActive: boolean;
  mustChangePassword: boolean;
  companyId: string;
  agencyIds: string[];
}

export async function getAdministrativeStaff(accessToken: string): Promise<StaffAccountSummary[]> {
  const response = await authenticatedFetch('/api/v1/admin/staff-users', accessToken, { headers: { Accept: 'application/json' } });
  const payload = await response.json().catch(() => ({})) as { title?: string; detail?: string };
  if (!response.ok) throw new Error(payload.detail ?? payload.title ?? 'No se pudieron cargar las cuentas administrativas.');
  return payload as StaffAccountSummary[];
}

export interface StaffAccountDetailsInput {
  firstNames: string;
  lastNames: string;
  dni: string | null;
  email: string;
  phoneNumber: string;
}

export interface StaffAccountResult { user: StaffAccountSummary; temporaryPassword: string | null }

async function send<T>(path: string, token: string, method: string, body?: unknown): Promise<T> {
  const response = await authenticatedFetch(path, token, { method, headers: { Accept: 'application/json', ...(body ? { 'Content-Type': 'application/json' } : {}) }, ...(body ? { body: JSON.stringify(body) } : {}) });
  const payload = await response.json().catch(() => ({})) as { title?: string; detail?: string };
  if (!response.ok) throw new Error(payload.detail ?? payload.title ?? 'No se pudo completar la operación.');
  return payload as T;
}

export const createAgencyAdministrator = (token: string, companyId: string, agencyIds: string[], details: StaffAccountDetailsInput, allowNoAgencies = false) =>
  send<StaffAccountResult>('/api/v1/admin/staff-users', token, 'POST', { details, companyId, agencyIds, allowNoAgencies });
export const updateAgencyAdministrator = (token: string, id: string, agencyIds: string[], details: StaffAccountDetailsInput) =>
  send<StaffAccountSummary>(`/api/v1/admin/staff-users/${id}`, token, 'PUT', { details, agencyIds });
export const setAgencyAdministratorActive = (token: string, id: string, isActive: boolean) =>
  send<StaffAccountSummary>(`/api/v1/admin/staff-users/${id}/active`, token, 'PATCH', { isActive });
export const resetAgencyAdministratorPassword = (token: string, id: string) =>
  send<StaffAccountResult>(`/api/v1/admin/staff-users/${id}/reset-password`, token, 'POST');

export const getAgencyAgents = (token: string, agencyId: string) => send<StaffAccountSummary[]>(`/api/v1/admin/agencies/${agencyId}/agents`, token, 'GET');
export const createAgencyAgent = (token: string, agencyId: string, details: StaffAccountDetailsInput) => send<StaffAccountResult>(`/api/v1/admin/agencies/${agencyId}/agents`, token, 'POST', details);
export const updateAgencyAgent = (token: string, agencyId: string, id: string, details: StaffAccountDetailsInput) => send<StaffAccountSummary>(`/api/v1/admin/agencies/${agencyId}/agents/${id}`, token, 'PUT', details);
export const setAgencyAgentActive = (token: string, agencyId: string, id: string, isActive: boolean) => send<StaffAccountSummary>(`/api/v1/admin/agencies/${agencyId}/agents/${id}/active`, token, 'PATCH', { isActive });
export const resetAgencyAgentPassword = (token: string, agencyId: string, id: string) => send<StaffAccountResult>(`/api/v1/admin/agencies/${agencyId}/agents/${id}/reset-password`, token, 'POST');
