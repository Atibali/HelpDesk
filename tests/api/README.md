# Playwright API tests

This suite exercises the HTTP API against a running **Development** API and its seeded database. It currently covers unauthenticated access and representative role-policy GET routes; it does not yet create test data or verify resource-level authorization.

**Latest local verification (2026-12-14):** `npm run test:authz` passed all 25 tests against `http://localhost:5158`. This covers the role-policy checks described in AUTH-001 through AUTH-004, not the resource-scope cases that require isolated fixtures.

## Run

1. Start SQL Server, apply the database schema/migrations, and start the API in Development mode using the seeded accounts described in the root README.
2. From `tests/api/` run:

   ```powershell
   npm install
   npm run test:authz
   ```

The default base URL is `http://localhost:5158`. Override it with `HELPDESK_API_URL`. Seeded account emails can be overridden with `HELPDESK_EMPLOYEE_EMAIL`, `HELPDESK_SUPPORT_EMAIL`, `HELPDESK_REPORTING_HEAD_EMAIL`, and `HELPDESK_ADMIN_EMAIL`. Override the shared test password with `HELPDESK_TEST_PASSWORD`.

The defaults are for the local Development seeder only. Do not point this suite at a shared or production environment with the seeded credentials.

See [the authorization matrix and security test backlog](../../docs/qa/AUTHORIZATION_MATRIX.md) for role expectations and resource-scope cases.
