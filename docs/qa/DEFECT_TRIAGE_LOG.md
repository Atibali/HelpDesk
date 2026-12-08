# Defect Triage Log (By Team)

> **Scope:** Tracks build, integration, and test-coverage defects identified across **Sprint 1 (Phases 0–2)** and **Sprint 2 (Phases 3–7)**, triaged by owning team.  
> **Severity Scale:** `Critical` (blocker/crash) · `High` (core flow broken) · `Medium` (non-blocking/partial workaround) · `Low` (minor/coverage gap).

---

## 1. Triage Summary by Team & Severity

| Team | Total Logged | Closed | Open | Critical | High | Medium | Low |
|---|---:|---:|---:|---:|---:|---:|---:|
| **Backend Team** | 4 | 4 | 0 | 0 | 2 | 1 | 1 |
| **Frontend Team** | 1 | 1 | 0 | 0 | 1 | 0 | 0 |
| **QA & Test Automation Team** | 2 | 0 | 2 | 0 | 0 | 1 | 1 |
| **Total** | **7** | **5** | **2** | **0** | **3** | **2** | **2** |

---

## 2. Backend Team Defect Log

| Defect ID | Phase | Severity | Priority | Status | Component / Area | Summary & Root Cause | Resolution & Verification |
|---|---|---|---|---|---|---|---|
| **DEF-BE-01** | Phase 0 | High | P1 | **Closed** | `HelpDesk.Api.csproj` / NuGet | **Package version downgrade conflict (`NU1107`)** between `Swashbuckle.AspNetCore 11.0.1` and `Microsoft.AspNetCore.OpenApi 10.0.15` over `Microsoft.OpenApi`. | Removed conflicting `Microsoft.AspNetCore.OpenApi` reference; verified clean `dotnet build` and Swagger UI load in `Program.cs`. |
| **DEF-BE-02** | Phase 0 | High | P1 | **Closed** | `HelpDeskDbContextFactory` | **EF design-time factory compile error (`CS0246`)** because `ConfigurationBuilder` extensions were missing from `HelpDesk.Infrastructure`. | Added `Microsoft.Extensions.Configuration.Json` and `Microsoft.Extensions.Configuration.EnvironmentVariables`; verified EF migrations and `dotnet ef database update`. |
| **DEF-BE-03** | Phase 2 | Medium | P2 | **Closed** | `UserManagementService` / EF Core LINQ | **EF Core query translation failure risk** from invoking a C# `ToDto(u)` helper inside `.Select(...)`. | Refactored projection to `Expression<Func<User, UserListItemDto>> UserProjection` so EF Core translates columns directly to SQL; verified via `UserManagementServiceTests` (4/4 passing). |
| **DEF-BE-04** | Phase 7 | Low | P3 | **Closed** | `SupportEligibilityServiceTests` | **Test project build failure (`CS0103`)** due to missing `using HelpDesk.Application.Common.Models;` for `ServiceErrorType`. | Added missing namespace import in `SupportEligibilityServiceTests`; verified `dotnet test --no-build` passes (`32/32`). |

---

## 3. Frontend Team Defect Log

| Defect ID | Phase | Severity | Priority | Status | Component / Area | Summary & Root Cause | Resolution & Verification |
|---|---|---|---|---|---|---|---|
| **DEF-FE-01** | Phase 7 | High | P1 | **Closed** | `SupportCapacityComponent` (`features/support/`) | **TypeScript compile failure (`TS2307`)** caused by incorrect three-level relative imports (`../../../core/...`) instead of two levels (`../../core/...`). | Fixed relative import paths to `../../core/...`; verified Angular build bundle and Vitest suite (`8/8` files, `20/20` tests passing). |

---

## 4. QA & Test Automation Team Log (Open Coverage & Tooling Backlog)

| Defect ID | Phase | Severity | Priority | Status | Component / Area | Summary & Impact | Recommended Action & Target |
|---|---|---|---|---|---|---|---|
| **DEF-QA-01** | Phase 3 | Medium | P2 | **Open** | `TicketService.CreateTicketAsync` (`HelpDesk.Application`) | **No isolated unit test for ticket creation / ID sequence generation.** `CreateTicketAsync` uses `sqlDbContext.Database.SqlQueryRaw<int>("SELECT NEXT VALUE FOR dbo.TicketNumberSeq")`, which cannot execute against the EF InMemory provider used by `HelpDesk.UnitTests`. Currently verified via live SQL Server API/UI smoke testing. | Abstract sequence generation behind an `ITicketNumberGenerator` service so `TicketService.CreateTicketAsync` validation and creation can be unit-tested without SQL Server, and add SQL Server integration tests before release. |
| **DEF-QA-02** | Phases 1–7 | Low | P3 | **Open** | Angular Component Specs (`frontend/src/app/features/**`) | **UI components lack automated Vitest DOM/component specs.** Current automated tests (`20/20`) cover `App`, `AuthService`, `authGuard`, `authInterceptor`, `UserManagementService`, `TicketService`, `SupportService`, and `attachment.utils`, while interactive screens (`LoginComponent`, `UserManagementComponent`, `CreateTicketComponent`, `TicketListComponent`, `TicketDetailComponent`, `SupportCapacityComponent`) rely on manual UI QA. | Add component unit tests (form validation, loading/error states, role button visibility) and automated E2E regression tests (e.g., Playwright) during hardening phase. |
