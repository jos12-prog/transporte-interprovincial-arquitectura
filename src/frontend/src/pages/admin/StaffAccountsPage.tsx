import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { KeyRound, Plus } from 'lucide-react';
import { useAuth } from '@/auth/AuthContext';
import { getPlatformAgencies, getPlatformCompanies, type AgencyAdmin, type CompanyAdmin } from '@/api/platform-admin';
import { createAgencyAdministrator, getAdministrativeStaff, resetAgencyAdministratorPassword, setAgencyAdministratorActive, updateAgencyAdministrator, type StaffAccountDetailsInput, type StaffAccountSummary } from '@/api/staff-accounts';
import { AdminDrawer, ConfirmDialog, RowActions, StatusBadge, Toast, type ConfirmRequest } from '@/components/admin/RowActions';
import { TemporaryPasswordDialog } from '@/components/admin/TemporaryPasswordDialog';

const inputClass = 'mt-1 min-h-11 w-full rounded-button border border-neutral-200 bg-white px-3 text-sm text-neutral-900 outline-none focus-visible:border-primary-600 focus-visible:ring-2 focus-visible:ring-primary-100';
const buttonClass = 'inline-flex min-h-10 items-center justify-center gap-2 rounded-button px-4 text-sm font-semibold';

export function StaffAccountsPage() {
  const { session } = useAuth();
  const token = session?.accessToken ?? '';
  const [staff, setStaff] = useState<StaffAccountSummary[]>([]);
  const [companies, setCompanies] = useState<CompanyAdmin[]>([]);
  const [agencies, setAgencies] = useState<AgencyAdmin[]>([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [editing, setEditing] = useState<StaffAccountSummary | null>(null);
  const [temporaryPassword, setTemporaryPassword] = useState('');
  const [toast, setToast] = useState<{ message: string; tone: 'success' | 'error' } | null>(null);
  const [confirmation, setConfirmation] = useState<(ConfirmRequest & { pending?: boolean; error?: string }) | null>(null);
  const [selectedCompanyId, setSelectedCompanyId] = useState('');

  const load = useCallback(async () => {
    if (!token) return;
    setLoading(true); setError('');
    try {
      const [staffRows, companyRows] = await Promise.all([getAdministrativeStaff(token), getPlatformCompanies(token)]);
      const agencyGroups = await Promise.all(companyRows.map(company => getPlatformAgencies(token, company.companyId)));
      setStaff(staffRows.filter(user => user.role === 'agency_admin'));
      setCompanies(companyRows); setAgencies(agencyGroups.flat());
      setSelectedCompanyId(current => current || companyRows[0]?.companyId || '');
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'No se pudieron cargar los usuarios administrativos.'); }
    finally { setLoading(false); }
  }, [token]);
  useEffect(() => { void load(); }, [load]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); const data = new FormData(event.currentTarget);
    const companyId = String(data.get('companyId') ?? '');
    const agencyIds = data.getAll('agencyIds').map(String);
    const details: StaffAccountDetailsInput = { firstNames: String(data.get('firstNames') ?? '').trim(), lastNames: String(data.get('lastNames') ?? '').trim(), dni: String(data.get('dni') ?? '').trim() || null, email: String(data.get('email') ?? '').trim(), phoneNumber: String(data.get('phoneNumber') ?? '').trim() };
    setSaving(true); setError('');
    try {
      if (editing) await updateAgencyAdministrator(token, editing.id, agencyIds, details);
      else {
        const result = await createAgencyAdministrator(token, companyId, agencyIds, details, agencyIds.length === 0);
        if (result.temporaryPassword) setTemporaryPassword(result.temporaryPassword);
      }
      setDrawerOpen(false); setEditing(null); setToast({ message: editing ? 'Administrador actualizado.' : 'Administrador creado.', tone: 'success' }); await load();
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'No se pudo guardar el administrador.'); }
    finally { setSaving(false); }
  }

  async function confirm() {
    if (!confirmation) return;
    setConfirmation(value => value ? { ...value, pending: true, error: undefined } : null);
    try { await confirmation.operation(); setConfirmation(null); setToast({ message: 'Operación completada.', tone: 'success' }); await load(); }
    catch (cause) { setConfirmation(value => value ? { ...value, pending: false, error: cause instanceof Error ? cause.message : 'No se pudo completar la operación.' } : null); }
  }

  const companyName = (id: string | null) => companies.find(company => company.companyId === id)?.name ?? 'Empresa';
  const namesFor = (ids: string[]) => agencies.filter(agency => ids.includes(agency.agencyId)).map(agency => agency.name).join(', ') || 'Sin agencias asignadas';
  const openCreate = () => { setEditing(null); setError(''); setSelectedCompanyId(companies[0]?.companyId ?? ''); setDrawerOpen(true); };
  const openEdit = (user: StaffAccountSummary) => { setEditing(user); setError(''); setDrawerOpen(true); };

  return <section className="min-w-0 space-y-6" aria-labelledby="staff-accounts-title">
    <header className="flex flex-wrap items-end justify-between gap-4"><div><p className="mb-2 text-sm text-neutral-500">Plataforma</p><h1 id="staff-accounts-title" className="font-display text-3xl font-bold text-neutral-900">Usuarios administrativos</h1><p className="mt-2 text-sm text-neutral-600">Administra las cuentas y agencias autorizadas de cada empresa.</p></div><button className={`${buttonClass} bg-primary-700 text-white`} onClick={openCreate} type="button"><Plus size={16} />Nuevo administrador</button></header>
    {loading ? <p role="status" className="rounded-xl border border-neutral-200 bg-white p-6 text-sm text-neutral-600">Cargando usuarios administrativos…</p> : null}
    {!loading && error && !drawerOpen ? <p className="rounded-xl border border-danger-200 bg-danger-50 p-6 text-sm text-danger-700" role="alert">{error}</p> : null}
    {!loading && !error && staff.length === 0 ? <p className="rounded-xl border border-neutral-200 bg-white p-6 text-sm text-neutral-600">No hay administradores de agencia registrados.</p> : null}
    {!loading && staff.length > 0 ? <div className="overflow-x-auto rounded-xl border border-neutral-200 bg-white"><table className="w-full min-w-[900px] text-left text-sm"><thead className="border-b border-neutral-200 bg-neutral-50 text-xs uppercase tracking-wide text-neutral-500"><tr><th className="px-4 py-3">Administrador</th><th className="px-4 py-3">Empresa</th><th className="px-4 py-3">Agencias autorizadas</th><th className="px-4 py-3">Estado</th><th className="px-4 py-3 text-right">Acción</th></tr></thead><tbody>{staff.map(user => <tr className="border-b border-neutral-100 last:border-0" key={user.id}><td className="px-4 py-3"><b className="block">{user.firstNames} {user.lastNames}</b><span className="text-xs text-neutral-500">{user.email}</span></td><td className="px-4 py-3">{companyName(user.companyId)}</td><td className="px-4 py-3">{namesFor(user.agencyIds)}</td><td className="px-4 py-3"><StatusBadge status={user.isActive ? 'active' : 'inactive'} /></td><td className="px-4 py-3 text-right"><div className="flex justify-end gap-2"><RowActions name={`administrador ${user.firstNames} ${user.lastNames}`} actions={[{ id: 'edit', label: 'Editar', onSelect: () => openEdit(user) }, { id: user.isActive ? 'deactivate' : 'activate', label: user.isActive ? 'Desactivar' : 'Activar', onSelect: () => user.isActive ? setConfirmation({ title: `¿Desactivar a ${user.firstNames} ${user.lastNames}?`, consequence: 'No podrá iniciar sesión hasta que la cuenta vuelva a activarse.', confirmLabel: 'Desactivar', operation: async () => { await setAgencyAdministratorActive(token, user.id, false); } }) : void setAgencyAdministratorActive(token, user.id, true).then(load) }]} disabled={saving} /><button type="button" title={`Restablecer contraseña ${user.firstNames} ${user.lastNames}`} onClick={() => setConfirmation({ title: `¿Restablecer contraseña de ${user.firstNames} ${user.lastNames}?`, consequence: 'Se generará una contraseña temporal y se exigirá cambiarla al iniciar sesión.', confirmLabel: 'Restablecer', operation: async () => { const result = await resetAgencyAdministratorPassword(token, user.id); if (result.temporaryPassword) setTemporaryPassword(result.temporaryPassword); } })} className="inline-flex items-center gap-1.5 text-xs font-semibold text-primary-700"><KeyRound aria-hidden="true" size={16} />Restablecer contraseña</button></div></td></tr>)}</tbody></table></div> : null}
    {drawerOpen ? <AdminDrawer onClose={() => { setDrawerOpen(false); setEditing(null); }} title={editing ? 'Editar administrador' : 'Registrar administrador'}><form key={editing?.id ?? 'new-staff'} onSubmit={submit} className="flex min-h-0 flex-1 flex-col"><div className="drawer-body space-y-4">{error ? <p role="alert" className="text-sm text-danger-700">{error}</p> : null}{!editing ? <label className="block text-sm font-medium text-neutral-700">Empresa<select className={inputClass} name="companyId" value={selectedCompanyId} onChange={event => setSelectedCompanyId(event.target.value)} required>{companies.map(company => <option key={company.companyId} value={company.companyId}>{company.name}</option>)}</select></label> : <p className="text-sm text-neutral-600">Empresa: <b>{companyName(editing.companyId)}</b></p>}<Field label="Nombres" name="firstNames" defaultValue={editing?.firstNames ?? ''} required /><Field label="Apellidos" name="lastNames" defaultValue={editing?.lastNames ?? ''} required /><Field label="DNI (opcional)" name="dni" defaultValue={editing?.dni ?? ''} pattern="[0-9]{8}" maxLength={8} /><Field label="Correo" name="email" defaultValue={editing?.email ?? ''} type="email" required /><Field label="Celular" name="phoneNumber" defaultValue={editing?.phoneNumber ?? ''} pattern="9[0-9]{8}" maxLength={9} required /><fieldset className="rounded-xl border border-neutral-200 p-4"><legend className="px-1 text-sm font-semibold">Agencias autorizadas</legend>{agencies.filter(agency => agency.companyId === (editing?.companyId ?? selectedCompanyId)).map(agency => <label key={agency.agencyId} className="flex min-h-11 cursor-pointer items-center gap-3 rounded-lg px-2 py-2 text-sm text-neutral-700 hover:bg-neutral-50"><input className="h-4 w-4 shrink-0 cursor-pointer rounded border-neutral-300 accent-primary-700 focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary-700" type="checkbox" name="agencyIds" value={agency.agencyId} defaultChecked={editing?.agencyIds.includes(agency.agencyId)} /><span>{agency.name} · {agency.city}</span></label>)}<p className="mt-2 text-xs text-neutral-500">Si todavía no hay agencias, la cuenta se crea sin asignaciones.</p></fieldset></div><div className="drawer-foot"><button type="button" className={`${buttonClass} border border-neutral-200 text-neutral-700`} onClick={() => { setDrawerOpen(false); setEditing(null); }}>Cancelar</button><button type="submit" disabled={saving} className={`${buttonClass} bg-primary-700 text-white disabled:opacity-50`}>{saving ? 'Guardando…' : editing ? 'Guardar cambios' : 'Crear cuenta'}</button></div></form></AdminDrawer> : null}
    {confirmation ? <ConfirmDialog open title={confirmation.title} consequence={confirmation.consequence} confirmLabel={confirmation.confirmLabel} pending={confirmation.pending} error={confirmation.error} onConfirm={() => void confirm()} onCancel={() => setConfirmation(null)} /> : null}
    {temporaryPassword ? <TemporaryPasswordDialog password={temporaryPassword} onCopied={() => setTemporaryPassword('')} /> : null}
    {toast ? <Toast message={toast.message} tone={toast.tone} onClose={() => setToast(null)} /> : null}
  </section>;
}

function Field({ label, name, defaultValue, required, type = 'text', pattern, maxLength }: { label: string; name: string; defaultValue: string; required?: boolean; type?: string; pattern?: string; maxLength?: number }) { return <label className="block text-sm font-medium text-neutral-700">{label}<input className={inputClass} name={name} defaultValue={defaultValue} required={required} type={type} pattern={pattern} maxLength={maxLength} /></label>; }
