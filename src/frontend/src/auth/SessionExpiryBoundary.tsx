import { useEffect, useRef } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { SESSION_EXPIRED_EVENT } from '@/api/authenticatedFetch';
import { useAuth } from '@/auth/AuthContext';

export function SessionExpiryBoundary() {
  const { session, signOut } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();
  const handling = useRef(false);

  useEffect(() => {
    if (session) handling.current = false;
    const expire = () => {
      if (!session || handling.current) return;
      handling.current = true;
      const from = { pathname: location.pathname, search: location.search, hash: location.hash };
      const loginPath = session.user.role === 'passenger' ? '/pasajero/login' : '/personal/login';
      signOut();
      navigate(loginPath, { replace: true, state: { from, reason: 'expired' } });
    };
    window.addEventListener(SESSION_EXPIRED_EVENT, expire);
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, expire);
  }, [location.hash, location.pathname, location.search, navigate, session, signOut]);

  return null;
}
