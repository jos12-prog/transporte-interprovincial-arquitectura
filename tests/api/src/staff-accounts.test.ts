export {};

const baseUrl = (process.env.API_BASE_URL ?? 'http://127.0.0.1:8080').replace(/\/$/, '');
const jsonHeaders = (token: string) => ({ Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' });
const requiredEnv = (name: string) => { const value = process.env[name]; if (!value) throw new Error(`Define ${name} in the test environment.`); return value; };

describe('administrative staff account HTTP contracts', () => {
  it('creates, lists, edits, deactivates and resets an agency administrator without leaking scope or secrets', async () => {
    const login = await fetch(`${baseUrl}/api/v1/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ identifier: 'superadmin@rutaandina.test', password: requiredEnv('IDENTITY_SEED_SUPER_ADMIN_PASSWORD') }) });
    expect(login.status).toBe(200);
    const superAdmin = await login.json() as { accessToken: string };
    const headers = jsonHeaders(superAdmin.accessToken);
    const companiesResponse = await fetch(`${baseUrl}/api/v1/admin/companies`, { headers });
    expect(companiesResponse.status).toBe(200);
    const companies = await companiesResponse.json() as Array<{ companyId: string }>;
    expect(companies.length).toBeGreaterThan(0);
    const companyId = companies[0].companyId;
    const agenciesResponse = await fetch(`${baseUrl}/api/v1/admin/companies/${companyId}/agencies`, { headers });
    const agencies = await agenciesResponse.json() as Array<{ agencyId: string }>;
    expect(agencies.length).toBeGreaterThan(0);
    const agencyId = agencies[0].agencyId;
    const suffix = `${Date.now()}-${Math.random().toString(16).slice(2)}`;
    const details = { firstNames: 'Prueba', lastNames: 'Administrativa', dni: null, email: `staff-${suffix}@example.test`, phoneNumber: '999888777' };
    const payload = { details, companyId, agencyIds: [agencyId] };
    const created = await fetch(`${baseUrl}/api/v1/admin/staff-users`, { method: 'POST', headers, body: JSON.stringify(payload) });
    expect(created.status).toBe(201);
    const createdBody = await created.json() as { user: { id: string; email: string; agencyIds: string[] }; temporaryPassword: string | null };
    const userId = createdBody.user.id;
    expect(createdBody.user.email).toBe(details.email);
    expect(createdBody.user.agencyIds).toEqual([agencyId]);
    expect(createdBody.temporaryPassword).toEqual(expect.any(String));
    expect(JSON.stringify(createdBody.user)).not.toMatch(/passwordHash|temporaryPassword/i);

    const list = await fetch(`${baseUrl}/api/v1/admin/staff-users?companyId=${companyId}`, { headers });
    expect(list.status).toBe(200);
    expect((await list.json() as Array<{ id: string }>).some(user => user.id === userId)).toBe(true);
    const duplicate = await fetch(`${baseUrl}/api/v1/admin/staff-users`, { method: 'POST', headers, body: JSON.stringify(payload) });
    expect(duplicate.status).toBe(409);
    expect((await duplicate.json() as { status: number }).status).toBe(409);

    const edited = await fetch(`${baseUrl}/api/v1/admin/staff-users/${userId}`, { method: 'PUT', headers, body: JSON.stringify({ details: { ...details, firstNames: 'Prueba Editada' }, agencyIds: [agencyId] }) });
    expect(edited.status).toBe(200);
    expect((await edited.json() as { firstNames: string }).firstNames).toBe('Prueba Editada');
    const unknown = await fetch(`${baseUrl}/api/v1/admin/staff-users/00000000-0000-0000-0000-000000000000`, { method: 'PUT', headers, body: JSON.stringify({ details, agencyIds: [agencyId] }) });
    expect(unknown.status).toBe(404);

    const noToken = await fetch(`${baseUrl}/api/v1/admin/staff-users`);
    expect(noToken.status).toBe(401);
    expect(noToken.headers.get('content-type')).toContain('application/problem+json');
    const inactive = await fetch(`${baseUrl}/api/v1/admin/staff-users/${userId}/active`, { method: 'PATCH', headers, body: JSON.stringify({ isActive: false }) });
    expect(inactive.status).toBe(200);
    const inactiveLogin = await fetch(`${baseUrl}/api/v1/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ identifier: details.email, password: createdBody.temporaryPassword }) });
    expect(inactiveLogin.status).toBe(403);

    await fetch(`${baseUrl}/api/v1/admin/staff-users/${userId}/active`, { method: 'PATCH', headers, body: JSON.stringify({ isActive: true }) });
    const reset = await fetch(`${baseUrl}/api/v1/admin/staff-users/${userId}/reset-password`, { method: 'POST', headers });
    expect(reset.status).toBe(200);
    const resetBody = await reset.json() as { user: { id: string }; temporaryPassword: string };
    expect(resetBody.user.id).toBe(userId);
    const staffLogin = await fetch(`${baseUrl}/api/v1/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ identifier: details.email, password: resetBody.temporaryPassword }) });
    expect(staffLogin.status).toBe(200);
    const staffSession = await staffLogin.json() as { accessToken: string };
    const me = await fetch(`${baseUrl}/api/v1/auth/me`, { headers: { Authorization: `Bearer ${staffSession.accessToken}` } });
    expect(me.status).toBe(200);
    const changed = await fetch(`${baseUrl}/api/v1/auth/change-password`, { method: 'POST', headers: jsonHeaders(staffSession.accessToken), body: JSON.stringify({ currentPassword: resetBody.temporaryPassword, newPassword: 'Replacement123!' }) });
    expect(changed.status).toBe(200);
    const changedSession = await changed.json() as { accessToken: string };
    const changedLogin = await fetch(`${baseUrl}/api/v1/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ identifier: details.email, password: 'Replacement123!' }) });
    expect(changedLogin.status).toBe(200);
    const agentLogin = await fetch(`${baseUrl}/api/v1/auth/login`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ identifier: 'agente@andesexpress.test', password: requiredEnv('IDENTITY_SEED_AGENT_PASSWORD') }) });
    const agentSession = await agentLogin.json() as { accessToken: string };
    const forbidden = await fetch(`${baseUrl}/api/v1/admin/staff-users`, { headers: { Authorization: `Bearer ${agentSession.accessToken}` } });
    expect(forbidden.status).toBe(403);
    expect(forbidden.headers.get('content-type')).toContain('application/problem+json');
    expect(changedSession.accessToken).toEqual(expect.any(String));
    await fetch(`${baseUrl}/api/v1/admin/staff-users/${userId}/active`, { method: 'PATCH', headers, body: JSON.stringify({ isActive: false }) });
  }, 60_000);
});
