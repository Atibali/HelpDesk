# Browser end-to-end tests

The browser suite shares the existing `@playwright/test` dependency in `tests/api`. It launches Angular locally and drives the real API and SQL Server. It does not use containers. Mutating runs are permitted only when `HELPDESK_E2E_CONNECTION_STRING` names the dedicated `HelpDeskE2E` database.

## Prepare an isolated database and credentials

Install the .NET 10 SDK, Node.js 20+, npm, and local SQL Server. Create an empty SQL Server database named `HelpDeskE2E`; never point the suite at `HelpDeskDb` or a shared/production server. Copy `.env.example` to a private local file if useful. Set `HELPDESK_E2E_CONNECTION_STRING` to the dedicated database connection string, and set the four role emails and `HELPDESK_TEST_PASSWORD` for test accounts in that database. The template contains no credentials. The runner does not load environment files automatically.

Install dependencies once:

```powershell
cd backend
dotnet build HelpDesk.slnx
cd ..
cd frontend
npm.cmd ci
cd ..
cd tests/api
npm ci
npx playwright install chromium
```

From `tests/api`, execute the suite:

```powershell
npm run test:e2e
```

Playwright starts the local ASP.NET Core API and Angular dev server, passing the validated connection string directly to the API process. API startup applies migrations and seeds the documented Development accounts into **HelpDeskE2E only**. Global setup rejects any other database name and waits for the database-backed API health response and Angular HTTP readiness before running a browser test. Ports default to 5158 and 4200; set `HELPDESK_E2E_API_URL` and `HELPDESK_E2E_FRONTEND_URL` to change them. The four `HELPDESK_*_EMAIL` variables and `HELPDESK_TEST_PASSWORD` are required and must be set in the invoking shell; the example template leaves credentials blank.

## Commands and evidence

From `tests/api`:

```powershell
npm run test:e2e                 # headless browser suite + HTML report
npm run test:e2e:headed          # visible Chromium
npm run report:e2e               # open the latest HTML report
powershell -ExecutionPolicy Bypass -File .\e2e\archive-evidence.ps1
```

The report is written to `e2e/playwright-report`; failure screenshots, video, and traces are written to `e2e/test-results`. Both are ignored by Git. The archive command copies available report and raw result artifacts to the ignored `e2e/evidence/<timestamp>` folder. Archive or export evidence deliberately when it needs to be retained.

Troubleshooting: verify local SQL Server is running and `HelpDeskE2E` exists; confirm the connection string has `Database=HelpDeskE2E`; ensure both default ports are free; install Chromium with the command above; confirm all role emails/password are set; and inspect the API/Angular startup output. Any connection string naming another database fails closed before either application process starts.
