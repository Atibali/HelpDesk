import { expect, test } from '@playwright/test';
import { loginAs } from '../helpers/auth.js';
import {
  createAlgNoneJwt,
  signHs256Jwt,
  tamperJwtPayload,
  tamperJwtSignature
} from '../helpers/jwt.js';

const PROTECTED_ENDPOINTS = [
  '/api/auth/me',
  '/api/tickets',
  '/api/admin/dashboard',
  '/api/support/me',
  '/api/reporting-head/dashboard'
];

test.describe('JWT Token Security (AUTH-011)', () => {
  test('rejects missing, empty, and malformed Authorization headers with 401', async ({ request }) => {
    const invalidHeaders = [
      {},
      { Authorization: '' },
      { Authorization: 'Bearer ' },
      { Authorization: 'Basic dXNlcjpwYXNz' },
      { Authorization: 'Bearer not-a-jwt' },
      { Authorization: 'Bearer header.payload' },
      { Authorization: 'Bearer a.b.c.d' }
    ];

    for (const headers of invalidHeaders) {
      const res = await request.get('/api/auth/me', { headers });
      expect(res.status(), `Headers ${JSON.stringify(headers)} should return 401`).toBe(401);
    }
  });

  test('rejects expired JWT token beyond 30s ClockSkew with 401', async ({ request }) => {
    const expiredJwt = signHs256Jwt(
      {},
      { expiresInSeconds: -120, notBeforeOffsetSeconds: -600 }
    );

    for (const path of PROTECTED_ENDPOINTS) {
      const res = await request.get(path, {
        headers: { Authorization: `Bearer ${expiredJwt}` }
      });
      expect(res.status(), `Expired JWT should be rejected on ${path}`).toBe(401);
    }
  });

  test('rejects not-yet-valid JWT token (nbf > now + ClockSkew) with 401', async ({ request }) => {
    const futureJwt = signHs256Jwt(
      {},
      { notBeforeOffsetSeconds: 180, expiresInSeconds: 600 }
    );

    const res = await request.get('/api/auth/me', {
      headers: { Authorization: `Bearer ${futureJwt}` }
    });
    expect(res.status()).toBe(401);
  });

  test('rejects JWT with tampered payload (role escalation Employee -> Admin) with 401', async ({ request }) => {
    const empHeaders = await loginAs(request, 'Employee');
    const empToken = empHeaders.Authorization.replace('Bearer ', '');

    const escalatedToken = tamperJwtPayload(empToken, (claims) => ({
      ...claims,
      sub: '1',
      'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': '1',
      'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Admin'
    }));

    const adminRes = await request.get('/api/admin/dashboard', {
      headers: { Authorization: `Bearer ${escalatedToken}` }
    });
    expect(adminRes.status()).toBe(401);

    const meRes = await request.get('/api/auth/me', {
      headers: { Authorization: `Bearer ${escalatedToken}` }
    });
    expect(meRes.status()).toBe(401);
  });

  test('rejects JWT with tampered signature with 401', async ({ request }) => {
    const adminHeaders = await loginAs(request, 'Admin');
    const adminToken = adminHeaders.Authorization.replace('Bearer ', '');
    const tamperedSig = tamperJwtSignature(adminToken);

    const res = await request.get('/api/admin/dashboard', {
      headers: { Authorization: `Bearer ${tamperedSig}` }
    });
    expect(res.status()).toBe(401);
  });

  test('rejects unsigned alg=none JWT token with 401', async ({ request }) => {
    const adminHeaders = await loginAs(request, 'Admin');
    const adminToken = adminHeaders.Authorization.replace('Bearer ', '');
    const algNone = createAlgNoneJwt(adminToken);

    const res = await request.get('/api/admin/dashboard', {
      headers: { Authorization: `Bearer ${algNone}` }
    });
    expect(res.status()).toBe(401);
  });

  test('rejects JWT signed with wrong secret key with 401', async ({ request }) => {
    const wrongSecretJwt = signHs256Jwt(
      {},
      { secret: 'ATTACKER_SECRET_KEY_THAT_IS_OVER_32_CHARACTERS_LONG' }
    );

    const res = await request.get('/api/admin/dashboard', {
      headers: { Authorization: `Bearer ${wrongSecretJwt}` }
    });
    expect(res.status()).toBe(401);
  });

  test('rejects JWT with wrong issuer or wrong audience with 401', async ({ request }) => {
    const wrongIssuerJwt = signHs256Jwt({}, { issuer: 'Untrusted.Issuer' });
    const wrongAudienceJwt = signHs256Jwt({}, { audience: 'Other.Client' });

    expect(
      (await request.get('/api/auth/me', { headers: { Authorization: `Bearer ${wrongIssuerJwt}` } })).status()
    ).toBe(401);

    expect(
      (await request.get('/api/auth/me', { headers: { Authorization: `Bearer ${wrongAudienceJwt}` } })).status()
    ).toBe(401);
  });
});
