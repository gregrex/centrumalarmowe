import { test, expect } from '@playwright/test';
import { createHmac } from 'node:crypto';

/**
 * E2E tests — AdminWeb panel
 * Covers: health page, dashboard (cards visible), links to API
 *
 * Auth credentials come from env vars to support CI and local dev.
 */

const ADMIN_USER = process.env.ADMIN_USERNAME ?? 'admin';
const ADMIN_PASS = process.env.ADMIN_PASSWORD ?? 'AdminDemoPass_12345';
const API_BASE = process.env.API_BASE ?? 'http://localhost:5080';
const JWT_SIGNING_KEY = process.env.JWT_SIGNING_KEY ?? 'test-key-exactly-32-chars-minimum!!';

function basicAuth(user: string, pass: string): string {
  return 'Basic ' + Buffer.from(`${user}:${pass}`).toString('base64');
}

function apiToken(subject: string, role: string): string {
  const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString('base64url');
  const header = encode({ alg: 'HS256', typ: 'JWT' });
  const payload = encode({
    sub: subject,
    role,
    iss: 'Alarm112.Api',
    aud: 'Alarm112.Client',
    exp: Math.floor(Date.now() / 1000) + 300,
  });
  const signature = createHmac('sha256', JWT_SIGNING_KEY).update(`${header}.${payload}`).digest('base64url');
  return `${header}.${payload}.${signature}`;
}

test.describe('AdminWeb health', () => {
  test('GET /health returns 200', async ({ request }) => {
    const response = await request.get('/health');
    expect(response.status()).toBe(200);
  });

  test('GET /health returns correct service name', async ({ request }) => {
    const response = await request.get('/health');
    const body = await response.json();
    expect(body).toHaveProperty('service', 'Alarm112.AdminWeb');
    expect(body).toHaveProperty('ok', true);
    expect(body).toHaveProperty('version', 'v26');
  });
});

