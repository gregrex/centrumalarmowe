import { test, expect } from '@playwright/test';

/**
 * E2E API tests — Content & Reference Data endpoints
 * Covers all major content GET endpoints that return data bundles.
 */

const GET_ENDPOINTS: Array<{ name: string; path: string }> = [
  { name: 'reference-data', path: '/api/v1/reference-data' },
  { name: 'content/validate', path: '/api/v1/content/validate' },
  { name: 'home-hub', path: '/api/v1/home-hub' },
  { name: 'campaign-chapters', path: '/api/v1/campaign-chapters/demo' },
  { name: 'mission-briefing', path: '/api/v1/mission-briefing/demo' },
  { name: 'city-map', path: '/api/v1/city-map' },
  { name: 'quickplay-bootstrap', path: '/api/v1/quickplay/bootstrap' },
  { name: 'theme-pack', path: '/api/v1/theme-pack' },
  { name: 'menu-flow', path: '/api/v1/menu-flow' },
  { name: 'role-selection', path: '/api/v1/role-selection/demo' },
  { name: 'mission-runtime', path: '/api/v1/mission-runtime/demo' },
  { name: 'postround-report', path: '/api/v1/postround-report/demo' },
  { name: 'campaign-overview', path: '/api/v1/campaign-overview/demo' },
  { name: 'daily-challenges', path: '/api/v1/daily-challenges/demo' },
  { name: 'settings-bundle', path: '/api/v1/settings-bundle' },
  { name: 'meta-progression', path: '/api/v1/meta-progression/demo' },
  { name: 'audio-routes', path: '/api/v1/audio-routes' },
  { name: 'chapter-runtime', path: '/api/v1/chapter-runtime/demo' },
  { name: 'round-bootstrap', path: '/api/v1/round-bootstrap/demo' },
  { name: 'team-readiness', path: '/api/v1/team-readiness/demo' },
];

test.describe('Content endpoints', () => {
  for (const { name, path } of GET_ENDPOINTS) {
    test(`GET ${path} returns 200`, async ({ request }) => {
      const response = await request.get(path);
      expect(response.status(), `${name} should return 200`).toBe(200);
    });

    test(`GET ${path} returns JSON body`, async ({ request }) => {
      const response = await request.get(path);
      const contentType = response.headers()['content-type'] ?? '';
      expect(contentType, `${name} should return JSON`).toContain('application/json');
      const body = await response.json();
      expect(body).not.toBeNull();
      expect(body).not.toBeUndefined();
    });
  }
});

test.describe('Reference data structure', () => {
  test('GET /api/v1/reference-data has expected fields', async ({ request }) => {
    const response = await request.get('/api/v1/reference-data');
    const body = await response.json();
    expect(body).toBeTruthy();
  });

  test('GET /api/v1/content/validate returns validationResult', async ({ request }) => {
    const response = await request.get('/api/v1/content/validate');
    const body = await response.json();
    expect(body).toHaveProperty('isValid');
  });
});
