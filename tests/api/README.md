# Playwright API tests

This suite exercises the HTTP API against a running **Development** API and its seeded database. It covers:
- `specs/authorization.spec.js`: unauthenticated (`401`), role-policy GET and mutation boundaries (`401`/`403`/`200`), and department/user/ticket scope checks (`AUTH-001`–`AUTH-006`).
- `specs/jwt-security.spec.js`: malformed and bearer-only credentials are rejected because API authentication uses server-side cookie sessions (`AUTH-011`).
- `specs/security-headers.spec.js`: CORS origin handling, JSON content-type/header leak checks, and global security header assertions for `X-Content-Type-Options`, `X-Frame-Options`, `CSP`, `Referrer-Policy`, and `Server` suppression.

## Run

1. Start SQL Server, apply the database schema/migrations, and start the API in Development mode using the seeded accounts described in the root README.
2. From `tests/api/` run:

   ```powershell
   npm install
   npm test
   ```

   Or run individual suites:

   ```powershell
   npm run test:authz
   npm run test:jwt
   npm run test:headers
   ```

The default base URL is `http://localhost:5158`. Override it with `HELPDESK_API_URL`. The authentication helper obtains the required CSRF token, establishes a cookie session, and refreshes the identity-bound token for protected mutations. Seeded account emails can be overridden with `HELPDESK_EMPLOYEE_EMAIL`, `HELPDESK_SUPPORT_EMAIL`, `HELPDESK_REPORTING_HEAD_EMAIL`, and `HELPDESK_ADMIN_EMAIL`. Override the shared test password with `HELPDESK_TEST_PASSWORD`.

The defaults are for the local Development seeder only. Do not point this suite at a shared or production environment with the seeded credentials.

See [the authorization matrix and security test backlog](../../docs/archive/qa/AUTHORIZATION_MATRIX.md) for role expectations and resource-scope cases.

## Browser end-to-end tests

See [the local browser E2E guide](e2e/README.md) for isolated database setup, local execution, HTML reports, traces, and evidence archiving. The browser suite is run separately with `npm run test:e2e` and never targets the ordinary development database.
