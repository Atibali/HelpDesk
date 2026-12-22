const seedPassword = 'Password123!';

const credentialsByRole = {
  Employee: {
    email: process.env.HELPDESK_EMPLOYEE_EMAIL || 'employee1@helpdesk.local'
  },
  SupportTeam: {
    email: process.env.HELPDESK_SUPPORT_EMAIL || 'support1@helpdesk.local'
  },
  ReportingHead: {
    email: process.env.HELPDESK_REPORTING_HEAD_EMAIL || 'head.eng@helpdesk.local'
  },
  Admin: {
    email: process.env.HELPDESK_ADMIN_EMAIL || 'admin@helpdesk.local'
  }
};

export async function loginAs(request, role) {
  const credentials = credentialsByRole[role];
  if (!credentials) {
    throw new Error(`Unknown test role: ${role}`);
  }

  const anonymousCsrfHeaders = await getCsrfHeaders(request);
  const response = await request.post('/api/auth/login', {
    data: {
      email: credentials.email,
      password: process.env.HELPDESK_TEST_PASSWORD || seedPassword
    },
    headers: anonymousCsrfHeaders
  });

  if (!response.ok()) {
    throw new Error(`Login for ${role} failed with HTTP ${response.status()}.`);
  }

  const body = await response.json();
  if (body?.data?.user?.role !== role) {
    throw new Error(`Login for ${role} did not establish the expected session.`);
  }

  return getCsrfHeaders(request);
}

export async function getCsrfHeaders(request) {
  const response = await request.get('/api/auth/csrf');
  if (!response.ok()) {
    throw new Error(`CSRF initialization failed with HTTP ${response.status()}.`);
  }

  const body = await response.json();
  if (typeof body?.token !== 'string' || body.token.length === 0) {
    throw new Error('CSRF initialization returned no request token.');
  }

  return { 'X-CSRF-TOKEN': body.token };
}
