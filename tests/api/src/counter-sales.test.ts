export {};

const baseUrl = (process.env.API_BASE_URL ?? 'http://127.0.0.1:8080').replace(/\/$/, '');
const headers = (token?: string) => ({
  'Content-Type': 'application/json',
  Accept: 'application/json',
  ...(token ? { Authorization: `Bearer ${token}` } : {}),
});

interface LoginResult { accessToken: string }
interface Agency { agencyId: string }
interface Departure { tripId: string; departureAtUtc: string; price: number; availableSeats: number; isCancelled: boolean }
interface SeatMap { tripId: string; seats: Array<{ tripSeatId: string; number: number; status: string }> }

function limaDate(offsetDays = 0): string {
  const local = new Date(Date.now() - 5 * 60 * 60 * 1000 + offsetDays * 24 * 60 * 60 * 1000);
  return local.toISOString().slice(0, 10);
}

async function login(identifier: string, password: string): Promise<LoginResult> {
  const response = await fetch(`${baseUrl}/api/v1/auth/login`, {
    method: 'POST', headers: headers(), body: JSON.stringify({ identifier, password }),
  });
  expect(response.status).toBe(200);
  return response.json() as Promise<LoginResult>;
}

describe('counter sales HTTP contract', () => {
  it('sells one available seat idempotently, scopes operations, and returns a ticket PDF', async () => {
    const agent = await login('agente@andesexpress.test', process.env.IDENTITY_SEED_AGENT_PASSWORD ?? 'CI-agent-password-2026');
    const agencyResponse = await fetch(`${baseUrl}/api/v1/staff/agencies`, { headers: headers(agent.accessToken) });
    expect(agencyResponse.status).toBe(200);
    const agencies = await agencyResponse.json() as Agency[];
    expect(agencies.length).toBeGreaterThan(0);
    const agencyId = agencies[0].agencyId;

    let departure: Departure | undefined;
    for (let day = 0; day < 7 && !departure; day += 1) {
      const response = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/departures?date=${limaDate(day)}`, {
        headers: headers(agent.accessToken),
      });
      expect(response.status).toBe(200);
      const body = await response.json() as { departures: Departure[] };
      departure = body.departures.find(item => !item.isCancelled && item.availableSeats > 0 && Date.parse(item.departureAtUtc) > Date.now());
    }
    expect(departure).toBeDefined();

    const mapResponse = await fetch(`${baseUrl}/api/v1/trips/${departure!.tripId}/seats`, { headers: headers(agent.accessToken) });
    expect(mapResponse.status).toBe(200);
    const map = await mapResponse.json() as SeatMap;
    expect(JSON.stringify(map)).not.toMatch(/passenger|dni|email|phone/i);
    const availableSeat = map.seats.find(seat => seat.status === 'Available');
    expect(availableSeat).toBeDefined();

    const invalid = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales`, {
      method: 'POST', headers: headers(agent.accessToken),
      body: JSON.stringify({ clientRequestId: 'not-a-guid', tripId: departure!.tripId, tripSeatIds: [], passengers: [], paymentMethod: 'Unknown' }),
    });
    expect(invalid.status).toBe(400);
    expect(invalid.headers.get('content-type')).toContain('application/problem+json');

    const request = {
      clientRequestId: crypto.randomUUID(), tripId: departure!.tripId,
      tripSeatIds: [availableSeat!.tripSeatId],
      passengers: [{ dni: `${Math.floor(10_000_000 + Math.random() * 89_999_999)}`, firstNames: '[Prueba] Pasajero', lastNames: '[Prueba] Ventanilla', phone: '987654321' }],
      paymentMethod: 'Cash', amountReceived: departure!.price, operationCode: null,
    };
    const saleUrl = `${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales`;
    const missingPhone = await fetch(saleUrl, { method: 'POST', headers: headers(agent.accessToken), body: JSON.stringify({ ...request, clientRequestId: crypto.randomUUID(), passengers: [{ ...request.passengers[0], phone: null }] }) });
    expect(missingPhone.status).toBe(400);
    expect(missingPhone.headers.get('content-type')).toContain('application/problem+json');
    const created = await fetch(saleUrl, { method: 'POST', headers: headers(agent.accessToken), body: JSON.stringify(request) });
    expect(created.status).toBe(201);
    const sale = await created.json() as { saleId: string; saleCode: string; totalAmount: number; tickets: Array<{ status: string; code: string }> };
    expect(sale.saleCode).toMatch(/^RA-V\d+$/);
    expect(sale.totalAmount).toBe(departure!.price);
    expect(sale.tickets).toHaveLength(1);
    expect(sale.tickets[0].status).toBe('Issued');

    const secondAvailableSeat = map.seats.find(seat => seat.status === 'Available' && seat.tripSeatId !== availableSeat!.tripSeatId);
    expect(secondAvailableSeat).toBeDefined();
    const withoutDniRequest = { ...request, clientRequestId: crypto.randomUUID(), tripSeatIds: [secondAvailableSeat!.tripSeatId], passengers: [{ dni: null, firstNames: '[Prueba] Sin DNI', lastNames: '[Prueba] Ventanilla', phone: '987654321' }] };
    const withoutDni = await fetch(saleUrl, { method: 'POST', headers: headers(agent.accessToken), body: JSON.stringify(withoutDniRequest) });
    expect(withoutDni.status).toBe(201);
    const withoutDniBody = await withoutDni.json() as { tickets: Array<{ passengerDni?: string | null }> };
    expect(withoutDniBody.tickets[0].passengerDni ?? null).toBeNull();

    const retry = await fetch(saleUrl, { method: 'POST', headers: headers(agent.accessToken), body: JSON.stringify(request) });
    expect(retry.status).toBe(201);
    expect((await retry.json() as { saleId: string }).saleId).toBe(sale.saleId);

    const conflict = await fetch(saleUrl, { method: 'POST', headers: headers(agent.accessToken), body: JSON.stringify({ ...request, clientRequestId: crypto.randomUUID() }) });
    expect(conflict.status).toBe(409);
    expect(conflict.headers.get('content-type')).toContain('application/problem+json');

    const day = limaDate();
    const operations = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales?date=${day}&method=Cash`, { headers: headers(agent.accessToken) });
    expect(operations.status).toBe(200);
    const operationsBody = await operations.json() as { sales: Array<{ saleId: string; departureAtUtc: string }>; totalSold: number };
    const listedSale = operationsBody.sales.find(item => item.saleId === sale.saleId);
    expect(listedSale).toBeDefined();
    expect(listedSale!.departureAtUtc).toBe(departure!.departureAtUtc);

    const detail = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales/${sale.saleId}`, { headers: headers(agent.accessToken) });
    expect(detail.status).toBe(200);
    const pdf = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales/${sale.saleId}/tickets.pdf`, { headers: headers(agent.accessToken) });
    expect(pdf.status).toBe(200);
    expect(pdf.headers.get('content-type')).toContain('application/pdf');
    expect(new TextDecoder().decode(await pdf.arrayBuffer(), { stream: true })).toContain('%PDF');

    const agencyAdmin = await login('admin.agencia@andesexpress.test', process.env.IDENTITY_SEED_AGENCY_ADMIN_PASSWORD ?? 'CI-agencyadmin-password-2026');
    const hiddenSale = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales/${sale.saleId}`, { headers: headers(agencyAdmin.accessToken) });
    expect(hiddenSale.status).toBe(404);
    expect(hiddenSale.headers.get('content-type')).toContain('application/problem+json');
    const hiddenPdf = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales/${sale.saleId}/tickets.pdf`, { headers: headers(agencyAdmin.accessToken) });
    expect(hiddenPdf.status).toBe(404);
    expect(hiddenPdf.headers.get('content-type')).toContain('application/problem+json');

    const noToken = await fetch(`${baseUrl}/api/v1/staff/agencies/${agencyId}/counter-sales`);
    expect(noToken.status).toBe(401);
    expect(noToken.headers.get('content-type')).toContain('application/problem+json');
  }, 30_000);
});
