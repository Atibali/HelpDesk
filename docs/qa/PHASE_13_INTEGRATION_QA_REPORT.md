# Phase 13 – Integration & QA Report

| Report field | Value |
|---|---|
| Phase | 13 – Integration & QA |
| Execution date | 2026-12-12 |
| Baseline revision | `b37935a` |
| Environment | Local Development API + SQL Server; Angular development server |
| Overall result | **PASS with non-blocking follow-ups** |

## 1. Objective and scope

Verify that HelpDesk backend endpoints, authorization/business rules, and the Angular employee workflows work together; identify and fix a responsive-layout defect; and run the existing automated regression suites.

This phase used the local Development database and seeded QA accounts. API operations were read-only except the invalid ticket request, which the API rejected with HTTP 400 before creating a ticket. The Development API's idempotent seed routine ran at startup. No ticket, notification, user, or settings data was intentionally modified.

## 2. Entry checks

| Check | Result | Evidence |
|---|---|---|
| API started with the local `http` launch profile | Pass | Listening at `http://localhost:5158` |
| API/database health | Pass | `GET /api/health`: `Healthy`, database `Connected`, 11 schema tables |
| Angular development app | Pass | Served at `http://localhost:4200` |
| QA account authentication | Pass | Seeded Employee, SupportTeam, ReportingHead, and Admin accounts authenticated successfully |
| Test data | Pass | Employee ticket-list returned a page of 10 records, 12 total |

For browser testing, use the canonical `http://localhost:4200` origin allowed by the local API CORS configuration. A test opened at `http://127.0.0.1:4200` was correctly blocked by CORS and was not treated as an application defect.

## 3. Automated regression results

| Suite | Command | Result |
|---|---|---|
| Backend | `dotnet test backend\HelpDesk.slnx --no-restore` | **Pass:** 48 passed, 0 failed, 0 skipped |
| Angular tests | `npm test -- --watch=false` from `frontend\` | **Pass:** 31 passed across 13 test files |
| Angular production build | `npm run build` from `frontend\` | **Pass:** build completed; non-blocking bundle/style budget warnings recorded below |

The test/build runs used the current worktree. Two backend files were already modified before this Phase 13 work and were preserved: `SqlTicketNumberGenerator.cs` and `TicketService.cs`. The result therefore verifies the current combined worktree, not a pristine `b37935a` checkout.

### Build warnings

The production Angular build exited successfully but reported budget warnings:

- Initial JavaScript bundle: 559.06 kB against a 500 kB budget.
- Component stylesheet budgets: several files exceed 4 kB, including `main-layout.component.scss` at 5.32 kB and `create-ticket.component.scss` at 6.85 kB.

These are warnings rather than build failures. Track bundle/style budgets separately and review before release if they become errors in CI or affect user experience.

## 4. Backend API integration and business-rule checks

All requests were sent to the running API. The role endpoint checks were read-only.

| ID | Scenario | Expected | Actual | Result |
|---|---|---:|---:|---|
| API-01 | Health check and database connection | 200 / Healthy | 200 / Healthy, Connected | Pass |
| API-02 | Employee login and `GET /api/auth/me` | 200 | 200; Employee profile returned | Pass |
| API-03 | Employee reads paged `GET /api/tickets?page=1&pageSize=10` | 200 | 200; 10 returned, 12 total | Pass |
| API-04 | Employee reads `GET /api/notifications?unreadOnly=true&take=10` | 200 | 200 | Pass |
| API-05 | Anonymous request to `GET /api/tickets` | 401 | 401 | Pass |
| API-06 | Employee requests Admin dashboard | 403 | 403 | Pass |
| API-07 | Employee submits invalid ticket (too-short title/description) | 400; no ticket created | 400 | Pass |
| API-08 | Admin dashboard, settings, and user-list GET endpoints | 200 | 200 for all three | Pass |
| API-09 | Support profile, dashboard, and assigned-ticket GET endpoints | 200 | 200 for all three | Pass |
| API-10 | Reporting Head dashboard and resolved-ticket GET endpoints | 200 | 200 for both | Pass |

These checks cover live HTTP routing, JSON response envelopes, database connectivity, login/JWT authentication, role authorization, and request validation. The project does not currently have a dedicated automated `WebApplicationFactory`/`TestServer` integration-test suite; service business rules continue to be covered by the backend unit tests.

## 5. Frontend integration and usability checks

Authenticated in the browser as the seeded Employee and verified the Angular client against the running API:

- Dashboard loaded the signed-in profile, department, ticket summary, notification count, and latest notification alert.
- Ticket list loaded with its filters and ticket data.
- New Ticket form showed required-field validation on empty submission; no request was submitted.
- Notifications page loaded the API-backed notification list.
- Mobile navigation drawer opened, kept **Sign Out** visible, navigated to Tickets, and closed after route selection.

### Responsive viewport check

Checked horizontal document overflow on Dashboard, Tickets, New Ticket, and Notifications at 320 px, 390 px, 768 px, and 1280 px CSS viewport widths. All 16 route/viewport combinations had no horizontal page overflow after the fix.

| Finding | Resolution | Verification |
|---|---|---|
| **DEF-FE-10:** At narrow mobile widths, the shared top bar overflowed horizontally; notification action buttons could also force notification rows wider than the viewport. | Added compact top-bar behavior below 480 px and stacked/wrapped notification content below 600 px. | Browser check passed at 320/390/768/1280 px on all four routes. |

## 6. Defects, limitations, and follow-up

- **Resolved in this phase:** `DEF-FE-10` responsive horizontal overflow (details are in the [Defect Triage Log](./DEFECT_TRIAGE_LOG.md)).
- **Existing low-priority follow-up:** `DEF-QA-02` remains open for broader automated Angular component and browser E2E coverage. The main Employee paths above were manually smoke-tested; not every role-specific page or workflow was browser-tested.
- **Existing performance follow-up:** The [k6 performance test report](./PERFORMANCE_TEST_REPORT.md) records a spike p99 threshold failure and a soak run with a 10.03-second maximum response. Investigate these outliers with API/SQL Server resource telemetry; this Phase 13 integration pass does not supersede that finding.
- **Test environment:** Results are from one local Development instance and seeded data; they are not production capacity or SLO certification.

## 7. Sign-off

**Phase 13 result: PASS with non-blocking follow-ups.** Backend tests, frontend tests, and frontend production build completed successfully. Live authenticated API/authorization/validation checks passed. The responsive overflow found during browser QA was fixed and rechecked across the selected mobile, tablet, and desktop viewports.

| Sign-off field | Entry |
|---|---|
| QA owner | |
| Product/engineering reviewer | |
| Date | |
| Release decision / notes | |
