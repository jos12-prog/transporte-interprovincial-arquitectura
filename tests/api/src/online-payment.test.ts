interface PassengerSession { accessToken: string; user: { email: string } }
interface TripSearchItem { tripId: string; price: number; departureAtUtc: string }
interface SeatMap { seats: Array<{ tripSeatId: string; status: string }> }
interface ReservationItem {
  reservationId: string;
  status: string;
  tickets: Array<{ reservationSeatId: string; ticketCode?: string | null; status: string }>;
}

const baseUrl = (process.env.API_BASE_URL ?? 'http://127.0.0.1:8080').replace(/\/$/, '');
const jsonHeaders = { 'Content-Type': 'application/json' };

function todayInLima(): string {
  const limaTomorrow = new Date(Date.now() - 5 * 60 * 60 * 1_000 + 24 * 60 * 60 * 1_000);
  return limaTomorrow.toISOString().slice(0, 10);
}

async function registerPassenger(label: string): Promise<PassengerSession> {
  const suffix = `${Date.now()}-${Math.random().toString(16).slice(2)}`;
  const request = {
    firstNames: '[Prueba]',
    lastNames: label,
    documentType: 'Dni',
    documentNumber: String(10_000_000 + Math.floor(Math.random() * 89_999_999)),
    email: `online-payment-${suffix}@example.test`,
    phoneNumber: '999111222',
    password: 'passenger-payment-test-password',
    termsAccepted: true,
    whatsappConsent: false,
  };
  const registered = await fetch(`${baseUrl}/api/v1/auth/register`, {
    method: 'POST', headers: jsonHeaders, body: JSON.stringify(request),
  });
  expect(registered.status).toBe(201);
  const login = await fetch(`${baseUrl}/api/v1/auth/login`, {
    method: 'POST', headers: jsonHeaders,
    body: JSON.stringify({ identifier: request.email, password: request.password }),
  });
  expect(login.status).toBe(200);
  return await login.json() as PassengerSession;
}

async function ownHeaders(token: string): Promise<Record<string, string>> {
  return { ...jsonHeaders, Authorization: `Bearer ${token}` };
}

async function findTrip(): Promise<TripSearchItem> {
  const query = new URLSearchParams({ origin: 'Ayacucho', destination: 'Lima', date: todayInLima() });
  const response = await fetch(`${baseUrl}/api/v1/trips/search?${query}`);
  expect(response.status).toBe(200);
  const trips = await response.json() as TripSearchItem[];
  expect(trips.length).toBeGreaterThan(0);
  return trips[0];
}

async function createReadyHold(token: string, tripId: string): Promise<{ reservationId: string; headers: Record<string, string> }> {
  const headers = await ownHeaders(token);
  const mapResponse = await fetch(`${baseUrl}/api/v1/trips/${tripId}/seats`, { headers });
  expect(mapResponse.status).toBe(200);
  const map = await mapResponse.json() as SeatMap;
  const seat = map.seats.find(candidate => candidate.status === 'Available');
  expect(seat).toBeDefined();

  const holdResponse = await fetch(`${baseUrl}/api/v1/reservations/holds`, {
    method: 'POST', headers, body: JSON.stringify({ tripId, tripSeatIds: [seat!.tripSeatId] }),
  });
  expect(holdResponse.status).toBe(200);
  const hold = await holdResponse.json() as { reservationId: string };

  const reservationsResponse = await fetch(`${baseUrl}/api/v1/me/reservations`, { headers });
  expect(reservationsResponse.status).toBe(200);
  const reservations = await reservationsResponse.json() as ReservationItem[];
  const current = reservations.find(item => item.reservationId === hold.reservationId);
  expect(current).toBeDefined();
  const reservationSeatId = current!.tickets[0].reservationSeatId;
  const passengers = await fetch(`${baseUrl}/api/v1/reservations/${hold.reservationId}/passengers`, {
    method: 'PUT', headers,
    body: JSON.stringify({
      contactPhone: '987654321', contactEmail: 'passenger-checkout@example.test', whatsappConsent: false,
      passengers: [{ reservationSeatId, documentType: 'Dni', documentNumber: '12345678',
        firstNames: '[Prueba] Ana', lastNames: 'Pasajera' }],
    }),
  });
  expect(passengers.status).toBe(204);
  return { reservationId: hold.reservationId, headers };
}

