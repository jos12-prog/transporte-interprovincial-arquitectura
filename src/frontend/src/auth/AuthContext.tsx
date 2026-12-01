import { createContext, useContext, useEffect, useMemo, useState, type PropsWithChildren } from 'react';
import type { AuthSession } from '@/api/identity';
import { SESSION_EXPIRED_EVENT } from '@/api/authenticatedFetch';
import { clearHoldSession } from '@/lib/holdSession';
import { clearTripContext } from '@/lib/tripContextSession';

interface AuthContextValue {
  session: AuthSession | null;
  setSession: (session: AuthSession | null, remember?: boolean) => void;
  signOut: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children, initialSession = null }: PropsWithChildren<{ initialSession?: AuthSession | null }>) {
  const [session, updateSession] = useState<AuthSession | null>(() => {
    if (initialSession) return initialSession;
    try {
      const stored = sessionStorage.getItem('ra.session') ?? localStorage.getItem('ra.session');
      if (!stored) return null;
      const parsed = JSON.parse(stored) as AuthSession;
      if (!parsed.expiresAtUtc || Date.parse(parsed.expiresAtUtc) <= Date.now()) {
        sessionStorage.removeItem('ra.session'); localStorage.removeItem('ra.session'); clearHoldSession(); clearTripContext(); return null;
      }
      return parsed;
    } catch { return null; }
  });
  const setSession = (value: AuthSession | null, remember = false) => {
    updateSession(value);
    if (!value) { clearHoldSession(); clearTripContext(); }
    try {
      sessionStorage.removeItem('ra.session'); localStorage.removeItem('ra.session');
      if (value) (remember ? localStorage : sessionStorage).setItem('ra.session', JSON.stringify(value));
    } catch { /* A browser storage policy must not prevent authentication in memory. */ }
  };
  const signOut = () => { clearHoldSession(); clearTripContext(); setSession(null); };
  useEffect(() => {
    if (!session) return undefined;
    const expiresAt = Date.parse(session.expiresAtUtc);
    if (!Number.isFinite(expiresAt)) return undefined;
    const timeout = window.setTimeout(() => window.dispatchEvent(new Event(SESSION_EXPIRED_EVENT)), Math.max(0, expiresAt - Date.now()));
    return () => window.clearTimeout(timeout);
  }, [session]);
  const value = useMemo(() => ({ session, setSession, signOut }), [session]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth must be used inside AuthProvider.');
  return context;
}
