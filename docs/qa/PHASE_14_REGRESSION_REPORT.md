# Phase 14 – Regression & Fixes Report

| Report field | Value |
|---|---|
| Phase | 14 – Regression & Fixes |
| Execution date | 2026-12-14 |
| Baseline revision | `ab76836` |
| Overall result | **Phase complete: automated checks and endpoint readiness pass** |

## 1. Scope

Regression checks covered backend authorization and ticket workflows, support assignment queue behavior, Angular role routing and ticket forms, automated test suites, and the production frontend build. Fixes were limited to confirmed UI behavior gaps:

- The New Ticket route required authentication but did not enforce the Employee role, although the backend only permits Employees to create tickets.
- Create/edit form minimum-length checks counted surrounding whitespace, while the API trims values before validation.

## 2. Fixes and regression coverage

| Finding | Resolution | Verification |
|---|---|---|
| Non-employee users could open `/tickets/new` directly. | Added the Employee role guard to the route; API authorization remains authoritative. | Route configuration regression test; existing role guard tests. |
| Whitespace-padded short ticket titles/descriptions passed frontend minimum-length checks and were rejected by the API. | Added a shared trim-aware minimum-length validator to ticket creation and ticket editing. | Validator tests cover whitespace-only, padded-short, and valid padded inputs. |

Backend workflow tests continue to cover ticket lifecycle permissions and invalid transitions, assignment capacity, priority/FIFO queue ordering, queue drain after work is resolved, and reassignment after reopen. Authorization and visibility checks remain enforced in backend services and API policies.

## 3. Automated checks

| Suite | Command | Result |
|---|---|---|
| Backend | `dotnet test backend\HelpDesk.slnx --no-restore` | **Pass:** 48 passed, 0 failed, 0 skipped |
| Angular | `npm test -- --watch=false` from `frontend\` | **Pass:** 34 passed across 15 test files |
| Angular production build | `npm run build` from `frontend\` | **Pass:** build completed |
| Patch whitespace | `git diff --check` | **Pass** |

The production build retains non-blocking budget warnings: the initial bundle is 559.22 kB against a 500 kB warning budget, and several component stylesheets exceed the 4 kB warning budget. No build error budget was exceeded.

## 4. Endpoint readiness and release status

Phase 14 endpoint readiness checks confirmed:

| Check | Result |
|---|---|
| `GET http://localhost:5158/api/health` | **200 OK**; API Healthy, database Connected, 11 schema tables |
| `GET http://localhost:4200/` | **200 OK**; Angular development app served its entry page |

Per the requested scope, no login, browser navigation, ticket mutation, or role-flow smoke tests were started. This report does not claim live cross-role HTTP 401/403 behavior or browser ticket workflows were verified.

**Phase 14 is complete:** automated regression, production compilation, API/database health, and frontend endpoint readiness all passed. The release-candidate assessment is based on these checks; full browser workflow testing was not part of this phase run. The broader Angular component/E2E coverage gap tracked as `DEF-QA-02` remains documented.

## 5. Sign-off

| Sign-off field | Entry |
|---|---|
| QA owner | |
| Product/engineering reviewer | |
| Date | |
| Live smoke test | Not run (outside the selected phase scope) |
| Release decision / notes | Phase 14 checks passed; see scope above |
