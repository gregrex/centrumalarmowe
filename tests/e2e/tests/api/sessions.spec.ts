import { test, expect } from '@playwright/test';

/**
 * E2E API tests — Session lifecycle
 * Covers: POST /api/v1/sessions/demo, GET /api/v1/sessions/{id}, POST /api/v1/sessions/{id}/actions
 */

test.describe('Session endpoints', () => {
  test('POST /api/v1/sessions/demo creates a session and returns 200', async ({ request }) => {
    const response = await request.post('/api/v1/sessions/demo');
    expect(response.status()).toBe(200);
  });

  test('POST /api/v1/sessions/demo returns sessionId', async ({ request }) => {
    const response = await request.post('/api/v1/sessions/demo');
    const body = await response.json();
    expect(body).toHaveProperty('sessionId');
    expect(typeof body.sessionId).toBe('string');
    expect(body.sessionId.length).toBeGreaterThan(0);
  });

  test('GET /api/v1/sessions/{id} returns snapshot', async ({ request }) => {
    const created = await request.post('/api/v1/sessions/demo');
    const createdBody = await created.json();
    const sessionId = createdBody.sessionId;

    const response = await request.get(`/api/v1/sessions/${sessionId}`);
    expect(response.status()).toBe(200);
    const body = await response.json();
    expect(body).toHaveProperty('sessionId', sessionId);
  });

  test('GET /api/v1/sessions/{id} snapshot has incidents and units arrays', async ({ request }) => {
    const created = await request.post('/api/v1/sessions/demo');
    const createdBody = await created.json();
    const sessionId = createdBody.sessionId;

    const response = await request.get(`/api/v1/sessions/${sessionId}`);
    const body = await response.json();
    expect(Array.isArray(body.incidents)).toBe(true);
    expect(Array.isArray(body.units)).toBe(true);
  });

  test('POST /api/v1/sessions/{id}/actions returns 200 for dispatch action', async ({ request }) => {
    const created = await request.post('/api/v1/sessions/demo');
    const createdBody = await created.json();
    const sessionId = createdBody.sessionId;
    const snapshot = await (await request.get(`/api/v1/sessions/${sessionId}`)).json();
    const incidentId = snapshot.incidents.find((inc: { status: string }) => inc.status === 'pending').incidentId;
    const unitId = snapshot.units.find((unit: { status: string }) => unit.status === 'available').unitId;

    const action = {
      sessionId,
      actorId: 'player-1',
      role: 'Dispatcher',
      actionType: 'dispatch',
      payloadJson: JSON.stringify({ incidentId, unitId }),
      correlationId: crypto.randomUUID().replace(/-/g, ''),
    };

    const response = await request.post(`/api/v1/sessions/${sessionId}/actions`, { data: action });
    expect(response.status()).toBe(200);
  });

  test('POST /api/v1/sessions/{id}/actions returns success flag', async ({ request }) => {
    const created = await request.post('/api/v1/sessions/demo');
    const createdBody = await created.json();
    const sessionId = createdBody.sessionId;
    const snapshot = await (await request.get(`/api/v1/sessions/${sessionId}`)).json();
    const incidentId = snapshot.incidents.find((inc: { status: string }) => inc.status === 'pending').incidentId;
    const unitId = snapshot.units.find((unit: { status: string }) => unit.status === 'available').unitId;

    const action = {
      sessionId,
      actorId: 'player-1',
      role: 'Dispatcher',
      actionType: 'dispatch',
      payloadJson: JSON.stringify({ incidentId, unitId }),
      correlationId: crypto.randomUUID().replace(/-/g, ''),
    };

    const response = await request.post(`/api/v1/sessions/${sessionId}/actions`, { data: action });
    const body = await response.json();
    expect(body).toHaveProperty('success', true);
  });

  test('Session snapshot has state field', async ({ request }) => {
    const created = await request.post('/api/v1/sessions/demo');
    const createdBody = await created.json();
    const sessionId = createdBody.sessionId;

    const getResp = await request.get(`/api/v1/sessions/${sessionId}`);
    const snap = await getResp.json();
    expect(snap).toHaveProperty('state');
  });

  test('State machine persists Recovery and blocks actions after Summary', async ({ request }) => {
    const created = await request.post('/api/v1/sessions/demo');
    const sessionId = (await created.json()).sessionId;

    const recovery = await request.post(`/api/v1/sessions/${sessionId}/state`, {
      data: { targetState: 'Recovery', reason: 'Playwright lifecycle test' },
    });
    expect(recovery.status()).toBe(200);
    expect((await recovery.json()).toState).toBe('Recovery');

    const summary = await request.post(`/api/v1/sessions/${sessionId}/state`, {
      data: { targetState: 'Summary' },
    });
    expect(summary.status()).toBe(200);

    const snap = await (await request.get(`/api/v1/sessions/${sessionId}`)).json();
    const action = await request.post(`/api/v1/sessions/${sessionId}/actions`, {
      data: {
        sessionId,
        actorId: 'playwright',
        role: 'Dispatcher',
        actionType: 'escalate',
        payloadJson: JSON.stringify({ incidentId: snap.incidents[0].incidentId }),
        correlationId: crypto.randomUUID().replace(/-/g, ''),
      },
    });
    expect(action.status()).toBe(400);
    expect((await action.json()).success).toBe(false);
  });

  test('Admin disconnect endpoint activates bot takeover', async ({ request }) => {
    const created = await request.post('/api/v1/sessions/demo');
    const sessionId = (await created.json()).sessionId;
    const response = await request.post(`/api/v1/admin/sessions/${sessionId}/disconnect?role=CallOperator`);
    expect(response.status()).toBe(200);
    const body = await response.json();
    expect(body.accepted).toBe(true);
    expect(body.snapshot.state).toBe('Recovery');
    const role = body.snapshot.roles.find((item: { role: string }) => item.role === 'CallOperator');
    expect(role.hasBot).toBe(true);
    expect(role.hasHuman).toBe(false);
  });
});
