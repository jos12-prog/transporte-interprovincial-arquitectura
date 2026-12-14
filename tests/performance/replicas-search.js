import http from 'k6/http';
import { check } from 'k6';
import { Counter } from 'k6/metrics';

const baseUrl = (__ENV.API_BASE_URL || 'http://localhost:8080').replace(/\/$/, '');
const origin = __ENV.SEARCH_ORIGIN || 'Ayacucho';
const destination = __ENV.SEARCH_DESTINATION || 'Huanta';
const tomorrowInLima = new Date(Date.now() - 5 * 60 * 60 * 1000);
tomorrowInLima.setUTCDate(tomorrowInLima.getUTCDate() + 1);
const date = __ENV.SEARCH_DATE || tomorrowInLima.toISOString().slice(0, 10);
const requestsByInstance = new Counter('search_requests_by_instance');
// k6 solo publica submétricas por etiqueta si un threshold las declara.
// scaling-benchmark.ps1 pasa en INSTANCES los hostnames (IDs cortos) de las réplicas.
const instances = (__ENV.INSTANCES || '').split(',').map((value) => value.trim()).filter(Boolean);
const instanceThresholds = Object.fromEntries(
  instances.map((instance) => [`search_requests_by_instance{instance:${instance}}`, ['count>=0']]),
);

export const options = {
  scenarios: {
    replica_search: {
      executor: 'constant-vus',
      vus: 200,
      duration: '60s',
    },
  },
  thresholds: {
    http_req_duration: ['p(95)<=2000'],
    http_req_failed: ['rate<0.01'],
    checks: ['rate>0.99'],
    ...instanceThresholds,
  },
};

export default function () {
  const url = `${baseUrl}/api/v1/trips/search?origin=${encodeURIComponent(origin)}&destination=${encodeURIComponent(destination)}&date=${encodeURIComponent(date)}`;
  const response = http.get(url, { timeout: '10s' });
  const instance = response.headers['X-Instance'] || 'missing';
  requestsByInstance.add(1, { instance });

  check(response, {
    'trip search responds HTTP 200': (res) => res.status === 200,
    'trip search body is a JSON array': (res) => {
      try {
        return Array.isArray(res.json());
      } catch (_) {
        return false;
      }
    },
    'gateway identifies the API instance': () => instance !== 'missing',
  });
}

export function handleSummary(data) {
  const distribution = Object.entries(data.metrics)
    .filter(([name]) => name.startsWith('search_requests_by_instance{instance:'))
    .map(([name, metric]) => `  ${name}: ${metric.values.count} requests`)
    .sort();
  const lines = [
    `Search benchmark ${origin} → ${destination} on ${date}`,
    `Requests/s: ${data.metrics.http_reqs.values.rate.toFixed(2)}`,
    `p95: ${data.metrics.http_req_duration.values['p(95)'].toFixed(2)} ms`,
    `HTTP failures: ${(data.metrics.http_req_failed.values.rate * 100).toFixed(3)} %`,
    'Requests by X-Instance:',
    ...(distribution.length ? distribution : ['  No per-instance tags were reported.']),
    '',
  ];
  const outputs = { stdout: lines.join('\n') };
  if (__ENV.SUMMARY_PATH) outputs[__ENV.SUMMARY_PATH] = JSON.stringify(data, null, 2);
  return outputs;
}
