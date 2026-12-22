import { expect, test } from '@playwright/test';
import { getCsrfHeaders, loginAs } from '../helpers/auth.js';

const roles = ['Employee', 'SupportTeam', 'ReportingHead', 'Admin'];

const publicReads = ['/api/health'];

const authenticatedReads = [
  '/api/auth/me',
  '/api/departments',
  '/api/notifications',
  '/api/tickets'
];

const roleGatedReads = [
  { path: '/api/admin/dashboard', allowedRoles: ['Admin'] },
  { path: '/api/admin/settings', allowedRoles: ['Admin'] },
  { path: '/api/support', allowedRoles: ['Admin'] },
  { path: '/api/support/eligible', allowedRoles: ['Admin'] },
  { path: '/api/support/queue', allowedRoles: ['Admin'] },
  { path: '/api/support/me', allowedRoles: ['SupportTeam'] },
  { path: '/api/support/dashboard', allowedRoles: ['SupportTeam'] },
  { path: '/api/support/assigned-tickets', allowedRoles: ['SupportTeam'] },
  { path: '/api/reporting-head/dashboard', allowedRoles: ['ReportingHead', 'Admin'] },
  { path: '/api/reporting-head/tickets', allowedRoles: ['ReportingHead', 'Admin'] },
  { path: '/api/roles', allowedRoles: ['ReportingHead', 'Admin'] },
  { path: '/api/users', allowedRoles: ['ReportingHead', 'Admin'] }
];

const policyGatedMutations = [
  { method: 'POST', path: '/api/departments', allowedRoles: ['Admin'], data: {} },
  { method: 'PUT', path: '/api/departments/999999', allowedRoles: ['Admin'], data: {} },
  { method: 'POST', path: '/api/users', allowedRoles: ['Admin'], data: {} },
  { method: 'PUT', path: '/api/users/999999', allowedRoles: ['Admin'], data: {} },
  { method: 'PATCH', path: '/api/users/999999/status', allowedRoles: ['Admin'], data: { isActive: true } },
  { method: 'POST', path: '/api/users/999999/reset-password', allowedRoles: ['Admin'], data: {} },
  { method: 'PUT', path: '/api/admin/settings', allowedRoles: ['Admin'], data: {} },
  { method: 'PUT', path: '/api/support/members/999999', allowedRoles: ['Admin'], data: {} },
  { method: 'PUT', path: '/api/support/settings', allowedRoles: ['Admin'], data: {} },
  { method: 'POST', path: '/api/support/queue/process', allowedRoles: ['Admin'], data: {} },
  { method: 'PATCH', path: '/api/support/me/availability', allowedRoles: ['SupportTeam'], data: { isAvailable: true } },
  { method: 'POST', path: '/api/tickets/999999/review', allowedRoles: ['ReportingHead'], data: {} }
];

test.describe('Public and common authenticated routes', () => {
  for (const path of publicReads) {
    test(`anonymous can access ${path}`, async ({ request }) => {
      const response = await request.get(path);
      expect(response.status()).toBe(200);
    });
  }

  for (const path of authenticatedReads) {
    test(`anonymous is rejected (401) on ${path}`, async ({ request }) => {
      const response = await request.get(path);
      expect(response.status()).toBe(401);
    });

    for (const role of roles) {
      test(`${role} can access ${path}`, async ({ request }) => {
        const headers = await loginAs(request, role);
        const response = await request.get(path, { headers });
        expect(response.status()).toBe(200);
      });
    }
  }
});

test.describe('Role-gated GET routes (AUTH-001..AUTH-004)', () => {
  for (const route of roleGatedReads) {
    test(`anonymous is rejected (401) on ${route.path}`, async ({ request }) => {
      const response = await request.get(route.path);
      expect(response.status()).toBe(401);
    });

    for (const role of roles) {
      test(`${role} ${route.allowedRoles.includes(role) ? 'can' : 'cannot'} access ${route.path}`, async ({ request }) => {
        const headers = await loginAs(request, role);
        const response = await request.get(route.path, { headers });
        const expectedStatus = route.allowedRoles.includes(role) ? 200 : 403;

        expect(response.status()).toBe(expectedStatus);
      });
    }
  }
});

