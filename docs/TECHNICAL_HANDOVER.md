# Technical Handover Documentation — IT Help Desk Ticketing System

**Last Updated:** 2026-12-23  
**Release Target:** `v1.0.0`

---

## 1. System Overview & Architecture

The **IT Help Desk Ticketing System** is a three-tier web application:
- **Backend:** ASP.NET Core Web API (`.NET 10`) in `backend/src/`, organized into `HelpDesk.Domain`, `HelpDesk.Application`, `HelpDesk.Infrastructure`, and `HelpDesk.Api`.
- **Frontend:** Angular 21 standalone-component SPA in `frontend/src/app/`, built with Vite/esbuild and served behind Nginx in Docker/production.
- **Database:** Microsoft SQL Server (`HelpDeskDb`), managed via EF Core code-first migrations (`backend/src/HelpDesk.Infrastructure/Persistence/Migrations/`).

For detailed layer rules, ER diagrams, and the ticket state machine, see [System Architecture](ARCHITECTURE.md).

---

## 2. Authentication, Sessions & Security

- **Session Store:** Cookie authentication backed by SQL Server (`SqlAuthenticationTicketStore`) with `HttpOnly`, `SameSite=Strict`, and `__Host-HelpDesk.Session` prefix in non-Development environments.
- **CSRF Protection:** ASP.NET Core Antiforgery (`X-CSRF-TOKEN` header + `SameSite=Strict` cookie). Nginx in Docker proxies `/api` on the same origin (`http://localhost:8080`) so cookies and antiforgery tokens remain first-party.
- **JWT & Rate Limiting:** JWT configuration (`Jwt__SecretKey` >= 32 chars) is validated at startup. `POST /api/auth/login` is protected by an IP-partitioned fixed-window rate limiter (`10` requests / `60s` by default).
- **Security Headers:** `SecurityHeadersMiddleware` sets CSP, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `Permissions-Policy`, and `Cache-Control: no-store` on `/api/*`. Kestrel `Server` header is disabled.

---

## 3. Database, Migrations & Seeding

- **Source of Truth:** EF Core migrations in `backend/src/HelpDesk.Infrastructure/Persistence/Migrations/` are the authoritative schema definition.
  > **Note:** `database/schema.sql` lags behind the latest migration (`AddSupportMemberSkillsAndCrossDeptPermission`). Always use EF Core migrations (`dotnet ef database update` or `Database__ApplyMigrationsOnStartup=true`) for schema provisioning.
- **Ticket Number Sequence:** `dbo.TicketNumberSeq` generates atomic sequential numbers (`TKT-YYYY-NNNNN`).
- **Development Seeding:** `DatabaseSeeder` runs idempotently only in `Development` to create starter roles, departments, system settings, and 4 starter accounts (`Password123!`).

---

## 4. Key Operational Behaviors

- **Auto-Assignment & Queueing:** Intake approval and capacity-freeing events (resolution, closure, support availability updates) trigger `ProcessWaitingQueueAsync` inside a serializable transaction and an in-process semaphore.
  - **Scaling caveat:** The in-process assignment semaphore coordinates requests within a single API instance. If scaling horizontally to multiple API replicas, introduce a distributed lock or single-writer queue processor.
- **Attachment Storage:** Files are stored on disk under `Storage:AttachmentsRootPath` (mounted to volume `ticket-attachments` in Docker). Ensure the production mount is backed up alongside SQL Server.
- **Data Protection Keys:** Outside `Development` and `Testing`, `HelpDesk.Api` requires `DataProtection:KeyRingPath` and `DataProtection:CertificatePath` (`.pfx`) to encrypt session/antiforgery keys at rest.

---

## 5. Configuration & Environments

All environment variables and `appsettings` keys are documented in [Environment Variables & Configuration Guide](ENVIRONMENT_VARIABLES.md).

---

## 6. Build, Test & CI/CD

- **CI Workflow:** [`.github/workflows/ci.yml`](../.github/workflows/ci.yml) runs on all branch pushes and PRs to `main`:
  - Backend: `dotnet restore`, `dotnet build --configuration Release`, `dotnet test --configuration Release`
  - Frontend: `npm ci`, `npm run build -- --configuration production`, `npm test -- --watch=false`
- **Test Suites:**
  - `.NET Unit Tests`: `dotnet test backend/HelpDesk.slnx`
  - `.NET Integration Tests`: `HelpDesk.IntegrationTests` (uses `HelpDeskAuthIntegrationTests` DB; `DevelopmentSqlDatabaseAuthVerificationTests` is skipped unless targeting `HelpDeskDb`)
  - `Frontend Vitest`: `cd frontend && npm test -- --watch=false`
  - `Playwright API`: `cd tests/api && npm run test:authz`
  - `Playwright E2E`: `cd tests/api && npm run test:e2e` (requires dedicated `HelpDeskE2E` DB)

---

## 7. Known Maintenance & Follow-Up Items

1. **Angular 22 Upgrade (Future):** 18 dev-only transitive `npm audit` advisories remain in `@angular/cli` and `@angular/build` (`tar`, `glob`, `minimatch`, `css-what`, `domutils`, `semver`). Production dependencies have 0 advisories (`npm audit --omit=dev`).
2. **Schema Script Sync:** Regenerate `database/schema.sql` if SQL-only provisioning is needed in environments without EF Core CLI.
3. **Scoped OWASP ZAP Re-Scan:** Re-run ZAP against production/staging reverse proxy to verify TLS + HSTS + proxy headers.
