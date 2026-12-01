import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useOutletContext } from 'react-router-dom';
import { KeyRound, Plus } from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { createAgencyAgent, getAgencyAgents, resetAgencyAgentPassword, setAgencyAgentActive, updateAgencyAgent, type StaffAccountDetailsInput, type StaffAccountSummary } from '@/api/staff-accounts';
import { AdminDrawer, ConfirmDialog, RowActions, StatusBadge, Toast, type ConfirmRequest } from '@/components/admin/RowActions';
import { TemporaryPasswordDialog } from '@/components/admin/TemporaryPasswordDialog';

const inputClass = 'mt-1 min-h-11 w-full rounded-button border border-neutral-200 bg-white px-3 text-sm text-neutral-900 outline-none focus-visible:border-primary-600 focus-visible:ring-2 focus-visible:ring-primary-100';
type AgencyContext = { agencyId: string; agencyName?: string };

export function AgencyAgentsPage() {
  const { agencyId, agencyName } = useOutletContext<AgencyContext>();
  const { session } = useAuth();
  const token = session?.accessToken ?? '';
  const [agents, setAgents] = useState<StaffAccountSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const [open, setOpen] = useState(false);
  const [editing, setEditing] = useState<StaffAccountSummary | null>(null);
  const [password, setPassword] = useState('');
  const [toast, setToast] = useState<{ message: string; tone: 'success' | 'error' } | null>(null);
  const [confirmation, setConfirmation] = useState<(ConfirmRequest & { pending?: boolean; error?: string }) | null>(null);
  const load = useCallback(async () => {
    if (!token || !agencyId) { setAgents([]); setLoading(false); return; }
    setLoading(true); setError('');
    try { setAgents(await getAgencyAgents(token, agencyId)); }
    catch (cause) { setError(cause instanceof Error ? cause.message : 'No se pudieron cargar los agentes de esta agencia.'); }
    finally { setLoading(false); }
  }, [token, agencyId]);
  useEffect(() => { void load(); }, [load]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const data = new FormData(event.currentTarget);
    const details: StaffAccountDetailsInput = { firstNames: String(data.get('firstNames') ?? '').trim(), lastNames: String(data.get('lastNames') ?? '').trim(), dni: String(data.get('dni') ?? '').trim() || null, email: String(data.get('email') ?? '').trim(), phoneNumber: String(data.get('phoneNumber') ?? '').trim() };
    setSaving(true); setError('');
    try {
      if (editing) await updateAgencyAgent(token, agencyId, editing.id, details);
      else { const result = await createAgencyAgent(token, agencyId, details); if (result.temporaryPassword) setPassword(result.temporaryPassword); }
      setOpen(false); setEditing(null); setToast({ message: editing ? 'Agente actualizado.' : 'Agente creado.', tone: 'success' }); await load();
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'No se pudo guardar el agente.'); }
    finally { setSaving(false); }
  }
  async function confirm() {
    if (!confirmation) return;
    setConfirmation(current => current ? { ...current, pending: true, error: undefined } : null);
    try { await confirmation.operation(); setConfirmation(null); setToast({ message: 'Operación completada.', tone: 'success' }); await load(); }
    catch (cause) { setConfirmation(current => current ? { ...current, pending: false, error: cause instanceof Error ? cause.message : 'No se pudo completar la operación.' } : null); }
  }
  const reset = (agent: StaffAccountSummary) => setConfirmation({ title: `¿Restablecer contraseña de ${agent.firstNames} ${agent.lastNames}?`, consequence: 'Se generará una contraseña temporal y se exigirá cambiarla al iniciar sesión.', confirmLabel: 'Restablecer', operation: async () => { const result = await resetAgencyAgentPassword(token, agencyId, agent.id); if (result.temporaryPassword) setPassword(result.temporaryPassword); } });
  return <section className="min-w-0 space-y-6" aria-labelledby="agency-agents-title">
    <header className="flex flex-wrap items-end justify-between gap-4"><div><p className="crumbs mb-1.5 text-[13px] text-neutral-500">{agencyName ?? 'Agencia'}</p><h1 id="agency-agents-title" className="font-display text-3xl font-semibold text-neutral-900">Agentes de ventanilla</h1><p className="mt-2 text-sm text-neutral-600">Administra las cuentas de venta de esta agencia.</p></div><button type="button" onClick={() => { setEditing(null); setError(''); setOpen(true); }} className="inline-flex min-h-11 items-center gap-2 rounded-button bg-primary-700 px-4 text-sm font-semibold text-white"><Plus size={16} />Nuevo agente</button></header>
    {loading ? <p role="status" className="rounded-xl border border-neutral-200 bg-white p-6 text-sm text-neutral-600">Cargando agentes…</p> : null}
    {!loading && error && !open ? <p role="alert" className="rounded-xl border border-danger-200 bg-danger-50 p-5 text-sm text-danger-700">{error}</p> : null}
    {!loading && !error && agents.length === 0 ? <p className="rounded-xl border border-neutral-200 bg-white p-6 text-sm text-neutral-600">No hay agentes registrados en {agencyName ?? 'esta agencia'}.</p> : null}
    {!loading && agents.length > 0 ? <div className="overflow-x-auto rounded-2xl border border-neutral-200 bg-white"><table className="w-full min-w-[700px] text-left text-sm"><thead className="bg-neutral-50 text-xs uppercase tracking-wide text-neutral-500"><tr><th className="px-4 py-3">Agente</th><th className="px-4 py-3">Agencia</th><th className="px-4 py-3">Estado</th><th className="px-4 py-3 text-right">Acción</th></tr></thead><tbody>{agents.map(agent => <tr className="border-t border-neutral-100" key={agent.id}><td className="px-4 py-3"><b className="block">{agent.firstNames} {agent.lastNames}</b><span className="text-xs text-neutral-500">{agent.email}</span></td><td className="px-4 py-3">{agencyName ?? 'Agencia activa'}</td><td className="px-4 py-3"><StatusBadge status={agent.isActive ? 'active' : 'inactive'} /></td><td className="px-4 py-3"><div className="flex justify-end gap-2"><RowActions name={`agente ${agent.firstNames} ${agent.lastNames}`} disabled={saving} actions={[{ id: 'edit', label: 'Editar', onSelect: () => { setEditing(agent); setError(''); setOpen(true); } }, { id: agent.isActive ? 'deactivate' : 'activate', label: agent.isActive ? 'Desactivar' : 'Activar', onSelect: () => agent.isActive ? setConfirmation({ title: `¿Desactivar a ${agent.firstNames} ${agent.lastNames}?`, consequence: 'No podrá iniciar sesión hasta que se reactive su cuenta.', confirmLabel: 'Desactivar', operation: async () => { await setAgencyAgentActive(token, agencyId, agent.id, false); } }) : void setAgencyAgentActive(token, agencyId, agent.id, true).then(load) }]} /><button aria-label={`Restablecer contraseña ${agent.firstNames} ${agent.lastNames}`} type="button" title={`Restablecer contraseña ${agent.firstNames} ${agent.lastNames}`} className="inline-flex items-center gap-1.5 text-xs font-semibold text-primary-700" onClick={() => reset(agent)}><KeyRound aria-hidden="true" size={16} />Restablecer contraseña</button></div></td></tr>)}</tbody></table></div> : null}
    {open ? <AdminDrawer title={editing ? 'Editar agente' : 'Nuevo agente'} onClose={() => { setOpen(false); setEditing(null); }}><form className="flex min-h-0 flex-1 flex-col" key={editing?.id ?? 'new-agent'} onSubmit={submit}><div className="drawer-body space-y-4">{error ? <p role="alert" className="text-sm text-danger-700">{error}</p> : null}<Field label="Nombres" name="firstNames" value={editing?.firstNames ?? ''} required /><Field label="Apellidos" name="lastNames" value={editing?.lastNames ?? ''} required /><Field label="DNI (opcional)" name="dni" value={editing?.dni ?? ''} pattern="[0-9]{8}" maxLength={8} /><Field label="Correo corporativo" name="email" value={editing?.email ?? ''} type="email" required /><Field label="Celular" name="phoneNumber" value={editing?.phoneNumber ?? ''} pattern="9[0-9]{8}" maxLength={9} required /><p className="rounded-xl bg-neutral-50 p-3 text-xs text-neutral-600">El agente solo podrá operar en {agencyName ?? 'la agencia activa'}. La contraseña temporal se mostrará una sola vez.</p></div><div className="drawer-foot"><button type="button" className="inline-flex min-h-10 items-center rounded-button border border-neutral-200 px-4 text-sm font-semibold text-neutral-700" onClick={() => { setOpen(false); setEditing(null); }}>Cancelar</button><button type="submit" disabled={saving} className="inline-flex min-h-10 items-center rounded-button bg-primary-700 px-4 text-sm font-semibold text-white disabled:opacity-50">{saving ? 'Guardando…' : editing ? 'Guardar cambios' : 'Crear agente'}</button></div></form></AdminDrawer> : null}
    {confirmation ? <ConfirmDialog open title={confirmation.title} consequence={confirmation.consequence} confirmLabel={confirmation.confirmLabel} pending={confirmation.pending} error={confirmation.error} onConfirm={() => void confirm()} onCancel={() => setConfirmation(null)} /> : null}
    {password ? <TemporaryPasswordDialog password={password} onCopied={() => setPassword('')} /> : null}
    {toast ? <Toast message={toast.message} tone={toast.tone} onClose={() => setToast(null)} /> : null}
  </section>;
}
function Field({ label, name, value, required, type = 'text', pattern, maxLength }: { label: string; name: string; value: string; required?: boolean; type?: string; pattern?: string; maxLength?: number }) { return <label className="block text-sm font-medium text-neutral-700">{label}<input className={inputClass} name={name} defaultValue={value} required={required} type={type} pattern={pattern} maxLength={maxLength} /></label>; }