test.describe('Role-gated mutation policy boundaries', () => {
  for (const route of policyGatedMutations) {
    test(`anonymous receives 401 on ${route.method} ${route.path}`, async ({ request }) => {
      const response = await request.fetch(route.path, {
        method: route.method,
        headers: await getCsrfHeaders(request),
        data: route.data
      });
      expect(response.status()).toBe(401);
    });

    for (const role of roles.filter((r) => !route.allowedRoles.includes(r))) {
      test(`${role} receives 403 on ${route.method} ${route.path}`, async ({ request }) => {
        const headers = await loginAs(request, role);
        const response = await request.fetch(route.path, {
          method: route.method,
          headers,
          data: route.data
        });
        expect(response.status()).toBe(403);
      });
    }
  }
});

test.describe('Department and role resource scope checks (AUTH-005, AUTH-006)', () => {
  test('ReportingHead is scoped strictly to own department across departments, users, and reporting endpoints', async ({ request }) => {
    const headHeaders = await loginAs(request, 'ReportingHead');

    const meRes = await request.get('/api/auth/me', { headers: headHeaders });
    expect(meRes.status()).toBe(200);
    const me = (await meRes.json()).data;
    const ownDeptId = me.departmentId;
    const otherDeptId = ownDeptId === 1 ? 2 : 1;

    const deptsRes = await request.get('/api/departments', { headers: headHeaders });
    expect(deptsRes.status()).toBe(200);
    const depts = (await deptsRes.json()).data;
    expect(depts.length).toBeGreaterThan(0);
    for (const dept of depts) {
      expect(dept.id).toBe(ownDeptId);
    }

    const crossDash = await request.get(`/api/reporting-head/dashboard?departmentId=${otherDeptId}`, {
      headers: headHeaders
    });
    expect(crossDash.status()).toBe(403);

    const crossTickets = await request.get(`/api/reporting-head/tickets?departmentId=${otherDeptId}`, {
      headers: headHeaders
    });
    expect(crossTickets.status()).toBe(403);

    const usersRes = await request.get('/api/users', { headers: headHeaders });
    expect(usersRes.status()).toBe(200);
    const users = (await usersRes.json()).data.items;
    for (const user of users) {
      expect(user.departmentId).toBe(ownDeptId);
    }

    // User 1 is seeded Admin in IT (dept 1) while head.eng is ENG (dept 2).
    if (ownDeptId !== 1) {
      const crossUserDetail = await request.get('/api/users/1', { headers: headHeaders });
      expect(crossUserDetail.status()).toBe(403);
    }
  });

  test('Employee and SupportTeam ticket lists only include tickets within their permitted scope', async ({ request }) => {
    const empHeaders = await loginAs(request, 'Employee');
    const empMe = (await (await request.get('/api/auth/me', { headers: empHeaders })).json()).data;
    const empTicketsRes = await request.get('/api/tickets?pageSize=50', { headers: empHeaders });
    expect(empTicketsRes.status()).toBe(200);
    const empTickets = (await empTicketsRes.json()).data.items;
    for (const t of empTickets) {
      expect(t.createdByUserId).toBe(empMe.id);
    }

    const supHeaders = await loginAs(request, 'SupportTeam');
    const supMe = (await (await request.get('/api/auth/me', { headers: supHeaders })).json()).data;
    const supTicketsRes = await request.get('/api/tickets?pageSize=50', { headers: supHeaders });
    expect(supTicketsRes.status()).toBe(200);
    const supTickets = (await supTicketsRes.json()).data.items;
    for (const t of supTickets) {
      expect(t.assignedToUserId).toBe(supMe.id);
      expect(['Approved', 'NotRequired']).toContain(t.reviewStatus);
    }
  });
});
