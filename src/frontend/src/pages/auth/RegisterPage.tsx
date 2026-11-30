import { useMemo, useState, type FormEvent } from 'react';
import { Eye, EyeOff } from 'lucide-react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { registerPassenger } from '@/api/identity';
import { AuthCard } from '@/components/auth/AuthCard';
import { AuthField } from '@/components/auth/AuthField';
import { AuthLayout } from '@/components/auth/AuthLayout';
import { SubmitButton, type SubmitState } from '@/components/auth/SubmitButton';
import { safePassengerReturnTo } from '@/auth/returnTo';

export function RegisterPage() {
  const [state, setState] = useState<SubmitState>('idle');
  const [error, setError] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [password, setPassword] = useState('');
  const [documentType, setDocumentType] = useState<'Dni' | 'Ce' | 'Passport'>('Dni');
  const navigate = useNavigate();
  const location = useLocation();
  const returnTo = safePassengerReturnTo((location.state as { returnTo?: unknown } | null)?.returnTo);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (state === 'loading') return;
    setError('');
    setState('loading');
    const form = new FormData(event.currentTarget);
    try {
      await registerPassenger({
        firstNames: String(form.get('firstNames')),
        lastNames: String(form.get('lastNames')),
        documentType: String(form.get('documentType')) as 'Dni' | 'Ce' | 'Passport',
        documentNumber: String(form.get('documentNumber')),
        email: String(form.get('email')),
        phoneNumber: String(form.get('phoneNumber')),
        password: String(form.get('password')),
        termsAccepted: form.get('termsAccepted') === 'on',
        whatsappConsent: form.get('whatsappConsent') === 'on',
      });
      setState('done');
      navigate('/pasajero/login', { replace: true, state: { registered: true, returnTo } });
    } catch (reason) {
      setState('idle');
      setError(reason instanceof Error ? reason.message : 'No se pudo crear la cuenta.');
    }
  }

  const strength = useMemo(() => [password.length >= 8, /[a-z]/.test(password) && /[A-Z]/.test(password), /\d/.test(password), /[^a-zA-Z0-9]/.test(password)].filter(Boolean).length, [password]);
  const strengthLabel = !password ? 'Usa al menos 8 caracteres.' : strength < 2 ? 'Contraseña débil. Agrega mayúsculas, números y símbolos.' : strength < 3 ? 'Contraseña regular. Agrega una mayúscula y un símbolo.' : strength < 4 ? 'Contraseña buena. Agrega un símbolo para hacerla fuerte.' : 'Contraseña fuerte. Puedes continuar.';
  const documentPlaceholder = documentType === 'Dni' ? '8 dígitos' : documentType === 'Ce' ? '9 caracteres' : 'Hasta 12 caracteres';

  return (
    <AuthLayout variant="passenger-register">
      <AuthCard passengerBrand title="Crea tu cuenta" description="Con tu cuenta reservas en minutos y tienes tus pasajes siempre a la mano.">
        <form className="space-y-4" onSubmit={submit}>
          <div className="grid gap-3 sm:grid-cols-2"><AuthField id="firstNames" name="firstNames" label="Nombres" placeholder="Ana Lucía" autoComplete="given-name" required /><AuthField id="lastNames" name="lastNames" label="Apellidos" placeholder="Quispe Palomino" autoComplete="family-name" required /></div>
          <div className="grid gap-3 sm:grid-cols-[140px_1fr]"><label className="grid gap-2 text-[13px] font-semibold text-white/90" htmlFor="documentType">Documento<select id="documentType" aria-label="Documento" name="documentType" value={documentType} onChange={event => setDocumentType(event.target.value as typeof documentType)} className="h-12 w-full rounded-button border border-white/20 bg-white/[.05] px-3 text-sm text-white outline-none focus:border-accent-500 focus:ring-4 focus:ring-accent-500/15"><option className="text-neutral-900" value="Dni">DNI</option><option className="text-neutral-900" value="Ce">Carné de ext.</option><option className="text-neutral-900" value="Passport">Pasaporte</option></select></label><AuthField id="documentNumber" name="documentNumber" label="Número" placeholder={documentPlaceholder} autoComplete="off" required /></div>
          <div className="grid gap-3 sm:grid-cols-2"><label className="grid gap-2 text-[13px] font-semibold text-white/90" htmlFor="phoneNumber"><span>Celular</span><span className="flex h-12 items-center overflow-hidden rounded-button border border-white/20 bg-white/[.05] focus-within:border-accent-500 focus-within:ring-4 focus-within:ring-accent-500/15"><span className="border-r border-white/15 px-3 text-sm text-white/65">+51</span><input id="phoneNumber" aria-label="Celular (+51)" name="phoneNumber" type="tel" inputMode="numeric" pattern="9[0-9]{8}" minLength={9} maxLength={9} autoComplete="tel-national" placeholder="987 654 321" required className="auth-dark-input min-w-0 flex-1 bg-transparent px-3 text-sm text-white outline-none placeholder:text-white/40" /></span></label><AuthField id="email" name="email" label="Correo" type="email" placeholder="nombre@correo.com" autoComplete="email" required /></div>
          <label className="grid gap-2 text-[13px] font-semibold text-white/90" htmlFor="password">Contraseña<span className="relative"><input id="password" aria-label="Contraseña" name="password" type={showPassword ? 'text' : 'password'} minLength={8} autoComplete="new-password" required value={password} onChange={event => setPassword(event.target.value)} className="auth-dark-input h-12 w-full rounded-button border border-white/20 bg-white/[.05] px-3 pr-12 text-sm text-white outline-none focus:border-accent-500 focus:ring-4 focus:ring-accent-500/15" /><button type="button" aria-label={showPassword ? 'Ocultar contraseña' : 'Mostrar contraseña'} aria-pressed={showPassword} onClick={() => setShowPassword(value => !value)} className="absolute right-2 top-1/2 grid h-9 w-9 -translate-y-1/2 place-items-center rounded-lg text-white/60 hover:bg-white/[.08] hover:text-white">{showPassword ? <EyeOff aria-hidden="true" size={18} /> : <Eye aria-hidden="true" size={18} />}</button></span><span aria-hidden="true" className="grid grid-cols-4 gap-1.5">{[1, 2, 3, 4].map(level => <i key={level} className={`h-1 rounded-full ${strength >= level ? 'bg-accent-500' : 'bg-white/15'}`} />)}</span><span aria-live="polite" className="text-xs font-normal text-white/60">{strengthLabel}</span></label>
          <div className="grid gap-3 text-[13px] text-white/75"><label className="flex items-start gap-2.5"><input type="checkbox" name="termsAccepted" required className="mt-0.5 h-[18px] w-[18px] shrink-0 accent-accent-500" /><span>Acepto los <a className="font-semibold text-accent-500 hover:underline" href="#terminos">términos</a> y la <a className="font-semibold text-accent-500 hover:underline" href="#privacidad">política de privacidad</a>.</span></label><label className="flex items-start gap-2.5"><input type="checkbox" name="whatsappConsent" className="mt-0.5 h-[18px] w-[18px] shrink-0 accent-accent-500" /><span>Enviarme el pasaje y recordatorios por WhatsApp (opcional).</span></label></div>
          {error ? <p role="alert" className="rounded-button bg-danger-50 px-3 py-2 text-sm text-danger-700">{error}</p> : null}
          <SubmitButton state={state}>Crear cuenta →</SubmitButton>
        </form>
        <p className="mt-5 border-t border-white/10 pt-4 text-center text-[13px] text-white/70">¿Ya tienes cuenta? <Link className="font-semibold text-accent-500 underline-offset-4 hover:underline" to="/pasajero/login" state={{ returnTo }}>Inicia sesión</Link></p>
      </AuthCard>
    </AuthLayout>
  );
}
