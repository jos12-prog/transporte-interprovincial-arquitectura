export function safePassengerReturnTo(value: unknown): string | null {
  const candidate = typeof value === 'string'
    ? value
    : value && typeof value === 'object' && 'pathname' in value && typeof value.pathname === 'string'
      ? `${value.pathname}${'search' in value && typeof value.search === 'string' ? value.search : ''}${'hash' in value && typeof value.hash === 'string' ? value.hash : ''}`
      : '';
  if (!candidate.startsWith('/pasajero/') || candidate.startsWith('//') || candidate.startsWith('/pasajero/login') || candidate.startsWith('/pasajero/registro')) return null;
  return candidate;
}
