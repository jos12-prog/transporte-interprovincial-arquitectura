import { sessionNeedsPasswordChange, type AuthSession } from './identity';

function token(claims: Record<string, unknown>) { return `header.${btoa(JSON.stringify(claims)).replace(/=/g, '')}.signature`; }

describe('sessionNeedsPasswordChange', () => {
  it('recognizes pwd_change in the JWT from the first login', () => {
    const session = { accessToken: token({ pwd_change: 1 }), expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'staff', role: 'agent' } } as AuthSession;
    expect(sessionNeedsPasswordChange(session)).toBe(true);
  });
  it('uses an explicit user flag and otherwise treats an ordinary token as not pending', () => {
    const pending = { accessToken: token({}), expiresAtUtc: '2099-01-01T00:00:00Z', user: { id: 'staff', role: 'agent', mustChangePassword: true } } as AuthSession;
    const normal = { ...pending, user: { ...pending.user, mustChangePassword: false } };
    expect(sessionNeedsPasswordChange(pending)).toBe(true);
    expect(sessionNeedsPasswordChange(normal)).toBe(false);
  });
});
