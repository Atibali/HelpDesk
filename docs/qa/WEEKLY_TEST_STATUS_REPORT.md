# Weekly Test Status Report

> **Reporting Period:** Week 1 (Sprint 1: 27–30 Nov), Week 2 (Sprint 2: 1–5 Dec), and Week 3 (8–12 Dec; latest verification `2026-12-12`)
> **Project:** IT Help Desk Ticketing System
> **Overall Program Health:** **AMBER** (Current automated suites pass and Phase 13 integration checks passed; spike p99 exceeded its target and needs investigation before performance sign-off.)

---

## 1. Executive Summary

- **Week 1 (Sprint 1 — Milestone M1: Phases 0–2)** is **100% Complete & Signed Off (`PASS`)**. All 9 Sprint 1 requirements (`REQ-S1-001`..`REQ-S1-009`) passed verification, and all 3 build/EF defects discovered during setup and user CRUD (`DEF-BE-01`, `DEF-BE-02`, `DEF-BE-03`) are closed.
- **Week 2 (Sprint 2 — Phases 3–7)** engineering deliverables are implemented and verified against the latest build (**37/37 backend unit tests** and **21/21 frontend unit tests** passing with **0 failures**). **`DEF-QA-01`** has been resolved via `ITicketNumberGenerator` extraction and `TicketCreationServiceTests` (`3/3`), and commit `dde66ca` UI fixes (`DEF-FE-02..04`) are verified in the triage log.
- **Pre-Cycle QA Governance Package Completed:** `ENVIRONMENT_READINESS_CHECKLIST.md`, `TEST_DATA_PLAN.md`, `RTM.md`, `DEFECT_TRIAGE_LOG.md`, and `SPRINT_1_TEST_SUMMARY_REPORT.md` are archived under `docs/archive/qa/`.
- **Week 3 (Phases 11–13; verified `2026-12-12`):** Admin, notification, and integration checks are recorded in the RTM. Latest automated regression passed (**48/48 backend**, **31/31 frontend**); live API role/read/validation checks passed. Responsive overflow found in browser QA was fixed and verified.
- **Performance status:** k6 load, stress, and soak met configured thresholds; the spike missed p99 (**1.27 s vs <1.00 s**). A soak request reached **10.03 s maximum** despite passing p95/p99. See the [Performance Test Report](PERFORMANCE_TEST_REPORT.md); overall program health remains **AMBER** pending investigation.

---

## 2. Phase-by-Phase Execution Status

| Sprint / Week | Phase | Scope | Verification Method | Status | Open Issues |
|---|---|---|---|---|---|
| **Week 1 / S1** | Phase 0 – Setup | Solution structure, EF schema, `/api/health`, Angular router shell | Build + `app.spec.ts` (1/1) + Health check | **PASS** | — |
| **Week 1 / S1** | Phase 1 – Authentication | Login/logout, BCrypt/hasher, JWT tokens, guards, interceptor | Backend (`8/8`) + Frontend (`6/6`) + UI smoke | **PASS** | `DEF-QA-02` (Low) |
| **Week 1 / S1** | Phase 2 – Users & Roles | User CRUD, roles, departments, `ReportingHead` scoping, self-disable guard | Backend (`6/6`) + Frontend (`2/2`) + UI smoke | **PASS** | `DEF-QA-02` (Low) |
| **Week 2 / S2** | Phase 3 – Ticket Creation | `POST /api/tickets`, `TKT-1001+` sequence IDs, validation, create form | `TicketCreationServiceTests` (`3/3`) + Live SQL Server smoke | **PASS** | — |
| **Week 2 / S2** | Phase 4 – Attachments | Upload/download/delete, extension & size limits, max 5 files, role checks | Backend (`5/5`) + Frontend (`5/5` across `ticket.service` & `attachment.utils`) | **PASS** | — |
| **Week 2 / S2** | Phase 5 – Ticket Viewing | List/detail APIs, role scoping, search/filters/sort/pagination, internal comment privacy | Backend (`3/3`) + Frontend (`ticket.service.spec.ts`) | **PASS** | — |
| **Week 2 / S2** | Phase 6 – Ticket Workflow | Transitions (`Open`->`InProgress`->`Resolved`->`Closed`/`Reopened`), permissions, audit logs | Backend (`4/4`) + Frontend (`ticket.service.spec.ts`) | **PASS** | — |
| **Week 2 / S2** | Phase 7 – Assignment Eligibility | Support availability, workload count, capacity settings, eligible candidates | Backend (`3/3`) + Frontend (`support.service.spec.ts` `3/3`) | **PASS** | — |
| _Post-S2 (Repo)_ | _Phase 8 – Auto Assignment_ | _Priority queue, auto-assignment, waiting queue, capacity-free reassignment_ | _Backend (`TicketAssignmentServiceTests` `3/3`)_ | _PASS (Extra Coverage)_ | — |
| **Week 3 / S3** | Phase 11 – Admin Dashboard | Admin overview, aggregate system statistics, and configuration screens | Backend `AdminServiceTests` (`2`) + frontend `AdminService` specs + live Admin dashboard/settings/user-list GET checks | **PASS** | Production bundle/style budget warnings (non-blocking) |
| **Week 3 / S3** | Phase 12 – Notifications | Ticket lifecycle notifications, list/unread state, mark-read ownership, UI indicator | Backend `NotificationServiceTests` (`2`) + frontend `NotificationService` specs + live notification-list API check | **PASS** | — |
| **Week 3 / S3** | Phase 13 – Integration & QA | Authenticated API integration, role authorization, validation, employee UI and responsive QA | Live role/API checks; 48 backend + 31 frontend tests; browser checks on 4 routes and 4 viewport widths | **PASS with follow-ups** | `DEF-QA-02`; see separate performance status |
| **Week 3 / S3** | Performance QA (supplemental) | Load, stress, spike, and soak for authenticated ticket-list API | k6 v2.4.0; endpoint-scoped HTTP, p95/p99 thresholds and functional checks | **FOLLOW-UP REQUIRED** | Spike p99 failed; soak maximum response 10.03 s |

