import { test, expect } from '@playwright/test';

/**
 * E2E tests - AdminWeb login form (signed session cookie)
 *
 * The login form issues a signed session cookie that the AdminWeb auth
 * middleware accepts, so operators sign in without the browser Basic-Auth
 * dialog. Basic-Auth stays supported for tooling and the older suites.
 *
 * Credentials come from env vars (same contract as auth.spec.ts):
 *   ADMIN_USERNAME  (default: admin)
 *   ADMIN_PASSWORD  (default: AdminDemoPass_12345)
 */

const ADMIN_USER = process.env.ADMIN_USERNAME ?? 'admin';
const ADMIN_PASS = process.env.ADMIN_PASSWORD ?? 'AdminDemoPass_12345';
const SESSION_COOKIE = 'alarm112_admin_session';
const HTML_ACCEPT = { Accept: 'text/html,application/xhtml+xml' };

function sessionCookieValue(setCookieHeader: string | undefined): string {
  const match = /alarm112_admin_session=([^;]*)/.exec(setCookieHeader ?? '');
  expect(match, 'session cookie was not issued').toBeTruthy();
  return (match as RegExpExecArray)[1];
}

test.describe('AdminWeb login form - public access', () => {
  test('GET /login renders the form without credentials', async ({ request }) => {
    const res = await request.get('/login');
    expect(res.status()).toBe(200);
    expect(res.headers()['content-type']).toContain('text/html');
    expect(res.headers()['www-authenticate']).toBeUndefined();
    const body = await res.text();
    expect(body).toContain('action="/login"');
    expect(body).toContain('name="password"');
  });

  test('GET /login keeps only same-site targets in the next field', async ({ request }) => {
    const res = await request.get('/login?next=' + encodeURIComponent('http://evil.example/x'));
    expect(res.status()).toBe(200);
    const body = await res.text();
    expect(body).toContain('value="/admin"');
    expect(body).not.toContain('evil.example');
  });
});

test.describe('AdminWeb login form - browser redirect', () => {
  test('GET /admin as a browser without a session redirects to /login', async ({ request }) => {
    const res = await request.get('/admin', { headers: HTML_ACCEPT, maxRedirects: 0 });
    expect(res.status()).toBe(302);
    expect(res.headers()['location']).toContain('/login');
    expect(res.headers()['location']).toContain('next=');
  });

  test('GET /api/admin/* stays a 401 challenge for non-browser clients', async ({ request }) => {
    const res = await request.get('/api/admin/sessions', { maxRedirects: 0 });
    expect(res.status()).toBe(401);
    expect(res.headers()['www-authenticate']).toContain('Basic');
  });
});

test.describe('AdminWeb login form - credentials', () => {
  test('POST /login with wrong credentials returns 401 and no session cookie', async ({ request }) => {
    const res = await request.post('/login', {
      form: { username: ADMIN_USER, password: 'wrong-password-here' },
      maxRedirects: 0,
    });
    expect(res.status()).toBe(401);
    expect(res.headers()['set-cookie'] ?? '').not.toContain(SESSION_COOKIE + '=');
    const body = await res.text();
    expect(body).toContain('login-error');
    expect(body).toContain('action="/login"');
  });

  test('POST /login with valid credentials issues a hardened session cookie', async ({ request }) => {
    const res = await request.post('/login', {
      form: { username: ADMIN_USER, password: ADMIN_PASS, next: '/admin' },
      maxRedirects: 0,
    });
    expect(res.status()).toBe(302);
    expect(res.headers()['location']).toBe('/admin');
    const setCookie = res.headers()['set-cookie'] ?? '';
    expect(setCookie).toContain(SESSION_COOKIE + '=');
    expect(setCookie.toLowerCase()).toContain('httponly');
    expect(setCookie.toLowerCase()).toContain('samesite=lax');
  });

  test('POST /login ignores an off-site next target', async ({ request }) => {
    const res = await request.post('/login', {
      form: { username: ADMIN_USER, password: ADMIN_PASS, next: 'https://evil.example/admin' },
      maxRedirects: 0,
    });
    expect(res.status()).toBe(302);
    expect(res.headers()['location']).toBe('/admin');
  });
});

test.describe('AdminWeb login form - session cookie', () => {
  test('GET /admin with the session cookie returns the dashboard', async ({ request }) => {
    const login = await request.post('/login', {
      form: { username: ADMIN_USER, password: ADMIN_PASS, next: '/admin' },
      maxRedirects: 0,
    });
    const value = sessionCookieValue(login.headers()['set-cookie']);

    const res = await request.get('/admin', {
      headers: { Cookie: SESSION_COOKIE + '=' + value, ...HTML_ACCEPT },
    });
    expect(res.status()).toBe(200);
    expect(await res.text()).toContain('id="api-dot"');
  });

  test('POST /logout clears the session and the panel is protected again', async ({ request }) => {
    const login = await request.post('/login', {
      form: { username: ADMIN_USER, password: ADMIN_PASS },
      maxRedirects: 0,
    });
    const value = sessionCookieValue(login.headers()['set-cookie']);

    const out = await request.post('/logout', {
      headers: { Cookie: SESSION_COOKIE + '=' + value },
      maxRedirects: 0,
    });
    expect(out.status()).toBe(302);
    expect(out.headers()['location']).toBe('/login');

    const res = await request.get('/admin', {
      headers: { Cookie: SESSION_COOKIE + '=' + value, ...HTML_ACCEPT },
      maxRedirects: 0,
    });
    expect(res.status()).toBe(302);
    expect(res.headers()['location']).toContain('/login');
  });

  test('a tampered session cookie is rejected', async ({ request }) => {
    const login = await request.post('/login', {
      form: { username: ADMIN_USER, password: ADMIN_PASS },
      maxRedirects: 0,
    });
    const value = sessionCookieValue(login.headers()['set-cookie']);
    const tampered = value.slice(0, value.lastIndexOf('.')) + '.AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA';

    const res = await request.get('/admin', {
      headers: { Cookie: SESSION_COOKIE + '=' + tampered, ...HTML_ACCEPT },
      maxRedirects: 0,
    });
    expect(res.status()).toBe(302);
    expect(res.headers()['location']).toContain('/login');
  });
});

test.describe('AdminWeb login form - operator flow in a browser', () => {
  test('signing in through the form opens the admin dashboard', async ({ page }) => {
    await page.goto('/login');
    await page.fill('input[name="username"]', ADMIN_USER);
    await page.fill('input[name="password"]', ADMIN_PASS);
    await page.click('button.login-submit');
    await page.waitForURL('**/admin');
    await expect(page).toHaveTitle(/Alarm112/i);
    await expect(page.locator('#api-dot')).toBeAttached();
  });

  test('the header logout control returns the operator to the login form', async ({ page }) => {
    await page.goto('/login');
    await page.fill('input[name="username"]', ADMIN_USER);
    await page.fill('input[name="password"]', ADMIN_PASS);
    await page.click('button.login-submit');
    await page.waitForURL('**/admin');

    await page.click('form[action="/logout"] button[type="submit"]');
    await page.waitForURL('**/login');

    const after = await page.goto('/admin');
    expect(after?.status()).toBe(200);
    expect(page.url()).toContain('/login');
  });
});