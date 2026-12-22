import { expect, test } from '@playwright/test';
import {
  createAlgNoneJwt,
  signHs256Jwt,
  tamperJwtPayload,
  tamperJwtSignature
} from '../helpers/jwt.js';

const protectedEndpoints = [
  '/api/auth/me',
  '/api/tickets',
  '/api/admin/dashboard',
  '/api/support/me',
  '/api/reporting-head/dashboard'
];

test.describe('Cookie session authentication (AUTH-011)', () => {
  test('rejects malformed Authorization headers without a session cookie', async ({ request }) => {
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
      const response = await request.get('/api/auth/me', { headers });
      expect(response.status(), `Headers ${JSON.stringify(headers)} should return 401`).toBe(401);
    }
  });

  test('rejects bearer-only credentials across protected endpoints', async ({ request }) => {
    const validJwt = signHs256Jwt();
    const tokens = [
      validJwt,
      signHs256Jwt({}, { expiresInSeconds: -120, notBeforeOffsetSeconds: -600 }),
      signHs256Jwt({}, { notBeforeOffsetSeconds: 180, expiresInSeconds: 600 }),
      tamperJwtPayload(validJwt, (claims) => ({
        ...claims,
        sub: '1',
        'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': '1',
        'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Admin'
      })),
      tamperJwtSignature(validJwt),
      createAlgNoneJwt(validJwt),
      signHs256Jwt({}, { secret: 'ATTACKER_SECRET_KEY_THAT_IS_OVER_32_CHARACTERS_LONG' }),
      signHs256Jwt({}, { issuer: 'Untrusted.Issuer' }),
      signHs256Jwt({}, { audience: 'Other.Client' })
    ];

    for (const token of tokens) {
      for (const path of protectedEndpoints) {
        const response = await request.get(path, {
          headers: { Authorization: `Bearer ${token}` }
        });
        expect(response.status(), `Bearer-only access to ${path} should return 401`).toBe(401);
      }
    }
  });
});