---

## 3. Historical Automated Test Metrics (`2026-12-08` Run)

| Suite | Command Executed | Total | Passed | Failed | Skipped | Duration |
|---|---|---:|---:|---:|---:|---:|
| **Backend (`HelpDesk.UnitTests`)** | `dotnet test` | 37 | 37 | 0 | 0 | 4 s |
| **Frontend (Angular / Vitest)** | `npx ng test --watch=false` | 21 (8 files) | 21 | 0 | 0 | 20.65 s |
| **Combined Automated Total** | — | **58** | **58** | **0** | **0** | **24.65 s** |

### 3.1 Latest Automated Test Metrics (`2026-12-12` Run)

| Suite | Command | Test files / projects | Passed | Failed | Skipped | Result |
|---|---|---:|---:|---:|---:|---|
| Backend (`HelpDesk.UnitTests`) | `dotnet test backend\HelpDesk.slnx --no-restore` | 1 | 48 | 0 | 0 | **PASS** |
| Frontend (Angular / Vitest) | `npm test -- --watch=false` from `frontend\` | 13 | 31 | 0 | 0 | **PASS** |
| Combined automated total | — | — | **79** | **0** | **0** | **PASS** |
| Frontend production build | `npm run build` from `frontend\` | — | — | — | — | **PASS with budget warnings** |

The test/build commands used the current worktree, which contained two pre-existing uncommitted backend changes. The test results verify that combined worktree, not a clean checkout of the recorded baseline revision.

---

## 4. Defect & Coverage Snapshot

- **Previously resolved defects (through `2026-12-08`, 9 closed):**
  - Backend (`4` closed): `DEF-BE-01` (OpenApi NuGet conflict), `DEF-BE-02` (Design-time EF factory deps), `DEF-BE-03` (LINQ projection expression), `DEF-BE-04` (missing `using` in Phase 7 tests).
  - Frontend (`4` closed): `DEF-FE-01` (relative import depth in `SupportCapacityComponent`), `DEF-FE-02` (streamlined create-ticket success/attachment view in `dde66ca`), `DEF-FE-03` (exact nav route matching on `/tickets` vs `/tickets/new` in `dde66ca`), `DEF-FE-04` (sidebar `Sign Out` footer visibility fix in `dde66ca`).
  - QA (`1` closed): `DEF-QA-01` (abstracted `ITicketNumberGenerator` and added `TicketCreationServiceTests` `3/3`).
- **Additional Phase 13 resolution (`2026-12-12`):**
  - `DEF-FE-10` (**Medium / P2, Closed**): fixed mobile horizontal overflow in the shared header and notifications; verified at 320, 390, 768, and 1280 px across Dashboard, Tickets, New Ticket, and Notifications.
- **Active Open QA Backlog (0 Open):**
  - `DEF-QA-02` (**Low, Closed — `2026-12-19`**): Added Vitest component specs for `LoginComponent` (`3/3`), `SupportDashboardComponent` (`2/2`), and `UserManagementComponent` (`2/2`). Full frontend Vitest suite passes **`53/53`** across **`23`** spec files.
- **Performance follow-up:** Spike p99 is above threshold; the soak run included a 10.03 s maximum response. The cause is not attributable to API vs SQL Server because host/query telemetry was not collected. See [PERFORMANCE_TEST_REPORT.md](PERFORMANCE_TEST_REPORT.md).

---

## 5. Next Cycle Plan

1. **Investigate the performance follow-up:** rerun spike/soak with a recorded build and representative data while collecting API and SQL Server CPU, memory, query-duration, connection-pool, and request-trace telemetry.
2. **Maintain automated UI coverage (`DEF-QA-02` Closed):** keep component specs updated as new workflows are added and pair with browser E2E smoke runs during release hardening.
3. **Keep the performance thresholds unchanged** until the service objective is reviewed; archive a `--summary-export` JSON with each future k6 run.
