# Requirements Traceability Matrix (RTM)

> **Project:** IT Help Desk Ticketing System
> **Status:** Covers **Sprint 1 (Phases 0–2)**, **Sprint 2 (Phases 3–7)**, and the latest **Phase 11–13 integration, notification, admin, and performance QA evidence**.
> **Verification Baseline (2026-12-12):** `HelpDesk.UnitTests` (**48/48 passed**), Angular Vitest suite (**31/31 passed** across **13 spec files**). The k6 spike p99 threshold remains a performance follow-up.

---

## 1. Sprint 1 Traceability Matrix (Phases 0–2 | Milestone M1 — Authentication & User Access)

| Req ID | Phase | Requirement / Story | Implementation Mapping | Verification Evidence (Tests / Checks) | Sprint 1 Status |
|---|---|---|---|---|---|
| **REQ-S1-001** | Phase 0 – Setup | Solution structure, EF Core SQL Server schema, and local API configuration | `HelpDesk.Domain`, `HelpDesk.Application`, `HelpDesk.Infrastructure`, `HelpDesk.Api`, `database/schema.sql`, `appsettings.Development.json` | `dotnet build` & `dotnet test` clean; `GET /api/health` (`HealthController`) | **PASS** (100% Automated Build + Health API) |
| **REQ-S1-002** | Phase 0 – Setup | Angular SPA setup, routing skeleton, shared layout, and dev environment config | `frontend/src/app/app.routes.ts`, `MainLayoutComponent`, `environment.development.ts` | `app.spec.ts` (1 test passed); `ng test` build bundle passes | **PASS** |
| **REQ-S1-003** | Phase 1 – Auth | Password hashing and verification using secure salting/hashing | `PasswordHasherService` | `PasswordHasherServiceTests`: `HashAndVerifyPassword_WithMatchingPassword_ReturnsTrue`, `VerifyPassword_WithWrongPassword_ReturnsFalse` (2/2 passed) | **PASS** |
| **REQ-S1-004** | Phase 1 – Auth | JWT token generation with identity/role claims and minimum secret length guard | `JwtTokenService`, `Program.cs` (`Jwt:SecretKey` >= 32 chars) | `JwtTokenServiceTests`: `GenerateAccessToken_ContainsExpectedIdentityAndRoleClaims`, `GenerateAccessToken_ThrowsWhenSecretKeyIsTooShort` (2/2 passed) | **PASS** |
| **REQ-S1-005** | Phase 1 – Auth | User login, wrong-password denial, inactive-user blocking, profile fetch (`/api/auth/me`), and logout (`/api/auth/logout`) | `AuthController`, `AuthService` | `AuthServiceTests` (4/4 passed): valid login + `LastLogin` update, wrong password fails, inactive user fails, `/me` returns profile | **PASS** |
| **REQ-S1-006** | Phase 1 – Auth | Frontend login flow, token storage (`localStorage`), HTTP Bearer interceptor, protected routes (`authGuard`, `guestGuard`, `roleGuard`), and logout | `AuthService` (Angular), `authInterceptor`, `auth.guard.ts`, `LoginComponent` | `auth.service.spec.ts` (2/2 passed), `auth.interceptor.spec.ts` (2/2 passed), `auth.guard.spec.ts` (2/2 passed); LoginComponent DOM UI verified manually | **PASS** (Unit Services/Guards Automated; Form UI Manual) |
| **REQ-S1-007** | Phase 2 – Users & Roles | Role lookup (`Employee`, `SupportTeam`, `ReportingHead`, `Admin`) and Department management with `ReportingHead` assignment validation | `RolesController`, `DepartmentsController`, `DepartmentService`, `RoleConfiguration`, `DepartmentConfiguration` | `DepartmentServiceTests` (2/2 passed): `CreateDepartmentAsync_WithReportingHead_Succeeds`, `CreateDepartmentAsync_WithNonReportingHeadUser_FailsValidation` | **PASS** |
| **REQ-S1-008** | Phase 2 – Users & Roles | Admin user CRUD, duplicate email conflict check, password reset, active/inactive toggle, and self-deactivation guard; auto-creation of `SupportProfile` for `SupportTeam` | `UsersController`, `UserManagementService`, `UserManagementService` (Angular) | `UserManagementServiceTests`: `CreateUserAsync_SupportTeam_CreatesUserAndSupportProfile`, `CreateUserAsync_DuplicateEmail_ReturnsConflict`, `UpdateUserStatusAsync_SelfDeactivation_Fails`; `user-management.service.spec.ts` (2/2 passed) | **PASS** |
| **REQ-S1-009** | Phase 2 – Users & Roles | Role-scoped user visibility (`ReportingHead` restricted to own department) and Admin UI / role-based route protection | `UserManagementService`, `Program.cs` (`AdminOnly`, `ReportingHeadOrAdmin`, `SupportOrAdmin`), `UserManagementComponent`, `TeamDirectoryComponent` | `UserManagementServiceTests`: `GetUsersAsync_ReportingHead_OnlySeesOwnDepartment`; `app.routes.ts` `roleGuard` config; component UI checked manually (see `DEF-QA-02`) | **PASS** |

