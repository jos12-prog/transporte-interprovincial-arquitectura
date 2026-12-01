export const SESSION_EXPIRED_EVENT = 'ra:session-expired';

export async function authenticatedFetch(input: RequestInfo | URL, accessToken: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers);
  headers.set('Authorization', `Bearer ${accessToken}`);
  const response = await fetch(input, { ...init, headers });
  if (response.status === 401) {
    window.dispatchEvent(new Event(SESSION_EXPIRED_EVENT));
  }
  if (response.status === 403) {
    throw new Error('No tienes permiso para esta acción.');
  }
  return response;
}
