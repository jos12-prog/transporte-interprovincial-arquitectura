import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const baseUrl = (__ENV.API_BASE_URL || 'http://localhost:8080').replace(/\/$/, '');
// Default: tomorrow in Lima, because today's departures may have already left and search excludes them.
const serviceDate = __ENV.SEARCH_DATE || new Date(Date.now() - 5 * 60 * 60 * 1000 + 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
const origin = __ENV.SEARCH_ORIGIN || 'Ayacucho';
const destination = __ENV.SEARCH_DESTINATION || 'Lima';

const holdSuccess = new Counter('seat_hold_success');
const holdConflict = new Counter('seat_hold_conflict');
const holdUnexpected = new Counter('seat_hold_unexpected');

http.setResponseCallback(http.expectedStatuses(200, 204, 409));

export const options = {
  scenarios: {
    same_seat_contention: {
      executor: 'shared-iterations',
      vus: 50,
      iterations: 50,
      maxDuration: '90s',
    },
  },
  thresholds: {
    seat_hold_success: ['count==1'],
    seat_hold_conflict: ['count==49'],
    seat_hold_unexpected: ['count==0'],
  },
};

export function setup() {
  const suffix = `${Date.now()}-${Math.floor(Math.random() * 1_000_000_000)}`;
  let email = __ENV.PASSENGER_EMAIL;
  let password = __ENV.PASSENGER_PASSWORD;
  if (!email && !password) {
    email = `k6-${suffix}@example.test`;
    password = `K6-${suffix}-aA9!`;
    const registration = http.post(`${baseUrl}/api/v1/auth/register`, JSON.stringify({
      firstNames: '[Prueba] Pasajero',
      // Last names accept letters only; uniqueness comes from the email.
      lastNames: 'Concurrencia Kseis',
      documentType: 'Dni',
      documentNumber: String(10_000_000 + Math.floor(Math.random() * 89_999_999)),
      email,
      phoneNumber: '999111222',
      password,
      termsAccepted: true,
      whatsappConsent: false,
    }), { headers: { 'Content-Type': 'application/json', Accept: 'application/json' } });
    if (registration.status !== 201) {
      throw new Error(`Temporary passenger registration returned HTTP ${registration.status}; expected 201.`);
    }
  } else if (!email || !password) {
    throw new Error('Set both PASSENGER_EMAIL and PASSENGER_PASSWORD, or leave both unset to create a temporary [Prueba] passenger.');
  }
  const login = http.post(`${baseUrl}/api/v1/auth/login`, JSON.stringify({ identifier: email, password }), {
    headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
  });
  if (login.status !== 200) {
    throw new Error(`Passenger login returned HTTP ${login.status}; expected 200.`);
  }
  const accessToken = login.json('accessToken');
  if (!accessToken) throw new Error('Passenger login did not return an access token.');
  const headers = { Accept: 'application/json', Authorization: `Bearer ${accessToken}` };

  const query = `origin=${encodeURIComponent(origin)}&destination=${encodeURIComponent(destination)}&date=${encodeURIComponent(serviceDate)}`;
  const searchUrl = `${baseUrl}/api/v1/trips/search?${query}`;
  const search = http.get(searchUrl, { headers: { Accept: 'application/json' } });
  if (search.status !== 200) {
    throw new Error(`Trip search returned HTTP ${search.status}; expected 200.`);
  }
  const trips = search.json();
  if (!Array.isArray(trips) || trips.length === 0) {
    throw new Error(`No seeded trip found for ${origin}-${destination} on ${serviceDate}.`);
  }

  const trip = trips[0];
  const map = http.get(`${baseUrl}/api/v1/trips/${trip.tripId}/seats`, { headers });
  if (map.status !== 200) {
    throw new Error(`Seat map returned HTTP ${map.status}; expected 200.`);
  }
  const seat = map.json().seats.find((item) => item.status === 'Available');
  if (!seat) {
    throw new Error(`Trip ${trip.tripId} has no available seat for the contention test.`);
  }

  return { tripId: trip.tripId, tripSeatId: seat.tripSeatId, accessToken };
}

export default function ({ tripId, tripSeatId, accessToken }) {
  const response = http.post(
    `${baseUrl}/api/v1/reservations/holds`,
    JSON.stringify({ tripId, tripSeatIds: [tripSeatId] }),
    { headers: { 'Content-Type': 'application/json', Accept: 'application/json', Authorization: `Bearer ${accessToken}` } },
  );

  if (response.status === 200) {
    holdSuccess.add(1);
    check(response, { 'hold winner returns HTTP 200': (result) => result.status === 200 });
    const hold = response.json();
    // Let the other 49 requests finish before releasing the winning hold.
    sleep(10);
    const released = http.del(`${baseUrl}/api/v1/reservations/holds/${hold.reservationId}`, null, {
      headers: { 'X-Hold-Token': hold.holdToken, Authorization: `Bearer ${accessToken}` },
    });
    check(released, { 'winning hold cleanup returns HTTP 204': (result) => result.status === 204 });
    return;
  }

  if (response.status === 409) {
    holdConflict.add(1);
    check(response, { 'contending hold returns HTTP 409': (result) => result.status === 409 });
    return;
  }

  holdUnexpected.add(1);
  check(response, { 'hold returns either HTTP 200 or HTTP 409': (result) => result.status === 200 || result.status === 409 });
}
