import type { TechnicalRole } from '@/api/identity';

function pathFrom(value: unknown): string {
  return typeof value === 'string'
    ? value
    : value && typeof value === 'object' && 'pathname' in value && typeof value.pathname === 'string'
      ? `${value.pathname}${'search' in value && typeof value.search === 'string' ? value.search : ''}${'hash' in value && typeof value.hash === 'string' ? value.hash : ''}`
      : '';
}

function internalUrl(candidate: string): URL | null {
  if (!candidate.startsWith('/') || candidate.startsWith('//') || candidate.includes('\\')) return null;
  try {
    const parsed = new URL(candidate, 'https://rutaandina.invalid');
    return parsed.origin === 'https://rutaandina.invalid' ? parsed : null;
  } catch { return null; }
}

export function safePassengerReturnTo(value: unknown): string | null {
  const candidate = pathFrom(value);
  const parsed = internalUrl(candidate);
  if (!parsed || !parsed.pathname.startsWith('/pasajero/') || parsed.pathname.startsWith('/pasajero/login') || parsed.pathname.startsWith('/pasajero/registro')) return null;
  return `${parsed.pathname}${parsed.search}${parsed.hash}`;
}

export function safeRoleReturnTo(value: unknown, role: TechnicalRole): string | null {
  if (role === 'passenger') return safePassengerReturnTo(value);
  const candidate = pathFrom(value);
  const parsed = internalUrl(candidate);
  const prefix = { agent: '/agente', agency_admin: '/admin-agencia', super_admin: '/superadmin' }[role];
  if (!parsed || !(parsed.pathname === prefix || parsed.pathname.startsWith(`${prefix}/`))) return null;
  return `${parsed.pathname}${parsed.search}${parsed.hash}`;
}