test.describe('AdminWeb dashboard', () => {
  test('Landing page returns 200', async ({ page }) => {
    const response = await page.goto('/');
    expect(response?.status()).toBe(200);
  });

  test('Landing page exposes CTA to user dashboard', async ({ page }) => {
    await page.goto('/?lang=en');
    await expect(page.getByText('Open demo')).toBeVisible();
  });

  test('User dashboard returns 200', async ({ page }) => {
    const response = await page.goto('/app');
    expect(response?.status()).toBe(200);
  });

  test('User dashboard has player-facing hero copy', async ({ page }) => {
    await page.goto('/app?lang=en');
    await expect(page.getByText('ready to play', { exact: false })).toBeVisible();
  });

  test('Landing page switches to German', async ({ page }) => {
    await page.goto('/?lang=de');
    await expect(page.getByText('Demo öffnen')).toBeVisible();
  });

  test('Unsupported EU locale falls back to English', async ({ page }) => {
    await page.goto('/?lang=it');
    await expect(page.getByText('Open demo')).toBeVisible();
  });

  test.describe('Protected admin dashboard', () => {
    test.beforeEach(async ({ page }) => {
      await page.setExtraHTTPHeaders({ Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) });
    });

    test('GET /admin returns 200', async ({ page }) => {
      const response = await page.goto('/admin');
      expect(response?.status()).toBe(200);
    });

    test('Dashboard has page title', async ({ page }) => {
      await page.goto('/admin');
      await expect(page).toHaveTitle(/Alarm112/i);
    });

    test('Dashboard has API Status card', async ({ page }) => {
      await page.goto('/admin?lang=pl');
      await expect(page.getByRole('main').getByText('Status API', { exact: true })).toBeVisible();
    });

    test('Dashboard has Content Validation card', async ({ page }) => {
      await page.goto('/admin?lang=pl');
      await expect(page.getByRole('main').getByText('Walidacja contentu', { exact: true })).toBeVisible();
    });

    test('Dashboard has Session Demo card', async ({ page }) => {
      await page.goto('/admin?lang=pl');
      await expect(page.getByRole('main').getByText('Sesje demo', { exact: true })).toBeVisible();
    });

    test('Dashboard has Reference Data card', async ({ page }) => {
      await page.goto('/admin?lang=en');
      await expect(page.getByRole('main').getByText('Reference Data', { exact: true })).toBeVisible();
    });

    test('Dashboard has City Map card', async ({ page }) => {
      await page.goto('/admin?lang=en');
      await expect(page.getByRole('main').getByText('City Map', { exact: true })).toBeVisible();
    });

    test('Dashboard links are present', async ({ page }) => {
      await page.goto('/admin');
      const links = page.locator('a.btn');
      const count = await links.count();
      expect(count).toBeGreaterThan(3);
    });

    test('Scenario catalog proxy returns validated live bundle', async ({ request }) => {
      const response = await request.get('/api/admin/scenarios-proxy', {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(response.status()).toBe(200);
      const body = await response.json();
      expect(body).toHaveProperty('isValid', true);
      expect(body.chapters).toHaveLength(5);
    });

    test('Scenario workflow proxy returns released baseline', async ({ request }) => {
      const response = await request.get('/api/admin/scenario-workflow-proxy', {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(response.status()).toBe(200);
      const body = await response.json();
      expect(body.bundle).toBe('config/scenarios.catalog.json');
      expect(body.activeVersion.lifecycleState).toBe('Released');
      expect(body.history.length).toBeGreaterThanOrEqual(1);
    });

    test('Operations catalog proxy returns validated events and bot profiles', async ({ request }) => {
      const response = await request.get('/api/admin/operations-catalog-proxy', {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(response.status()).toBe(200);
      const body = await response.json();
      expect(body).toHaveProperty('isValid', true);
      expect(body.incidentTypes).toHaveLength(3);
      expect(body.actions).toHaveLength(5);
      expect(body.roles).toHaveLength(4);
      expect(body.botProfiles).toHaveLength(3);
    });

    test('Runtime telemetry proxy returns bounded live aggregates', async ({ request }) => {
      const response = await request.get('/api/admin/telemetry-runtime-proxy', {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(response.status()).toBe(200);
      const body = await response.json();
      expect(body.activeSessions).toBeGreaterThanOrEqual(0);
      expect(body.sessionsSampled).toBeGreaterThanOrEqual(0);
      expect(body).toHaveProperty('stateCounts');
    });

    test('Historical telemetry proxy returns durable aggregates', async ({ request }) => {
      const response = await request.get('/api/admin/telemetry-dashboard-proxy?limit=5000', {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(response.status()).toBe(200);
      const body = await response.json();
      expect(body.totalEvents).toBeGreaterThanOrEqual(0);
      expect(body).toHaveProperty('eventsByName');
      expect(body).toHaveProperty('feedback');
    });

    test('LiveOps feedback proxy returns persisted review queue', async ({ request }) => {
      const response = await request.get('/api/admin/liveops-feedback-proxy?limit=100', {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(response.status()).toBe(200);
      const body = await response.json();
      expect(Array.isArray(body)).toBeTruthy();
    });

    test('Session operations proxy lists and ends a demo session', async ({ request }) => {
      const created = await request.post(`${API_BASE}/api/v1/sessions/demo`);
      expect(created.status()).toBe(200);
      const session = await created.json();

      const listed = await request.get('/api/admin/sessions-proxy?page=1&pageSize=50&state=Active', {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(listed.status()).toBe(200);
      const listBody = await listed.json();
      expect(listBody.items.some((item: { sessionId: string }) => item.sessionId === session.sessionId)).toBeTruthy();

      const ended = await request.post(`/api/admin/session-end-proxy/${session.sessionId}`, {
        headers: { Authorization: basicAuth(ADMIN_USER, ADMIN_PASS) },
      });
      expect(ended.status()).toBe(200);
      expect((await ended.json()).toState).toBe('Summary');
    });

    test('Dashboard expands the active roster for an invited session member', async ({ page, request }) => {
      const created = await request.post(`${API_BASE}/api/v1/sessions/demo`, {
        headers: { Authorization: `Bearer ${apiToken('e2e-roster-owner', 'Dispatcher')}` },
      });
      expect(created.status()).toBe(200);
      const session = await created.json();
      const sessionId = session.sessionId as string;
      const sessionCode = session.sessionCode as string;
      expect(sessionId).toBeTruthy();
      expect(sessionCode).toBeTruthy();
      const ownerAuth = { Authorization: `Bearer ${apiToken('e2e-roster-owner', 'Dispatcher')}` };

      try {
        const inviteResponse = await request.post(`${API_BASE}/api/v1/sessions/${sessionId}/invites`, {
          headers: ownerAuth,
          data: { role: 'CallOperator' },
        });
        expect(inviteResponse.status()).toBe(200);
        const invite = await inviteResponse.json();
        const accepted = await request.post(`${API_BASE}/api/v1/sessions/${sessionId}/invites/accept`, {
          headers: { Authorization: `Bearer ${apiToken('e2e-roster-member', 'CallOperator')}` },
          data: { code: invite.code, role: 'CallOperator' },
        });
        expect(accepted.status()).toBe(200);

        await page.goto('/admin?lang=pl', {
          httpCredentials: { username: ADMIN_USER, password: ADMIN_PASS },
        });
        await page.getByRole('button', { name: 'Odśwież sesje' }).click();
        const rosterButton = page.getByRole('button', { name: `Pokaż roster sesji ${sessionCode} (${sessionId})` });
        await expect(rosterButton).toBeVisible({ timeout: 10000 });
        await rosterButton.click();
        const rosterRow = rosterButton.locator('xpath=..');
        await expect(rosterRow.getByRole('list').getByRole('listitem')
          .filter({ hasText: 'e2e-roster-member · CallOperator' })).toBeVisible();
      } finally {
        await request.post(`${API_BASE}/api/v1/admin/sessions/${sessionId}/end`, {
          headers: { Authorization: `Bearer ${apiToken('e2e-admin', 'Admin')}` },
        });
      }
    });

    test('Dashboard exposes telemetry and LiveOps card', async ({ page }) => {
      await page.goto('/admin?lang=en', {
        httpCredentials: { username: ADMIN_USER, password: ADMIN_PASS },
      });
      await expect(page.getByText('Telemetria i LiveOps', { exact: true })).toBeVisible();
    });

    test('Dashboard exposes session operations and refreshes the list', async ({ page }) => {
      await page.goto('/admin?lang=pl', {
        httpCredentials: { username: ADMIN_USER, password: ADMIN_PASS },
      });
      await expect(page.getByText('Zarządzanie sesjami', { exact: true })).toBeVisible();
      await page.getByRole('button', { name: 'Odśwież sesje' }).click();
      await expect(page.locator('#admin-session-message')).toContainText('Sesje:', { timeout: 10000 });
    });

    test('Admin dashboard remains usable on a phone viewport', async ({ page }) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.goto('/admin?lang=pl', {
        httpCredentials: { username: ADMIN_USER, password: ADMIN_PASS },
      });
      await expect(page.getByText('Telemetria i LiveOps', { exact: true })).toBeVisible();
      const horizontalOverflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 2);
      expect(horizontalOverflow).toBeFalsy();
    });

    test('Player dashboard remains usable on a phone viewport', async ({ page }) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.goto('/game/?lang=pl');
      await expect(page.getByText('ROZPOCZNIJ DYŻUR', { exact: false })).toBeVisible();
      const horizontalOverflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 2);
      expect(horizontalOverflow).toBeFalsy();
    });

    test('Game CSP permits the WebAssembly runtime and game font assets only on /game', async ({ request }) => {
      const game = await request.get('/game/');
      expect(game.status()).toBe(200);
      const gameCsp = game.headers()['content-security-policy'] ?? '';
      expect(gameCsp).toContain("'wasm-unsafe-eval'");
      expect(gameCsp).toContain('https://fonts.googleapis.com');
      expect(gameCsp).toContain("font-src 'self' https://fonts.gstatic.com data:");

      const landing = await request.get('/');
      const landingCsp = landing.headers()['content-security-policy'] ?? '';
      expect(landingCsp).not.toContain('https://fonts.googleapis.com');
      expect(landingCsp).not.toContain('https://fonts.gstatic.com');
    });

    test('Player can start a demo duty from the phone viewport', async ({ page }) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.goto('/game/?lang=pl');
      await page.getByRole('button', { name: /ROZPOCZNIJ DYŻUR/ }).click();
      await expect(page.getByRole('heading', { name: 'Centrum operacyjne' })).toBeVisible({ timeout: 15000 });
      await expect(page.getByRole('button', { name: /Wyślij jednostkę/ }).first()).toBeVisible();
    });
  });
});