**Sprint 1 Summary:** **9 / 9 requirements PASSED** (14/14 backend Sprint 1 unit tests passed; 9/9 Sprint 1 frontend spec tests in `app.spec.ts`, `auth.service.spec.ts`, `auth.guard.spec.ts`, `auth.interceptor.spec.ts`, `user-management.service.spec.ts` passed).

---

## 2. Sprint 2 Traceability Matrix (Phases 3–7)

| Req ID | Phase | Requirement / Story | Implementation Mapping | Verification Evidence (Tests / Checks) | Sprint 2 Status |
|---|---|---|---|---|---|
| **REQ-S2-001** | Phase 3 – Ticket Creation | Employee/authenticated user creates ticket (`POST /api/tickets`), sequence-based ID (`TKT-YYYY-01001+`), category/priority validation | `TicketsController.Create`, `TicketService`, `ITicketNumberGenerator` (`SqlTicketNumberGenerator`), `dbo.TicketNumberSeq`, `CreateTicketComponent` | `TicketCreationServiceTests` (`3/3` passed: ticket number & audit log, auto-assign on create, validation & inactive dept errors) + live SQL Server smoke test (`DEF-QA-01` closed; UI fixes `DEF-FE-02..04` closed in `dde66ca`) | **PASS** |
| **REQ-S2-002** | Phase 4 – Attachments | File upload (`POST /api/tickets/{ticketId}/attachments`), extension whitelist, 10 MB size check, max 5 files/ticket, storage under `Storage/Attachments`, download, delete, and audit logging | `TicketAttachmentsController`, `TicketAttachmentService`, `attachment.utils.ts`, `ticket.service.ts` | `TicketAttachmentServiceTests` (5/5 passed): upload/download + audit log, extension/oversize validation, max files per ticket, access checks, delete + audit log; `ticket.service.spec.ts` (upload/download/delete specs) & `attachment.utils.spec.ts` (2/2 passed) | **PASS** |
| **REQ-S2-003** | Phase 4 – Attachments | Cross-role attachment access control (creator allowed, other employee denied, `ReportingHead` read-only for department) | `TicketAttachmentService` | `TicketAttachmentServiceTests`: `AccessChecks_OtherEmployeeDenied_ReportingHeadCanReadOnly` | **PASS** |
| **REQ-S2-004** | Phase 5 – Ticket Viewing | Ticket list & detail APIs (`GET /api/tickets`, `GET /api/tickets/{id}`), search, status/priority filtering, sorting, pagination, and role visibility scoping + internal comment privacy | `TicketsController`, `TicketViewingService`, `TicketListComponent`, `TicketDetailComponent` | `TicketViewingServiceTests` (3/3 passed): role visibility scopes, search/filters/sorting/pagination, internal comments hidden from `Employee`; `ticket.service.spec.ts` filter/detail specs passed | **PASS** |
| **REQ-S2-005** | Phase 6 – Ticket Workflow | Lifecycle status transitions (`Open` -> `InProgress` -> `Resolved` -> `Closed`, `Resolved` -> `Reopened`), invalid transition rejection, role/assignee permissions, ticket update & comments with audit logs | `TicketsController` (`PUT`, `PATCH status`, `resolve`, `reopen`, `close`, `comments`), `TicketWorkflowService` | `TicketWorkflowServiceTests` (4/4 passed): full lifecycle, invalid transition rejection, permission checks (`Employee` cannot resolve, unassigned support denied), audit log creation; `ticket.service.spec.ts` workflow spec passed | **PASS** |
| **REQ-S2-006** | Phase 7 – Assignment Eligibility | Support availability toggle, active workload calculation, system/member capacity settings (`MaxActiveTickets`, `DefaultSupportCapacity`, `AutoAssignmentEnabled`), and eligible-member evaluation | `SupportController` (`GET /api/support`, `/eligible`, `/me`, `PATCH /me/availability`, `PUT /members/{userId}`, `PUT /settings`), `SupportEligibilityService`, `SupportCapacityComponent` | `SupportEligibilityServiceTests` (3/3 passed): overview/candidate evaluation, availability toggle, disabling `AutoAssignmentEnabled` clears eligible candidates; `support.service.spec.ts` (3/3 passed) | **PASS** |

