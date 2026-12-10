import http from 'k6/http';
import { check, sleep } from 'k6';

const baseUrl = (__ENV.API_BASE_URL || 'http://localhost:5158').replace(/\/+$/, '');
const profile = (__ENV.K6_TEST_TYPE || 'load').toLowerCase();
const p95ThresholdMs = Number(__ENV.P95_THRESHOLD_MS || 500);

const stagesByProfile = {
  load: [
    { duration: '1m', target: 5 },
    { duration: '2m', target: 10 },
    { duration: '1m', target: 0 },
  ],
  stress: [
    { duration: '1m', target: 10 },
    { duration: '2m', target: 25 },
    { duration: '2m', target: 50 },
    { duration: '1m', target: 0 },
  ],
  spike: [
    { duration: '1m', target: 5 },
    { duration: '10s', target: 50 },
    { duration: '1m', target: 50 },
    { duration: '10s', target: 5 },
    { duration: '1m', target: 0 },
  ],
  soak: [
    { duration: '2m', target: 10 },
    { duration: '30m', target: 10 },
    { duration: '2m', target: 0 },
  ],
};

if (!stagesByProfile[profile]) {
  throw new Error(`Unknown K6_TEST_TYPE "${profile}". Choose load, stress, spike, or soak.`);
}

if (!Number.isFinite(p95ThresholdMs) || p95ThresholdMs <= 0) {
  throw new Error('P95_THRESHOLD_MS must be a positive number.');
}

export const options = {
  scenarios: {
    helpdesk_api: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: stagesByProfile[profile],
      gracefulRampDown: '30s',
    },
  },
  thresholds: {
    'http_req_failed{endpoint:ticket_list}': ['rate<0.01'],
    'http_req_duration{endpoint:ticket_list}': [`p(95)<${p95ThresholdMs}`, 'p(99)<1000'],
  },
  tags: {
    test_type: profile,
  },
};

export function setup() {
  const email = __ENV.PERF_EMAIL;
  const password = __ENV.PERF_PASSWORD;

  if (!email || !password) {
    throw new Error('Set PERF_EMAIL and PERF_PASSWORD to a dedicated QA user before running k6.');
  }

  const response = http.post(
    `${baseUrl}/api/auth/login`,
    JSON.stringify({ email, password }),
    {
      headers: { 'Content-Type': 'application/json' },
      tags: { name: 'POST /api/auth/login', endpoint: 'auth_login' },
    },
  );
  const payload = response.json();

  if (response.status !== 200 || !payload || !payload.success || !payload.data?.accessToken) {
    throw new Error(`QA login failed with HTTP ${response.status}; check the account and API configuration.`);
  }

  return { token: payload.data.accessToken };
}

export default function (data) {
  const response = http.get(`${baseUrl}/api/tickets?page=1&pageSize=10`, {
    headers: { Authorization: `Bearer ${data.token}` },
    tags: { name: 'GET /api/tickets', endpoint: 'ticket_list' },
  });

  check(response, {
    'ticket list returns HTTP 200': (res) => res.status === 200,
    'ticket list has success envelope': (res) => {
      try {
        return res.json('success') === true;
      } catch {
        return false;
      }
    },
  });

  sleep(1);
}
