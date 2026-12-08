# Defect Triage Log (By Team)

> **Scope:** Tracks build, UI, integration, and test-coverage defects identified across **Sprint 1 (Phases 0–2)** and **Sprint 2 (Phases 3–7)**, triaged by owning team.  
> **Severity Scale:** `Critical` (blocker/crash) · `High` (core flow broken) · `Medium` (non-blocking/partial workaround) · `Low` (minor/coverage gap).

---

## 1. Triage Summary by Team & Severity

| Team | Total Logged | Closed | Open | Critical | High | Medium | Low |
|---|---:|---:|---:|---:|---:|---:|---:|
| **Backend Team** | 4 | 4 | 0 | 0 | 2 | 1 | 1 |
| **Frontend Team** | 4 | 4 | 0 | 0 | 2 | 1 | 1 |
| **QA & Test Automation Team** | 2 | 1 | 1 | 0 | 0 | 1 | 1 |
| **Total** | **10** | **9** | **1** | **0** | **4** | **3** | **3** |

---

## 2. Backend Team Defect Log

| Defect ID | Phase | Severity | Priority | Status | Component / Area | Summary & Root Cause | Resolution & Verification |
|---|---|---|---|---|---|---|---|
| **DEF-BE-01** | Phase 0 | High | P1 | **Closed** | `HelpDesk.Api.csproj` / NuGet | **Package version downgrade conflict (`NU1107`)** between `Swashbuckle.AspNetCore 11.0.1` and `Microsoft.AspNetCore.OpenApi 10.0.15` over `Microsoft.OpenApi`. | Removed conflicting `Microsoft.AspNetCore.OpenApi` reference; verified clean `dotnet build` and Swagger UI load in `Program.cs`. |
| **DEF-BE-02** | Phase 0 | High | P1 | **Closed** | `HelpDeskDbContextFactory` | **EF design-time factory compile error (`CS0246`)** because `ConfigurationBuilder` extensions were missing from `HelpDesk.Infrastructure`. | Added `Microsoft.Extensions.Configuration.Json` and `Microsoft.Extensions.Configuration.EnvironmentVariables`; verified EF migrations and `dotnet ef database update`. |
| **DEF-BE-03** | Phase 2 | Medium | P2 | **Closed** | `UserManagementService` / EF Core LINQ | **EF Core query translation failure risk** from invoking a C# `ToDto(u)` helper inside `.Select(...)`. | Refactored projection to `Expression<Func<User, UserListItemDto>> UserProjection` so EF Core translates columns directly to SQL; verified via `UserManagementServiceTests` (`4/4` passing). |
| **DEF-BE-04** | Phase 7 | Low | P3 | **Closed** | `SupportEligibilityServiceTests` | **Test project build failure (`CS0103`)** due to missing `using HelpDesk.Application.Common.Models;` for `ServiceErrorType`. | Added missing namespace import in `SupportEligibilityServiceTests`; verified `dotnet test` passes. |

---

## 3. Frontend Team Defect Log

| Defect ID | Phase | Severity | Priority | Status | Component / Area | Summary & Root Cause | Resolution & Verification |
|---|---|---|---|---|---|---|---|
| **DEF-FE-01** | Phase 7 | High | P1 | **Closed** | `SupportCapacityComponent` (`features/support/`) | **TypeScript compile failure (`TS2307`)** caused by incorrect three-level relative imports (`../../../core/...`) instead of two levels (`../../core/...`). | Fixed relative import paths to `../../core/...`; verified Angular build bundle and Vitest suite pass. |
| **DEF-FE-02** | Phase 3 (Fix post-P6) | Low | P3 | **Closed** | `CreateTicketComponent` (`create-ticket.component.*`) | **Ticket attachment preview and success view layout cluttered after creation.** Post-submit success panel rendered redundant status/category/priority rows and embedded `<app-ticket-attachments>` preview card. | Removed redundant `<app-ticket-attachments>` preview and duplicate detail rows from `create-ticket.component.html`/`.ts`, and compacted `.success-card` styling in commit `dde66ca` (`dde66cada80f4f0452bb86cb56048c73d5b566a1`). |
| **DEF-FE-03** | Phase 3 (Fix post-P6) | Medium | P2 | **Closed** | `MainLayoutComponent` (`main-layout.component.html`) | **Navigation tab switch active-state bug between `/tickets` and `/tickets/new`.** Default prefix matching in `routerLinkActive="active"` highlighted both **Tickets** and **New Ticket** tabs simultaneously on `/tickets/new`. | Added `[routerLinkActiveOptions]="{ exact: true }"` to `.nav-link` in `main-layout.component.html` in commit `dde66ca` (`dde66cada80f4f0452bb86cb56048c73d5b566a1`). |
| **DEF-FE-04** | Phase 3 (Fix post-P6) | High | P1 | **Closed** | `MainLayoutComponent` (`main-layout.component.scss`) | **Sign Out / Logout button pushed below fold (missing from viewport) on `/tickets/new`.** `.nav-list` used `flex: 1;` inside the full-height `.shell` grid, pushing `.sidebar-footer` down to the bottom of long pages. | Removed `flex: 1;` from `.nav-list` in `main-layout.component.scss` so `.sidebar-footer` and **Sign Out** stay anchored immediately below the nav menu (commit `dde66ca`). |

---

## 4. QA & Test Automation Team Log

| Defect ID | Phase | Severity | Priority | Status | Component / Area | Summary & Impact | Resolution / Recommended Action |
|---|---|---|---|---|---|---|---|
| **DEF-QA-01** | Phase 3 | Medium | P2 | **Closed** | `TicketService.CreateTicketAsync` (`HelpDesk.Application` / `HelpDesk.Infrastructure`) | **No isolated unit test for ticket creation / ID sequence generation.** `CreateTicketAsync` previously called `sqlDbContext.Database.SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.TicketNumberSeq")` directly, failing under the EF InMemory provider in `HelpDesk.UnitTests`. | Extracted `ITicketNumberGenerator` (`SqlTicketNumberGenerator` registered in `DependencyInjection.cs`), refactored `TicketService` to depend on `ITicketNumberGenerator`, and added `TicketCreationServiceTests` (`3/3` passing covering ticket number generation, validation, inactive department checks, and auto-assignment). Full `HelpDesk.UnitTests` passes **`37/37`**. |
| **DEF-QA-02** | Phases 1–9 | Low | P3 | **Open** | Angular Component Specs (`frontend/src/app/features/**`) | **UI components lack automated Vitest DOM/component specs.** Current automated tests (`21/21` across `8` spec files) cover `App`, `AuthService`, `authGuard`, `authInterceptor`, `UserManagementService`, `TicketService`, `SupportService`, and `attachment.utils`, while interactive screens (`LoginComponent`, `UserManagementComponent`, `CreateTicketComponent`, `TicketListComponent`, `TicketDetailComponent`, `SupportCapacityComponent`, `SupportDashboardComponent`) rely on manual UI QA. | Add component unit tests (form validation, loading/error states, role button visibility) and automated E2E regression tests (e.g., Playwright) during hardening phase. |