> **Out-of-Sprint Note:** Phase 8 (`Priority Queue & Auto Assignment`) is also present in the repository (`GET /api/support/queue`, `POST /api/support/queue/process`, and `TicketAssignmentServiceTests` — 3/3 passed), providing extra regression assurance alongside Sprint 2 deliverables.

---

## 3. Phase 11–13 and Supplemental Performance QA Traceability

| Req ID | Phase | Requirement / Story | Implementation Mapping | Verification Evidence (Tests / Checks) | Status |
|---|---|---|---|---|---|
| **REQ-S11-001** | Phase 11 – Admin Dashboard | Admin views aggregate ticket/user/department/capacity data and reads/updates system configuration with validation | `AdminController`, `AdminService`, `AdminDashboardComponent`, `AdminSettingsComponent`, Angular `AdminService` | `AdminServiceTests` (2/2); `admin.service.spec.ts` (2/2); live Admin dashboard/settings/user-list GET endpoints returned HTTP 200 | **PASS** |
| **REQ-S12-001** | Phase 12 – Notifications | Ticket lifecycle events create role-appropriate notifications; users can list and mark their own notifications read | `NotificationsController`, `NotificationService`, ticket lifecycle notification hooks, notification indicator/list | `NotificationServiceTests` (2/2: lifecycle events/internal-note privacy and read ownership); `notification.service.spec.ts` (2/2); live authenticated notification-list GET returned HTTP 200 | **PASS** |
| **REQ-S13-001** | Phase 13 – Integration & QA | Integrated API routing, authentication/role access, request validation, and responsive Employee workflows are checked across backend and frontend | API controllers/services; Angular Dashboard, Tickets, New Ticket, Notifications, and shared layout | Live API checks: health, login/profile, ticket/notification reads, Admin/Support/Reporting Head GET routes, anonymous 401, Employee/Admin 403, invalid ticket 400. Browser: four Employee routes at 320/390/768/1280 px; responsive fix tracked as `DEF-FE-10`. Current automated suites: 48 backend + 31 frontend tests passed. See `PHASE_13_INTEGRATION_QA_REPORT.md`. | **PASS with follow-ups** |
| **QA-PERF-001** | Performance QA (supplemental) | Assess authenticated ticket-list latency and error rate under load, stress, spike, and soak VU profiles | `tests/performance/k6/helpdesk.js`; `PERFORMANCE_TESTING_K6.md` runbook | k6 results: load, stress, and soak met HTTP/p95/p99 thresholds; spike p99 was 1.27 s against <1.00 s. All four had 0% HTTP failures and 100% checks. Soak maximum was 10.03 s. Detailed evidence: `PERFORMANCE_TEST_REPORT.md`. | **FOLLOW-UP: investigate tail latency** |

### Performance thresholds and results

| Metric | Target | Load | Stress | Spike | Soak |
|---|---:|---:|---:|---:|---:|
| Ticket-list HTTP failure rate | `< 1%` | 0% Pass | 0% Pass | 0% Pass | 0% Pass |
| Ticket-list p95 | `< 500 ms` | 131.75 ms Pass | 298.05 ms Pass | 146.55 ms Pass | 260.24 ms Pass |
| Ticket-list p99 | `< 1,000 ms` | 608.75 ms Pass | 553.41 ms Pass | **1.27 s Fail** | 800.55 ms Pass |
| Functional checks | 100% passed | Pass | Pass | Pass | Pass |

**Performance assessment:** The spike's p99 and the soak's 10.03-second maximum are observed long-tail latency symptoms. No specific API or SQL Server root cause was confirmed because resource/query telemetry and exact run dataset metadata were not captured. The overall performance objective remains open pending investigation; do not interpret this as production capacity certification.
