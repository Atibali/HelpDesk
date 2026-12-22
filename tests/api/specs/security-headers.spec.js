import { expect, test } from '@playwright/test';
import { loginAs } from '../helpers/auth.js';

test.describe('HTTP Security Headers & CORS Verification', () => {
  test('CORS allows configured frontend origin and omits allow-origin for untrusted origins', async ({ request }) => {
    const allowedRes = await request.get('/api/health', {
      headers: { Origin: 'http://localhost:4200' }
    });
    expect(allowedRes.status()).toBe(200);
    expect(allowedRes.headers()['access-control-allow-origin']).toBe('http://localhost:4200');

    const untrustedRes = await request.get('/api/health', {
      headers: { Origin: 'https://evil.example.com' }
    });
    expect(untrustedRes.status()).toBe(200);
    expect(untrustedRes.headers()['access-control-allow-origin']).toBeUndefined();
  });

  test('API JSON endpoints return application/json content-type and avoid sensitive header leaks', async ({ request }) => {
    const adminHeaders = await loginAs(request, 'Admin');
    const res = await request.get('/api/admin/dashboard', { headers: adminHeaders });

    expect(res.status()).toBe(200);
    expect(res.headers()['content-type']).toContain('application/json');
    expect(res.headers()['x-powered-by']).toBeUndefined();
    expect(res.headers()['x-aspnet-version']).toBeUndefined();
  });

  test('global hardening headers include content, framing, CSP, referrer, and server suppression', async ({ request }) => {
    const adminHeaders = await loginAs(request, 'Admin');
    const res = await request.get('/api/admin/dashboard', { headers: adminHeaders });
    const headers = res.headers();

    expect(headers['x-content-type-options']).toBe('nosniff');
    expect(headers['x-frame-options']).toMatch(/^(DENY|SAMEORIGIN)$/i);
    expect(headers['content-security-policy']).toBeTruthy();
    expect(headers['referrer-policy']).toBeTruthy();
    expect(headers['server']).toBeUndefined();
  });
});
