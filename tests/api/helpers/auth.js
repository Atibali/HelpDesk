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

  const response = await request.post('/api/auth/login', {
    data: {
      email: credentials.email,
      password: process.env.HELPDESK_TEST_PASSWORD || seedPassword
    }
  });

  if (!response.ok()) {
    throw new Error(`Login for ${role} failed with HTTP ${response.status()}.`);
  }

  const body = await response.json();
  const accessToken = body?.data?.accessToken;
  if (typeof accessToken !== 'string' || accessToken.length === 0) {
    throw new Error(`Login for ${role} did not return an access token.`);
  }

  return { Authorization: `Bearer ${accessToken}` };
}
