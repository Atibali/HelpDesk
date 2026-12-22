import { expect, test } from '@playwright/test';

const users = {
  Employee: process.env.HELPDESK_EMPLOYEE_EMAIL,
  SupportTeam: process.env.HELPDESK_SUPPORT_EMAIL,
  ReportingHead: process.env.HELPDESK_REPORTING_HEAD_EMAIL,
  Admin: process.env.HELPDESK_ADMIN_EMAIL
};
const emailVariableByRole = {
  Employee: 'HELPDESK_EMPLOYEE_EMAIL',
  SupportTeam: 'HELPDESK_SUPPORT_EMAIL',
  ReportingHead: 'HELPDESK_REPORTING_HEAD_EMAIL',
  Admin: 'HELPDESK_ADMIN_EMAIL'
};

async function login(page, role) {
  const password = process.env.HELPDESK_TEST_PASSWORD;
  if (!password || !users[role]) throw new Error(`Set HELPDESK_TEST_PASSWORD and ${emailVariableByRole[role]} for E2E login.`);
  await page.goto('/login');
  await page.getByLabel('Work Email').fill(users[role]);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign In' }).click();
  await expect(page).not.toHaveURL(/\/login/);
}

async function logout(page) {
  await page.getByRole('button', { name: 'Sign Out' }).click();
  await expect(page).toHaveURL(/\/login/);
}

test('employee logs in, reaches dashboard and signs out', async ({ page }) => {
  await login(page, 'Employee');
  await expect(page.locator('.role-chip')).toContainText('Employee');
  await expect(page.getByRole('heading', { name: /Welcome back,/i })).toBeVisible();
  await logout(page);
});

for (const [role, landing] of Object.entries({ Employee: '/dashboard', SupportTeam: '/support-dashboard', ReportingHead: '/reporting-head', Admin: '/admin-dashboard' })) {
  test(`${role} lands on its dashboard and admin-only navigation is enforced`, async ({ page }) => {
    await login(page, role);
    await expect(page).toHaveURL(new RegExp(`${landing.replaceAll('/', '\\/')}$`));
    if (role === 'Admin') {
      await expect(page.getByRole('heading', { name: 'Admin Control & System Overview' })).toBeVisible();
    }
    await page.goto('/admin-dashboard');
    if (role === 'Admin') await expect(page).toHaveURL(/\/admin-dashboard$/);
    else await expect(page).not.toHaveURL(/\/admin-dashboard$/);
  });
}

test('anonymous users are redirected away from protected dashboards', async ({ page }) => {
  await page.goto('/admin-dashboard');
  await expect(page).toHaveURL(/\/login/);
});

test('login rejects invalid credentials and validates required fields', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: 'Sign In' }).click();
  await expect(page.getByText('Email is required.')).toBeVisible();
  await page.getByLabel('Work Email').fill(users.Employee);
  await page.getByLabel('Password').fill('incorrect-password');
  await page.getByRole('button', { name: 'Sign In' }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page).toHaveURL(/\/login/);
});

test('employee creates a ticket with priority and opens its detail and activity timeline', async ({ page }) => {
  test.setTimeout(120_000);
  await login(page, 'Employee');
  await page.goto('/tickets/new');
  const title = `E2E request ${Date.now()}`;
  await page.getByLabel(/Issue Title/).fill(title);
  await page.getByLabel(/Issue Description/).fill('Automated end-to-end test request for workflow verification.');
  await page.getByLabel('Category').selectOption('Hardware');
  await page.getByLabel('Priority').selectOption('High');
  await page.getByRole('button', { name: 'Submit Ticket' }).click();
  await expect(page.getByRole('heading', { name: 'Ticket created successfully!' })).toBeVisible();
  await page.getByRole('link', { name: /View Ticket Details/ }).click();
  await expect(page).toHaveURL(/\/tickets\/\d+$/);
  const ticketUrl = page.url();
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
  await expect(page.getByText('High Priority')).toBeVisible();
  await page.getByRole('button', { name: /Load activity history/i }).click();
  await expect(page.locator('.timeline-list li')).toHaveCount(1, { timeout: 10_000 });

  await logout(page);
  await login(page, 'ReportingHead');
  const ticketRow = page.getByRole('row').filter({ hasText: title });
  await ticketRow.getByRole('button', { name: 'Approve', exact: true }).click();
  await page.getByRole('button', { name: 'Confirm Approved' }).click();
  await expect(page.getByText('Ticket approved and assigned to support.', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Approved', exact: true }).click();
  await expect(ticketRow).toContainText('Approved');
  await expect(ticketRow).not.toContainText('Unassigned');

  await logout(page);
  await login(page, 'SupportTeam');
  await page.goto(ticketUrl);
  await page.getByRole('button', { name: 'Start Work' }).click();
  await expect(page.getByText('In Progress', { exact: true }).first()).toBeVisible();
  await page.getByRole('button', { name: 'Resolve' }).click();
  await page.getByLabel('Resolution Notes').fill('Replaced the faulty component and verified operation.');
  await page.getByRole('button', { name: 'Confirm Resolve' }).click();
  await expect(page.getByText('Resolved', { exact: true }).first()).toBeVisible();

  await logout(page);
  await login(page, 'Employee');
  await page.goto(ticketUrl);
  await page.getByRole('button', { name: 'Close' }).click();
  await page.getByRole('button', { name: 'Confirm Close' }).click();
  await expect(page.getByText('Closed', { exact: true }).first()).toBeVisible();

  await expect(page.locator('.person-chip').filter({ hasText: 'Alex Support' })).toBeVisible();
  await page.getByRole('button', { name: /Load activity history/i }).click();
  const timeline = page.locator('.timeline-list');
  await expect(timeline.locator('li')).toHaveCount(6);
  for (const action of ['Created', 'Reviewed', 'Assigned', 'Status Changed', 'Resolved', 'Closed']) {
    await expect(timeline).toContainText(action);
  }

  await page.goto('/notifications');
  await expect(page.getByRole('heading', { name: 'Notifications' })).toBeVisible();
  const ticketNotifications = page.locator('.notif-item').filter({ hasText: title });
  await expect(ticketNotifications).toHaveCount(4);
  await expect(ticketNotifications).toContainText([
    'TicketResolved',
    'StatusChanged',
    'TicketAssigned',
    'TicketReviewed'
  ]);
  await ticketNotifications.first().getByRole('button', { name: 'Mark Read' }).click();
  await expect(ticketNotifications.first()).not.toHaveClass(/unread/);
});

test('ticket creation shows required field validation', async ({ page }) => {
  await login(page, 'Employee');
  await page.goto('/tickets/new');
  await page.getByRole('button', { name: 'Submit Ticket' }).click();
  await expect(page.getByText('Title is required.')).toBeVisible();
  await expect(page.getByText('Description is required.')).toBeVisible();
  await expect(page.getByText('Please select a category.')).toBeVisible();
});

test('support dashboard loads role scoped data', async ({ page }) => {
  await login(page, 'SupportTeam');
  await expect(page.locator('.support-dashboard')).toBeVisible();
});

test('reporting dashboard loads department scoped data', async ({ page }) => {
  await login(page, 'ReportingHead');
  await expect(page.locator('.rh-dashboard')).toBeVisible();
});