describe('online payment API', () => {
  it('publishes non-secret Fake checkout configuration and protects passenger endpoints', async () => {
    const config = await fetch(`${baseUrl}/api/v1/payments/config`);
    expect(config.status).toBe(200);
    const configuration = await config.json() as Record<string, unknown>;
    expect(configuration).toEqual(expect.objectContaining({ currency: 'PEN', amountUnit: 'decimal', provider: 'Fake' }));
    expect(JSON.stringify(configuration).toLowerCase()).not.toContain('secret');

    const trip = await findTrip();
    expect((await fetch(`${baseUrl}/api/v1/trips/${trip.tripId}/seats`)).status).toBe(401);
    expect((await fetch(`${baseUrl}/api/v1/reservations/holds`, { method: 'POST', headers: jsonHeaders,
      body: JSON.stringify({ tripId: trip.tripId, tripSeatIds: [] }) })).status).toBe(401);
    expect((await fetch(`${baseUrl}/api/v1/me/reservations`)).status).toBe(401);
    expect((await fetch(`${baseUrl}/api/v1/me/tickets/RA-T999999/pdf`)).status).toBe(401);
  });

  it('approves, rejects and reports Fake payment errors; lists own trip and returns its PDF only to its owner', async () => {
    const passenger = await registerPassenger('Pago online');
    const trip = await findTrip();
    const approvedHold = await createReadyHold(passenger.accessToken, trip.tripId);
    const requestId = crypto.randomUUID();
    const approved = await fetch(`${baseUrl}/api/v1/reservations/${approvedHold.reservationId}/payments`, {
      method: 'POST', headers: approvedHold.headers,
      body: JSON.stringify({ clientRequestId: requestId, token: 'tkn_test_approve' }),
    });
    expect(approved.status).toBe(200);
    const approvedResult = await approved.json() as { paymentId: string; status: string };
    expect(approvedResult.status).toBe('Approved');

    const repeated = await fetch(`${baseUrl}/api/v1/reservations/${approvedHold.reservationId}/payments`, {
      method: 'POST', headers: approvedHold.headers,
      body: JSON.stringify({ clientRequestId: requestId, token: 'tkn_test_approve' }),
    });
    expect(repeated.status).toBe(200);
    expect((await repeated.json()).paymentId).toBe(approvedResult.paymentId);

    const rejectedHold = await createReadyHold(passenger.accessToken, trip.tripId);
    const rejected = await fetch(`${baseUrl}/api/v1/reservations/${rejectedHold.reservationId}/payments`, {
      method: 'POST', headers: rejectedHold.headers,
      body: JSON.stringify({ clientRequestId: crypto.randomUUID(), token: 'tkn_test_decline' }),
    });
    expect(rejected.status).toBe(200);
    expect((await rejected.json()).status).toBe('Rejected');
    const retriedApproval = await fetch(`${baseUrl}/api/v1/reservations/${rejectedHold.reservationId}/payments`, {
      method: 'POST', headers: rejectedHold.headers,
      body: JSON.stringify({ clientRequestId: crypto.randomUUID(), token: 'tkn_test_approve' }),
    });
    expect(retriedApproval.status).toBe(200);
    expect((await retriedApproval.json()).status).toBe('Approved');

    const errorHold = await createReadyHold(passenger.accessToken, trip.tripId);
    const errored = await fetch(`${baseUrl}/api/v1/reservations/${errorHold.reservationId}/payments`, {
      method: 'POST', headers: errorHold.headers,
      body: JSON.stringify({ clientRequestId: crypto.randomUUID(), token: 'tkn_test_error' }),
    });
    expect(errored.status).toBe(200);
    expect((await errored.json()).status).toBe('Error');

    const mine = await fetch(`${baseUrl}/api/v1/me/reservations`, { headers: approvedHold.headers });
    expect(mine.status).toBe(200);
    const ownReservations = await mine.json() as ReservationItem[];
    const confirmed = ownReservations.find(item => item.reservationId === approvedHold.reservationId);
    expect(confirmed?.status).toBe('Confirmed');
    const ticket = confirmed!.tickets[0];
    expect(ticket.ticketCode).toEqual(expect.stringMatching(/^RA-T\d+$/));
    const ticketCode = ticket.ticketCode!;
    const pdf = await fetch(`${baseUrl}/api/v1/me/tickets/${ticketCode}/pdf`, { headers: approvedHold.headers });
    expect(pdf.status).toBe(200);
    expect(pdf.headers.get('content-type')).toContain('application/pdf');
    expect(new TextDecoder().decode(await pdf.arrayBuffer())).toMatch(/^%PDF/);

    const other = await registerPassenger('Otra persona');
    const foreignHeaders = await ownHeaders(other.accessToken);
    const foreignPayment = await fetch(`${baseUrl}/api/v1/reservations/${approvedHold.reservationId}/payments`, {
      method: 'POST', headers: foreignHeaders,
      body: JSON.stringify({ clientRequestId: crypto.randomUUID(), token: 'tkn_test_approve' }),
    });
    expect(foreignPayment.status).toBe(404);
    expect((await foreignPayment.json()).status).toBe(404);
    const foreignPdf = await fetch(`${baseUrl}/api/v1/me/tickets/${ticketCode}/pdf`, { headers: foreignHeaders });
    expect(foreignPdf.status).toBe(404);
    expect((await foreignPdf.json()).status).toBe(404);
    const foreignList = await fetch(`${baseUrl}/api/v1/me/reservations`, { headers: foreignHeaders });
    expect(await foreignList.json()).toEqual([]);
  });

  it('returns ProblemDetails for invalid payment and rejects personnel roles', async () => {
    const passenger = await registerPassenger('Pago inválido');
    const trip = await findTrip();
    const hold = await createReadyHold(passenger.accessToken, trip.tripId);
    const invalid = await fetch(`${baseUrl}/api/v1/reservations/${hold.reservationId}/payments`, {
      method: 'POST', headers: hold.headers, body: JSON.stringify({ clientRequestId: crypto.randomUUID(), token: '' }),
    });
    expect(invalid.status).toBe(400);
    expect(invalid.headers.get('content-type')).toContain('application/problem+json');
    expect((await invalid.json()).status).toBe(400);

    const agentPassword = process.env.IDENTITY_SEED_AGENT_PASSWORD ?? 'CI-agent-password-2026';
    const agentLogin = await fetch(`${baseUrl}/api/v1/auth/login`, {
      method: 'POST', headers: jsonHeaders,
      body: JSON.stringify({ identifier: 'agente@andesexpress.test', password: agentPassword }),
    });
    expect(agentLogin.status).toBe(200);
    const agent = await agentLogin.json() as PassengerSession;
    const forbidden = await fetch(`${baseUrl}/api/v1/reservations/${hold.reservationId}/payments`, {
      method: 'POST', headers: await ownHeaders(agent.accessToken),
      body: JSON.stringify({ clientRequestId: crypto.randomUUID(), token: 'tkn_test_approve' }),
    });
    expect(forbidden.status).toBe(403);
    expect(forbidden.headers.get('content-type')).toContain('application/problem+json');
    expect((await forbidden.json()).status).toBe(403);
  });
});
