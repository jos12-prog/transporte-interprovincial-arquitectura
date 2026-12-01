import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { roleHome } from '@/api/identity';
import { changePassword } from '@/api/identity';
import { useAuth } from '@/auth/AuthContext';
import { PasswordInput } from '@/components/auth/PasswordInput';

const inputClass = 'mt-1 min-h-11 w-full rounded-xl border border-neutral-200 bg-white px-3 text-sm text-neutral-900 outline-none focus-visible:ring-2 focus-visible:ring-primary-100';

export function ChangePasswordPage() {
  const { session, setSession } = useAuth();
  const navigate = useNavigate();
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const activeSession = session;
  if (!activeSession) return null;
  async function submit(event: FormEvent<HTMLFormElement>) {
    if (!activeSession) return;
    event.preventDefault(); setError('');
    const form = new FormData(event.currentTarget);
    const currentPassword = String(form.get('currentPassword') ?? '');
    const newPassword = String(form.get('newPassword') ?? '');
    if (newPassword !== String(form.get('confirmPassword') ?? '')) { setError('La confirmación no coincide.'); return; }
    setSaving(true);
    try { const updated = await changePassword(activeSession.accessToken, currentPassword, newPassword); setSession(updated); navigate(roleHome(activeSession.user.role), { replace: true }); }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'No se pudo cambiar la contraseña.'); }
    finally { setSaving(false); }
  }
  return <main className="grid min-h-screen place-items-center bg-neutral-50 p-5"><section className="w-full max-w-lg rounded-2xl border border-neutral-200 bg-white p-7 shadow-sm"><p className="text-sm font-medium text-primary-700">Seguridad de la cuenta</p><h1 className="mt-2 font-display text-2xl font-semibold text-neutral-900">Cambia tu contraseña</h1><p className="mt-2 text-sm text-neutral-600">Para continuar, define una contraseña nueva para tu cuenta.</p><form className="mt-6 space-y-4" onSubmit={event => void submit(event)}><Field label="Contraseña actual" name="currentPassword" /><Field label="Nueva contraseña" name="newPassword" /><Field label="Confirma la contraseña nueva" name="confirmPassword" />{error ? <p role="alert" className="rounded-xl bg-danger-50 p-3 text-sm text-danger-700">{error}</p> : null}<button className="min-h-11 w-full rounded-xl bg-primary-700 px-4 text-sm font-semibold text-white disabled:opacity-50" disabled={saving} type="submit">{saving ? 'Guardando…' : 'Guardar contraseña'}</button></form></section></main>;
}
function Field({ label, name }: { label: string; name: string }) { return <PasswordInput label={label} name={name} autoComplete="current-password" minLength={8} required inputClassName={inputClass} wrapperClassName="text-sm text-neutral-700" />; }
