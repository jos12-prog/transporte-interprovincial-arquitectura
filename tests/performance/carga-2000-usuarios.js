// Carga sostenida con 2.000 usuarios virtuales sobre la búsqueda de viajes.
// Sube a 2.000 VUs y los mantiene 2 minutos detrás del gateway con 3 réplicas.
// Cada usuario espera entre 1 y 3 s entre búsquedas, como una persona real.
import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const baseUrl = (__ENV.API_BASE_URL || 'http://localhost:8080').replace(/\/$/, '');
const origin = __ENV.SEARCH_ORIGIN || 'Ayacucho';
const destination = __ENV.SEARCH_DESTINATION || 'Huanta';
const tomorrowInLima = new Date(Date.now() - 5 * 60 * 60 * 1000);
tomorrowInLima.setUTCDate(tomorrowInLima.getUTCDate() + 1);
const date = __ENV.SEARCH_DATE || tomorrowInLima.toISOString().slice(0, 10);
const byInstance = new Counter('busquedas_por_instancia');

export const options = {
  scenarios: {
    usuarios_2000: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '30s', target: 500 },
        { duration: '30s', target: 1000 },
        { duration: '30s', target: 2000 },
        { duration: '2m', target: 2000 },
        { duration: '20s', target: 0 },
      ],
      gracefulRampDown: '10s',
    },
  },
  thresholds: {
    http_req_duration: ['p(95)<500'],
    http_req_failed: ['rate<0.01'],
    checks: ['rate>0.99'],
  },
};

export default function () {
  const url = `${baseUrl}/api/v1/trips/search?origin=${encodeURIComponent(origin)}&destination=${encodeURIComponent(destination)}&date=${date}`;
  const res = http.get(url, { timeout: '10s' });
  byInstance.add(1, { instance: res.headers['X-Instance'] || 'sin-encabezado' });
  check(res, {
    'búsqueda responde 200': (r) => r.status === 200,
    'respuesta es una lista JSON': (r) => {
      try { return Array.isArray(r.json()); } catch (_) { return false; }
    },
  });
  sleep(1 + Math.random() * 2);
}

export function handleSummary(data) {
  const m = data.metrics;
  const lines = [
    `Carga 2.000 usuarios: ${origin} → ${destination}, ${date}`,
    `Usuarios virtuales máximos: ${m.vus_max.values.max}`,
    `Solicitudes: ${m.http_reqs.values.count} (${m.http_reqs.values.rate.toFixed(2)} req/s)`,
    `p95: ${m.http_req_duration.values['p(95)'].toFixed(2)} ms`,
    `Errores HTTP: ${(m.http_req_failed.values.rate * 100).toFixed(3)} %`,
    '',
  ];
  const out = { stdout: lines.join('\n') };
  if (__ENV.SUMMARY_PATH) out[__ENV.SUMMARY_PATH] = JSON.stringify(data, null, 2);
  return out;
}
