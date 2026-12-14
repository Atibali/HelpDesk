import { expect, test } from '@playwright/test';
import { loginAs } from '../helpers/auth.js';

const roles = ['Employee', 'SupportTeam', 'ReportingHead', 'Admin'];
const roleGatedReads = [
  {
    path: '/api/admin/dashboard',
    allowedRoles: ['Admin']
  },
  {
    path: '/api/support',
    allowedRoles: ['Admin']
  },
  {
    path: '/api/support/dashboard',
    allowedRoles: ['SupportTeam']
  },
  {
    path: '/api/reporting-head/dashboard',
    allowedRoles: ['ReportingHead', 'Admin']
  },
  {
    path: '/api/roles',
    allowedRoles: ['ReportingHead', 'Admin']
  },
  {
    path: '/api/users',
    allowedRoles: ['ReportingHead', 'Admin']
  }
];

test('protected route rejects requests without a bearer token', async ({ request }) => {
  const response = await request.get('/api/admin/dashboard');

  expect(response.status()).toBe(401);
});

for (const route of roleGatedReads) {
  for (const role of roles) {
    test(`${role} ${route.allowedRoles.includes(role) ? 'can' : 'cannot'} access ${route.path}`, async ({ request }) => {
      const headers = await loginAs(request, role);
      const response = await request.get(route.path, { headers });
      const expectedStatus = route.allowedRoles.includes(role) ? 200 : 403;

      expect(response.status()).toBe(expectedStatus);
    });
  }
}
