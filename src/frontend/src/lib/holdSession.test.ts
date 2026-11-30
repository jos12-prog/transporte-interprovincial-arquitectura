import { clearHoldSession, getHoldSession, saveHoldSession } from '@/lib/holdSession';

describe('checkout hold session', () => {
  beforeEach(() => { sessionStorage.clear(); localStorage.clear(); });

  it('keeps the release token in session storage only', () => {
    saveHoldSession('reservation-1', 'opaque-token');
    expect(getHoldSession('reservation-1')).toBe('opaque-token');
    expect(localStorage.length).toBe(0);
    clearHoldSession('reservation-1');
    expect(getHoldSession('reservation-1')).toBe('');
  });

  it('clears all active hold tokens on logout', () => {
    saveHoldSession('reservation-1', 'one');
    saveHoldSession('reservation-2', 'two');
    clearHoldSession();
    expect(getHoldSession('reservation-1')).toBe('');
    expect(getHoldSession('reservation-2')).toBe('');
  });
});
