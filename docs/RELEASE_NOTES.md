# Release Notes — HelpDesk v1.0.0

**Release Date:** 2026-12-23  
**Target Tag:** `v1.0.0`  
**Stack:** ASP.NET Core Web API (.NET 10) · Entity Framework Core + SQL Server 2022 · Angular 21

---

## Highlights

`v1.0.0` marks the first production-ready release of the **IT Help Desk Ticketing System**, delivering end-to-end issue intake, department-scoped Reporting Head review, priority- and capacity-based support auto-assignment, immutable audit trails, SQL-backed cookie session authentication with CSRF protection, Docker Compose support, and full automated test coverage.

---

## Key Capabilities

### Core Ticketing & Workflow
- **Ticket Lifecycle:** Full state machine (`Open → Assigned → InProgress → Resolved → Closed`, with `Reopened`), atomic sequence-based ticket numbers (`TKT-YYYY-NNNNN` via `dbo.TicketNumberSeq`), and optimistic concurrency (`RowVersion`).
- **Intake Review Gate:** Department-scoped Reporting Head approval/rejection before work begins; rejected tickets are closed terminally with review attribution.
- **Auto-Assignment & Waiting Queue:** Skill-, department-, and capacity-based automatic assignment with serializable queue processing when support capacity frees up.
- **Collaboration & Auditability:** Public comments, internal support notes, file attachments (size/extension/count validated), in-app notifications, and chronological `TicketAuditLogs`.

### Security & Authentication
- **Session & CSRF Protection:** `HttpOnly`, `SameSite=Strict` SQL-backed cookie sessions (`SqlAuthenticationTicketStore`) with sliding idle timeout (`30m`), absolute lifetime (`8h`), and `X-CSRF-TOKEN` antiforgery validation.
- **Hardened HTTP Headers & Rate Limiting:** `SecurityHeadersMiddleware` (`Content-Security-Policy`, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `Permissions-Policy`, `Cache-Control: no-store` on `/api/*`), Kestrel `Server` header disabled, HSTS in non-Development environments, and IP-partitioned fixed-window rate limiting on `POST /api/auth/login`.
- **Production Data Protection:** Enforced `DataProtection:KeyRingPath` and PKCS#12 certificate encryption (`DataProtection:CertificatePath`) outside `Development`/`Testing`.

### Infrastructure & Developer Experience
- **Docker Support:** Multi-stage Dockerfiles for `HelpDesk.Api` and `frontend` (Nginx reverse proxy for same-origin `/api` routing) with `compose.yaml` and persistent volumes.
- **CI Pipeline:** GitHub Actions workflow (`.github/workflows/ci.yml`) running Release backend build/tests and production frontend build/tests.

---

## Security & Dependency Triage Summary

- **Frontend `npm audit` remediation:** Ran `npm audit fix` (without `--force`) in `frontend/`, resolving the **Critical** `cross-spawn` advisory (command/argument injection on Windows, transitive via `@angular/cli` → `@modelcontextprotocol/sdk`) and **Low** `hono` advisory.
- **Production dependency check:** `npm audit --omit=dev` reports **0 vulnerabilities** in `frontend/`, and `tests/api` reports **0 vulnerabilities**.
- **Remaining dev-only advisories:** 18 transitive advisories (13 Moderate, 5 High) remain in `frontend/devDependencies` (`@angular/cli` and `@angular/build` tooling only; not included in the production `dist/` bundle or Nginx image). Resolving them requires breaking major-version changes (`@angular/build@22.x` or `@angular/cli@9.x`), so they are deferred until a planned Angular 22 upgrade.

---

## Verification & Quality Gates

- **Backend Unit Tests:** `74 passed, 0 failed` (`HelpDesk.UnitTests`)
- **Backend Integration Tests:** `30 passed, 0 failed, 1 skipped` (`HelpDesk.IntegrationTests`; 1 test intentionally skipped to avoid touching `HelpDeskDb`)
- **Frontend Unit & Component Tests:** `65 passed, 0 failed` across 24 Vitest spec files (`npm test -- --watch=false`)
- **Frontend Production Build:** Clean `ng build --configuration production`
- **Playwright API Suite:** `136 passed, 0 failed`
- **Playwright Browser E2E Suite:** `11 passed, 0 failed`

---

## Upgrade & Deployment Notes

1. Set `ASPNETCORE_ENVIRONMENT=Production` and configure `ConnectionStrings__DefaultConnection`, `Jwt__SecretKey` (>= 32 chars), `Cors__AllowedOrigins__0`, `DataProtection__KeyRingPath`, `DataProtection__CertificatePath`, `DataProtection__CertificatePassword`, and `Storage__AttachmentsRootPath`.
2. Terminate TLS at a trusted reverse proxy and forward `X-Forwarded-For` / `X-Forwarded-Proto`.
3. Apply EF Core migrations (`dotnet ef database update` or `Database__ApplyMigrationsOnStartup=true`) before serving traffic.
