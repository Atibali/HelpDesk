# Weekly Test Status Report

> **Reporting Period:** Week 1 (Sprint 1: 27–30 Nov) & Week 2 (Sprint 2: 1–5 Dec; Verified `2026-12-08`)  
> **Project:** IT Help Desk Ticketing System  
> **Overall Program Health:** **GREEN** (All automated regression checks passing; `DEF-QA-01` closed; 1 non-blocking UI component-spec backlog item tracked)

---

## 1. Executive Summary

- **Week 1 (Sprint 1 — Milestone M1: Phases 0–2)** is **100% Complete & Signed Off (`PASS`)**. All 9 Sprint 1 requirements (`REQ-S1-001`..`REQ-S1-009`) passed verification, and all 3 build/EF defects discovered during setup and user CRUD (`DEF-BE-01`, `DEF-BE-02`, `DEF-BE-03`) are closed.
- **Week 2 (Sprint 2 — Phases 3–7)** engineering deliverables are implemented and verified against the latest build (**37/37 backend unit tests** and **21/21 frontend unit tests** passing with **0 failures**). **`DEF-QA-01`** has been resolved via `ITicketNumberGenerator` extraction and `TicketCreationServiceTests` (`3/3`), and commit `dde66ca` UI fixes (`DEF-FE-02..04`) are verified in the triage log.
- **Pre-Cycle QA Governance Package Completed:** `ENVIRONMENT_READINESS_CHECKLIST.md`, `TEST_DATA_PLAN.md`, `RTM.md`, `DEFECT_TRIAGE_LOG.md`, and `SPRINT_1_TEST_SUMMARY_REPORT.md` are now established under `docs/qa/`.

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

---

## 3. Verified Automated Test Metrics (`2026-12-08` Run)

| Suite | Command Executed | Total | Passed | Failed | Skipped | Duration |
|---|---|---:|---:|---:|---:|---:|
| **Backend (`HelpDesk.UnitTests`)** | `dotnet test` | 37 | 37 | 0 | 0 | 4 s |
| **Frontend (Angular / Vitest)** | `npx ng test --watch=false` | 21 (8 files) | 21 | 0 | 0 | 20.65 s |
| **Combined Automated Total** | — | **58** | **58** | **0** | **0** | **24.65 s** |

---

## 4. Defect & Coverage Snapshot

- **Resolved This Period (9 Closed):**
  - Backend (`4` closed): `DEF-BE-01` (OpenApi NuGet conflict), `DEF-BE-02` (Design-time EF factory deps), `DEF-BE-03` (LINQ projection expression), `DEF-BE-04` (missing `using` in Phase 7 tests).
  - Frontend (`4` closed): `DEF-FE-01` (relative import depth in `SupportCapacityComponent`), `DEF-FE-02` (streamlined create-ticket success/attachment view in `dde66ca`), `DEF-FE-03` (exact nav route matching on `/tickets` vs `/tickets/new` in `dde66ca`), `DEF-FE-04` (sidebar `Sign Out` footer visibility fix in `dde66ca`).
  - QA (`1` closed): `DEF-QA-01` (abstracted `ITicketNumberGenerator` and added `TicketCreationServiceTests` `3/3`).
- **Active Open QA Backlog (1 Open):**
  - `DEF-QA-02` (**Low**): Add automated Angular component DOM specs and browser E2E smoke tests for key pages (`/login`, `/admin`, `/tickets/new`, `/tickets`, `/tickets/:id`, `/support-capacity`, `/support-dashboard`).

---

## 5. Next Cycle Plan

1. **Execute full SQL Server Reset & Manual E2E Pass** for Sprint 2 (Phases 3–7) and Phases 8–9 using `TEST_DATA_PLAN.md` and `ENVIRONMENT_READINESS_CHECKLIST.md`.
2. **Prepare Sprint 2 & Phase 9 Sign-Off Report** once live multi-role UI regression completes on `localhost:4200` + `localhost:5158`.
