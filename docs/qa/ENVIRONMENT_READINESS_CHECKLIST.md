# Environment Readiness Checklist

> **Usage:** Complete and sign off this checklist **before every QA test cycle** (Sprint regression, feature sign-off, or smoke pass).  
> **Scope:** Local/Staging QA environment for the **IT Help Desk Ticketing System** (`.NET 10` ASP.NET Core Web API + `Angular` SPA + `SQL Server`).

---

## 1. Environment Profile & Baseline Endpoints

| Component | Expected Value / Endpoint | Source of Truth |
|---|---|---|
| **Backend API Base URL** | `http://localhost:5158` (`https://localhost:7138` optional HTTPS profile) | `backend/src/HelpDesk.Api/Properties/launchSettings.json` |
| **API Health Endpoint** | `GET http://localhost:5158/api/health` | `HealthController` |
| **Swagger UI** | `http://localhost:5158/swagger` (Development only) | `Program.cs` |
| **Frontend SPA URL** | `http://localhost:4200` | `.env.example`, `Cors:AllowedOrigins` |
| **Frontend API Target (Dev)** | `http://localhost:5158/api` | `frontend/src/environments/environment.development.ts` |
| **SQL Server Instance & DB** | `Server=localhost;Database=HelpDeskDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True` | `backend/src/HelpDesk.Api/appsettings.Development.json` |
| **Attachment Storage Root** | `backend/src/HelpDesk.Api/Storage/Attachments` (`Storage:AttachmentsRootPath=Storage/Attachments`, max 5 files/ticket) | `appsettings.Development.json` |

---

## 2. Pre-Cycle Readiness Checklist

### A. Toolchain & Prerequisites
- [ ] **Git branch / commit verified**: QA team records the exact branch and HEAD commit SHA under test (`git rev-parse --short HEAD`).
- [ ] **.NET SDK (`net10.0`) installed**: Run `dotnet --version` and confirm `.NET 10` SDK is available.
- [ ] **Node.js & Angular CLI installed**: Run `node -v` and `npx ng version` inside `frontend/`.
- [ ] **SQL Server running**: Local SQL Server service is started and accepting connections on `localhost` with Windows Integrated Auth (`Trusted_Connection=True`).
- [ ] **Clean working tree / no stray ports**: Ports `5158` (API) and `4200` (Angular dev server) are free or exclusively serving the build under test.

### B. Configuration & Secrets
- [ ] **`appsettings.Development.json` / environment overrides verified**:
  - `ConnectionStrings:DefaultConnection` points to `HelpDeskDb` (not a shared/production database).
  - `Jwt:Issuer` = `HelpDesk.Api`, `Jwt:Audience` = `HelpDesk.Client`.
  - `Jwt:SecretKey` is at least 32 characters (API throws `InvalidOperationException` on startup if missing or `< 32` chars).
  - `Jwt:AccessTokenExpirationMinutes` matches test expectations (default `60`).
  - `Cors:AllowedOrigins` includes `http://localhost:4200`.
- [ ] **Attachment storage path writable**:
  - `Storage:AttachmentsRootPath` (`Storage/Attachments`) exists or can be created by the API process, and is clean before a fresh test cycle.
  - `Storage:MaxFilesPerTicket` is `5`.

### C. Database Schema, Migrations & Seed Verification
- [ ] **Migrations applied / schema up to date**:
  - Run from `backend/`: `dotnet ef database update --project src/HelpDesk.Infrastructure --startup-project src/HelpDesk.Api` (or verify `database/schema.sql` has been applied on a clean DB).
  - Verify all expected tables exist: `__EFMigrationsHistory`, `Roles`, `Departments`, `Users`, `SupportProfiles`, `SystemSettings`, `Tickets`, `Notifications`, `TicketAssignmentLogs`, `TicketAttachments`, `TicketAuditLogs`, `TicketComments`.
  - Verify sequence exists: `dbo.TicketNumberSeq` (`START WITH 1001 INCREMENT BY 1`).
- [ ] **Reference seed data verified**:
  - `Roles`: `Employee` (`1`), `SupportTeam` (`2`), `ReportingHead` (`3`), `Admin` (`4`).
  - `Departments`: `IT` (`1`), `ENG` (`2`), `HR` (`3`), `FIN` (`4`), `OPS` (`5`), with `ENG.ReportingHeadId` linked to `EMP-0003`.
  - `SystemSettings`: `DefaultSupportCapacity = 3`, `AutoAssignmentEnabled = true`, `MaxAttachmentSizeBytes = 10485760`, `AllowedAttachmentExtensions = .pdf,.png,.jpg,.jpeg,.txt,.log,.docx,.xlsx`, `TicketNumberPrefix = TKT`.
  - **Development seed users active** (all password `Password123!`):
    - `admin@helpdesk.local` (`Admin`, `EMP-0001`, `IT`)
    - `support1@helpdesk.local` (`SupportTeam`, `EMP-0002`, `IT`, `MaxActiveTickets=3`, `IsAvailable=true`, `IsEligibleForAutoAssign=true`)
    - `head.eng@helpdesk.local` (`ReportingHead`, `EMP-0003`, `ENG`)
    - `employee1@helpdesk.local` (`Employee`, `EMP-0004`, `ENG`)

### D. Automated Build & Unit Test Gate (Entry Criteria)
- [ ] **Backend builds cleanly**: `dotnet build backend` exits `0` with no errors.
- [ ] **Backend unit tests pass**: `dotnet test backend --no-build` passes (`32/32` tests in `HelpDesk.UnitTests`).
- [ ] **Frontend dependencies & build verified**: `npm ci` / `npm install` (if lockfile changed) and `npx ng build` exit `0`.
- [ ] **Frontend unit tests pass**: `npx ng test --watch=false` in `frontend/` passes (`8/8` spec files, `20/20` tests).

### E. Runtime & Smoke Check (Before Exploratory / Manual Execution)
- [ ] **Start Backend API**: `dotnet run --project backend/src/HelpDesk.Api` starts cleanly in `Development` mode (`DatabaseSeeder` runs on startup).
- [ ] **Health check HTTP 200**: `GET http://localhost:5158/api/health` returns `200 OK`.
- [ ] **Swagger reachable**: `http://localhost:5158/swagger` loads OpenAPI spec with Bearer auth security scheme.
- [ ] **Start Frontend UI**: `npm start` inside `frontend/` compiles without errors and serves `http://localhost:4200`.
- [ ] **End-to-End Login Smoke**: Sign in as `employee1@helpdesk.local` / `Password123!` in the browser -> redirected to `/dashboard` -> logout returns to `/login` -> `localStorage` cleared.
- [ ] **Browser Console / Network Clean**: No CORS errors, no unhandled 500s, and `Authorization: Bearer <token>` header attached to `/api/*` requests.

---

## 3. Cycle Sign-Off Record

| Field | Entry |
|---|---|
| **Test Cycle / Sprint** | _e.g., Sprint 1 M1 Sign-Off / Sprint 2 Phases 3–7_ |
| **Build / Git Commit** | _Record `git rev-parse --short HEAD`_ |
| **Executed By (QA)** | _Name / Role_ |
| **Date & Time** | _YYYY-MM-DD HH:mm_ |
| **Gate Status** | `[ ] PASS — Ready for Test Execution` / `[ ] HOLD — Blocked (see notes)` |
| **Blocking Notes** | _None / Reference defect IDs_ |
