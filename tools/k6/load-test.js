/**
 * k6 Load Test — 112: Centrum Alarmowe API
 *
 * Uruchomienie:
 *   k6 run tools/k6/load-test.js                    # domyślny smoke (10 VU / 30s)
 *   k6 run -e SCENARIO=load tools/k6/load-test.js   # load (100 VU / 5min)
 *   k6 run -e SCENARIO=stress tools/k6/load-test.js # stress (500 VU / 2min)
 *
 * Zmienne środowiskowe:
 *   BASE_URL   — domyślnie http://localhost:5080
 *   SCENARIO   — smoke | load | stress (domyślnie smoke)
 *   SESSION_ID — opcjonalne, używane w dispatch-action
 *
 * SLA (thresholds):
 *   http_req_duration{p(95)} < 300ms   (smoke < 500ms)
 *   http_req_failed < 1%
 */

import http from 'k6/http';
import { check, group, sleep } from 'k6';
import { Counter, Rate, Trend } from 'k6/metrics';

// --- Konfiguracja ---

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5080';
const SCENARIO = __ENV.SCENARIO || 'smoke';
const SESSION_ID = __ENV.SESSION_ID || 'k6-load-test-session';

// --- Custom metrics ---

const dispatchErrors = new Counter('dispatch_errors');
const healthErrors = new Counter('health_errors');
const sessionCreateErrors = new Counter('session_create_errors');
const dispatchDuration = new Trend('dispatch_duration_ms', true);

// --- Scenarios ---

const scenarios = {
  smoke: {
    executor: 'constant-vus',
    vus: 10,
    duration: '30s',
  },
  load: {
    executor: 'ramping-vus',
    startVUs: 0,
    stages: [
      { duration: '30s', target: 50 },
      { duration: '4m', target: 100 },
      { duration: '30s', target: 0 },
    ],
  },
  stress: {
    executor: 'ramping-vus',
    startVUs: 0,
    stages: [
      { duration: '30s', target: 200 },
      { duration: '1m', target: 500 },
      { duration: '30s', target: 0 },
    ],
  },
};

// --- Thresholds ---

const thresholdsByScenario = {
  smoke: {
    http_req_duration: ['p(95)<500'],
    http_req_failed: ['rate<0.01'],
  },
  load: {
    http_req_duration: ['p(95)<300'],
    http_req_failed: ['rate<0.01'],
  },
  stress: {
    http_req_duration: ['p(95)<1000'],
    http_req_failed: ['rate<0.05'],
  },
};

export const options = {
  scenarios: { [SCENARIO]: scenarios[SCENARIO] || scenarios.smoke },
  thresholds: thresholdsByScenario[SCENARIO] || thresholdsByScenario.smoke,
};

// --- Test helpers ---

const headers = { 'Content-Type': 'application/json' };

function makeSessionId() {
  return `k6-${SCENARIO}-${__VU}-${Date.now()}`;
}

function dispatchActionPayload(sessionId, unitId) {
  return JSON.stringify({
    sessionId,
    actorId: `k6-actor-${__VU}`,
    actorRole: 'Dispatcher',
    actionType: 'Assign',
    unitId: unitId || `UNIT-K6-${__VU}`,
    incidentId: `INC-K6-${__ITER}`,
    correlationId: `corr-${__VU}-${__ITER}`,
    isBot: false,
  });
}

// --- Main scenario function ---

export default function () {
  group('Health & Readiness', () => {
    const r = http.get(`${BASE_URL}/health`);
    const ok = check(r, {
      'health 200': (res) => res.status === 200,
      'health has json': (res) => res.body && res.body.includes('status'),
    });
    if (!ok) healthErrors.add(1);
  });

  sleep(0.1);

  group('Session Lifecycle', () => {
    // Create session via demo endpoint
    const sessionId = makeSessionId();
    const createRes = http.post(
      `${BASE_URL}/api/v1/sessions/demo`,
      JSON.stringify({ sessionId }),
      { headers }
    );
    const createOk = check(createRes, {
      'session create 200 or 201': (res) => res.status === 200 || res.status === 201,
    });
    if (!createOk) {
      sessionCreateErrors.add(1);
      return;
    }

    sleep(0.05);

    // Dispatch action
    const start = Date.now();
    const actionRes = http.post(
      `${BASE_URL}/api/v1/sessions/${sessionId}/dispatch-action`,
      dispatchActionPayload(sessionId, `UNIT-K6-${__VU}`),
      { headers }
    );
    dispatchDuration.add(Date.now() - start);

    const actionOk = check(actionRes, {
      'dispatch action 200 or 400': (res) => res.status === 200 || res.status === 400,
      'dispatch response has json': (res) => {
        try { JSON.parse(res.body); return true; } catch { return false; }
      },
    });
    if (!actionOk) dispatchErrors.add(1);
  });

  sleep(0.2);

  group('V26 Content & Endpoints', () => {
    // Reference data endpoints
    const refRes = http.get(`${BASE_URL}/api/v1/reference-data`);
    check(refRes, {
      'reference-data 200': (res) => res.status === 200,
    });

    sleep(0.05);

    // Lobby endpoint
    const lobbyRes = http.get(`${BASE_URL}/api/v1/sessions`);
    check(lobbyRes, {
      'sessions list 200': (res) => res.status === 200,
    });
  });

  sleep(0.3);
}

// --- Setup: create persistent test session ---

export function setup() {
  const r = http.post(
    `${BASE_URL}/api/v1/sessions/demo`,
    JSON.stringify({ sessionId: SESSION_ID }),
    { headers }
  );
  if (r.status !== 200 && r.status !== 201) {
    console.warn(`Setup: could not create persistent session (${r.status}). Tests may partially fail.`);
  }
  return { sessionId: SESSION_ID };
}

// --- Teardown: summary ---

export function teardown(data) {
  console.log(`Teardown complete. Session: ${data.sessionId}`);
}
