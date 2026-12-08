# Sprint 1 Test Summary Report (Milestone M1)

> **Milestone:** M1 – Authentication & User Access (27–30 Nov)  
> **Scope:** Phase 0 (`Setup`), Phase 1 (`Authentication`), Phase 2 (`Users & Roles`)  
> **Latest Verification Run:** `2026-12-08`  
> **Overall Status / Recommendation:** **PASS — Recommended for M1 Sign-Off**

---

## 1. Test Scope

Sprint 1 QA validated the foundational architecture, authentication pipeline, authorization boundaries, and user/department administration:
- **Phase 0 – Setup:** Clean .NET 10 layered backend (`Domain`, `Application`, `Infrastructure`, `Api`), EF Core SQL Server schema (`HelpDeskDb`), `GET /api/health`, Angular routing shell (`MainLayoutComponent`), and dev environment configuration.
- **Phase 1 – Authentication:** Salted password hashing (`PasswordHasherService`), JWT generation/validation (`JwtTokenService`), login/me/logout endpoints (`AuthController`), Angular `AuthService`, HTTP `authInterceptor`, `authGuard` / `guestGuard` / `roleGuard`, and logout session clearing.
- **Phase 2 – Users & Roles:** Seeded roles (`Employee`, `SupportTeam`, `ReportingHead`, `Admin`), department management & `ReportingHead` assignment rules (`DepartmentsController`), user CRUD, duplicate email conflict handling, password reset, self-deactivation protection, `SupportProfile` auto-creation, and `ReportingHead` department-scoped visibility.

**Out of Scope for M1:** Ticket creation, attachments, viewing, lifecycle workflow, and assignment eligibility (covered under Week 2 / Sprint 2).

---

## 2. Test Execution Results

All Sprint 1 automated checks were re-executed on `2026-12-08` as part of the full regression suite with **0 failures** and **0 skipped tests**:

### 2.1 Backend Unit Tests (`dotnet test --no-build` on `HelpDesk.UnitTests.dll`)
Full suite result: **32 passed, 0 failed, 0 skipped (14s)** — Sprint 1 portion (**14/14 passed**):

| Test Class | Phase | Passed | Failed | Skipped | Verified Scenarios |
|---|---|---:|---:|---:|---|
| `PasswordHasherServiceTests` | Phase 1 | 2 | 0 | 0 | Hash & verify match; wrong password rejection |
| `JwtTokenServiceTests` | Phase 1 | 2 | 0 | 0 | Identity/role claims; short secret key exception guard |
| `AuthServiceTests` | Phase 1 | 4 | 0 | 0 | Valid login + `LastLogin` update; wrong password fail; inactive user fail; `/me` profile |
| `UserManagementServiceTests` | Phase 2 | 4 | 0 | 0 | `SupportTeam` + `SupportProfile` creation; duplicate email conflict; `ReportingHead` dept filter; self-deactivation fail |
| `DepartmentServiceTests` | Phase 2 | 2 | 0 | 0 | Create department with `ReportingHead`; reject non-`ReportingHead` user |
| **Sprint 1 Backend Subtotal** | — | **14** | **0** | **0** | — |

### 2.2 Frontend Unit Tests (`npx ng test --watch=false` via Vitest)
Full suite result: **8 files passed, 20 tests passed, 0 failed** — Sprint 1 portion (**5 files, 9/9 tests passed**):

| Spec File | Phase | Passed | Failed | Verified Scope |
|---|---|---:|---:|---|
| `src/app/app.spec.ts` | Phase 0 | 1 | 0 | Root `App` shell instantiation |
| `src/app/core/services/auth.service.spec.ts` | Phase 1 | 2 | 0 | Login session persistence & current user state; logout + `localStorage` clear + `/login` redirect |
| `src/app/core/guards/auth.guard.spec.ts` | Phase 1 | 2 | 0 | Route protection (`authGuard`, `guestGuard`, `roleGuard`) |
| `src/app/core/interceptors/auth.interceptor.spec.ts` | Phase 1 | 2 | 0 | Bearer token attachment on API requests |
| `src/app/core/services/user-management.service.spec.ts` | Phase 2 | 2 | 0 | User/role/department admin HTTP service calls |
| **Sprint 1 Frontend Subtotal** | — | **9** | **0** | — |

---

## 3. Defects Summary (Sprint 1 Scope)

| Severity | Found | Closed | Open | Notes |
|---|---:|---:|---:|---|
| **Critical** | 0 | 0 | 0 | No runtime crashes or auth bypasses observed |
| **High** | 2 | 2 | 0 | `DEF-BE-01` (OpenApi NuGet downgrade conflict) & `DEF-BE-02` (EF design-time `ConfigurationBuilder` compile error) — resolved in Phase 0 |
| **Medium** | 1 | 1 | 0 | `DEF-BE-03` (LINQ `ToDto` helper replaced with `Expression` projection in `UserManagementService`) — resolved in Phase 2 |
| **Low** | 1 | 0 | 1 | `DEF-QA-02` (Angular component DOM specs not yet automated; service/guard/interceptor layer automated) |

---

## 4. Coverage & Traceability

- **Requirements Traceability (`RTM.md`):** **9 / 9** Sprint 1 requirements (`REQ-S1-001` through `REQ-S1-009`) verified and marked **PASS**.
- **Role & Seed Readiness (`TEST_DATA_PLAN.md`):** All 4 development roles (`Admin`, `SupportTeam`, `ReportingHead`, `Employee`) and 5 departments (`IT`, `ENG`, `HR`, `FIN`, `OPS`) seeded cleanly via `DatabaseSeeder` and EF configurations.

---

## 5. Open Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| **Manual UI component validation (`DEF-QA-02`)** | Visual layout regressions in `LoginComponent`, `UserManagementComponent`, or `TeamDirectoryComponent` would not be caught by service specs alone. | Perform manual pre-release UI smoke checks per `ENVIRONMENT_READINESS_CHECKLIST.md`; schedule component/E2E tests in hardening. |
| **Development JWT key in `appsettings.Development.json`** | Dev secret (`LOCAL_DEV_ONLY_...`) must never be reused in staging/production. | Override `Jwt__SecretKey` via environment variables / secret manager outside Development (`Program.cs` enforces >= 32 chars). |

---

## 6. Final Recommendation

**GO / APPROVED FOR MILESTONE M1.**  
Authentication, JWT security, role-based access control, and user/department administration meet all M1 functional criteria with **100% pass rate across all 23 Sprint 1 automated tests** and **zero open High/Critical defects**.
