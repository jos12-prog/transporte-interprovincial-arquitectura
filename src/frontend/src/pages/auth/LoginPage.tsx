import { useState, type FormEvent } from 'react';
import { ArrowRight, Eye, EyeOff, LockKeyhole, UserRound } from 'lucide-react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { AuthCard } from '@/components/auth/AuthCard';
import { AuthField } from '@/components/auth/AuthField';
import { PasswordInput } from '@/components/auth/PasswordInput';
import { AuthLayout } from '@/components/auth/AuthLayout';
import { SubmitButton, type SubmitState } from '@/components/auth/SubmitButton';
import { login, roleHome, sessionNeedsPasswordChange } from '@/api/identity';
import { useAuth } from '@/auth/AuthContext';
import { safePassengerReturnTo, safeRoleReturnTo } from '@/auth/returnTo';

export function LoginPage({ staff = false }: { staff?: boolean }) {
  const [state, setState] = useState<SubmitState>('idle');
  const [error, setError] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const { setSession } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const loginState = location.state as { from?: unknown; returnTo?: unknown; reason?: string } | null;
  const requestedReturnTo = safePassengerReturnTo(loginState?.from ?? loginState?.returnTo);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (state === 'loading') return;
    setError('');
    setState('loading');
    const form = new FormData(event.currentTarget);
    try {
      const session = await login(String(form.get('identifier')), String(form.get('password')));
      setSession(session, !staff && form.get('remember') === 'on');
      setState('done');
      const destination = sessionNeedsPasswordChange(session)
        ? session.user.role === 'passenger' ? '/pasajero/cambiar-contrasena' : '/personal/cambiar-contrasena'
        : loginState?.reason === 'expired'
        ? safeRoleReturnTo(loginState.from, session.user.role) ?? roleHome(session.user.role)
        : session.user.role === 'passenger' ? requestedReturnTo ?? roleHome(session.user.role) : roleHome(session.user.role);
      navigate(destination, { replace: true, state: session.user.role === 'passenger' ? undefined : requestedReturnTo ? { notice: 'Tu cuenta pertenece al personal; te redirigimos a tu espacio de trabajo.' } : undefined });
    } catch (reason) {
      setState('idle');
      setError(reason instanceof Error ? reason.message : 'No se pudo iniciar sesión.');
    }
  }

  return (
    <AuthLayout variant={staff ? 'staff' : 'passenger-login'} eyebrow={staff ? 'Acceso del personal' : undefined}>
      <AuthCard passengerBrand={!staff} title={staff ? 'Bienvenido al portal' : 'Inicia sesión'} description={staff ? 'Ingrese con su correo corporativo.' : 'Reserva tu asiento y revisa tus pasajes en un solo lugar.'}>
        {loginState?.reason === 'expired' ? <p role="status" className="mb-4 rounded-button bg-accent-500/15 px-3 py-2 text-sm font-medium text-white">Tu sesión expiró. Vuelve a iniciar sesión.</p> : null}
        <form className="space-y-4" onSubmit={submit}>
          {staff ? <>
            <AuthField id="identifier" name="identifier" label="Correo corporativo" type="email" autoComplete="username" required />
            <PasswordInput id="password" name="password" label="Contraseña" autoComplete="current-password" required inputClassName="auth-dark-input h-12 rounded-button border border-white/20 bg-white/[.05] px-3 text-sm text-white outline-none focus:border-accent-500 focus:ring-4 focus:ring-accent-500/15" wrapperClassName="text-[13px] font-semibold text-white/90" />
          </> : <>
            <label className="block text-[13px] font-semibold text-white/90" htmlFor="identifier">Correo o DNI
              <span className="relative mt-2 block">
                <UserRound aria-hidden="true" size={18} className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-white/50" />
                <input id="identifier" name="identifier" type="text" placeholder="nombre@correo.com" autoComplete="username" autoCapitalize="off" spellCheck={false} required className="auth-dark-input h-12 w-full rounded-button border border-white/20 bg-white/[.05] pl-11 pr-4 text-sm text-white outline-none transition-colors placeholder:text-white/45 focus:border-accent-500 focus:bg-white/[.08] focus:ring-4 focus:ring-accent-500/15" />
              </span>
            </label>
            <div>
              <div className="mb-2 flex items-center justify-between text-[13px] font-semibold text-white/90">
                <label htmlFor="password">Contraseña</label>
                <Link className="font-semibold text-accent-500 hover:underline" to="#recuperar">¿La olvidaste?</Link>
              </div>
              <span className="relative block">
                <LockKeyhole aria-hidden="true" size={18} className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-white/50" />
                <input id="password" name="password" type={showPassword ? 'text' : 'password'} placeholder="Mínimo 8 caracteres" autoComplete="current-password" required className="auth-dark-input h-12 w-full rounded-button border border-white/20 bg-white/[.05] pl-11 pr-12 text-sm text-white outline-none transition-colors placeholder:text-white/45 focus:border-accent-500 focus:bg-white/[.08] focus:ring-4 focus:ring-accent-500/15" />
                <button type="button" aria-label={showPassword ? 'Ocultar contraseña' : 'Mostrar contraseña'} aria-pressed={showPassword} onClick={() => setShowPassword(value => !value)} className="absolute right-1.5 top-1/2 grid h-9 w-9 -translate-y-1/2 place-items-center rounded-lg text-white/55 transition-colors hover:bg-white/[.08] hover:text-white focus-visible:outline focus-visible:outline-2 focus-visible:outline-accent-500">{showPassword ? <EyeOff aria-hidden="true" size={18} /> : <Eye aria-hidden="true" size={18} />}</button>
              </span>
            </div>
          </>}
          {!staff ? <label className="flex items-center gap-2.5 py-0.5 text-sm text-neutral-200"><input type="checkbox" name="remember" className="h-[18px] w-[18px] accent-accent-500" />Mantener la sesión iniciada</label> : null}
          {error ? <p role="alert" className="rounded-button bg-danger-50 px-3 py-2 text-sm text-danger-700">{error}</p> : null}
          {staff ? <SubmitButton state={state}>Entrar al portal</SubmitButton> : <button type="submit" disabled={state === 'loading'} aria-busy={state === 'loading'} className="flex min-h-[50px] w-full items-center justify-center gap-2 rounded-button bg-primary-600 px-5 py-3 font-display text-[15px] font-bold text-white shadow-[inset_0_1px_0_rgba(255,255,255,.14),0_8px_20px_-8px_rgba(14,107,92,.9)] transition-colors hover:bg-primary-500 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent-500 disabled:cursor-progress disabled:opacity-80">{state === 'loading' ? <span className="animate-spin">◌</span> : null}<span>{state === 'loading' ? 'Verificando…' : state === 'done' ? 'Sesión iniciada' : 'Iniciar sesión'}</span>{state === 'idle' ? <ArrowRight aria-hidden="true" size={18} /> : null}</button>}
        </form>
        {!staff ? <div className="mt-5 border-t border-white/10 pt-4 text-center text-[13px] text-white/65">
          <p>¿No tienes cuenta? <Link className="font-semibold text-accent-500 hover:underline" to="/pasajero/registro" state={{ returnTo: requestedReturnTo }}>Regístrate gratis</Link></p>
          <p className="mt-2 text-white/55">¿Trabajas en una agencia? <Link className="font-semibold text-white hover:underline" to="/personal/login">Portal de agencias</Link></p>
        </div> : <p className="mt-5 text-center text-sm text-white/65"><Link to="/pasajero" className="underline-offset-4 hover:underline">Volver a buscar viajes</Link></p>}
      </AuthCard>
    </AuthLayout>
  );
}
