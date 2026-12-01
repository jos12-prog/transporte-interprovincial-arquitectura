import { authenticatedFetch, SESSION_EXPIRED_EVENT } from './authenticatedFetch';

describe('authenticatedFetch', () => {
  const originalFetch = global.fetch;
  beforeEach(() => { global.fetch = jest.fn(); });
  afterEach(() => { global.fetch = originalFetch; });

  const response = (status: number) => ({ status, ok: status >= 200 && status < 300, json: async () => ({}), blob: async () => new Blob(), text: async () => '' }) as Response;

  it('sends the bearer token and emits expiration for an authenticated 401', async () => {
    const unauthorized = response(401);
    jest.mocked(fetch).mockResolvedValue(unauthorized);
    const expired = jest.fn();
    window.addEventListener(SESSION_EXPIRED_EVENT, expired);

    expect(await authenticatedFetch('/api/protected', 'token')).toBe(unauthorized);
    expect(jest.mocked(fetch).mock.calls[0][1]?.headers).toBeInstanceOf(Headers);
    expect(new Headers(jest.mocked(fetch).mock.calls[0][1]?.headers).get('Authorization')).toBe('Bearer token');
    expect(expired).toHaveBeenCalledTimes(1);
    window.removeEventListener(SESSION_EXPIRED_EVENT, expired);
  });

  it('keeps 403 as the permission message and leaves 429 unchanged', async () => {
    jest.mocked(fetch).mockResolvedValueOnce(response(403));
    await expect(authenticatedFetch('/api/protected', 'token')).rejects.toThrow('No tienes permiso para esta acción.');
    jest.mocked(fetch).mockResolvedValueOnce(response(429));
    expect((await authenticatedFetch('/api/protected', 'token')).status).toBe(429);
  });
});
