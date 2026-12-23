# Environment Variables & Configuration Guide

This document defines all environment variables and configuration keys used by the **IT Help Desk Ticketing System** across local development, Docker Compose, end-to-end (E2E) testing, and production deployments.

> **Security Rule:** Never commit `.env`, `appsettings.Development.json`, `appsettings.*.local.json`, or `tests/api/e2e/.env`. Only commit templates (`.env.example`, `appsettings.Development.example.json`, `tests/api/e2e/.env.example`).

---

## 1. Configuration Precedence (ASP.NET Core)

`HelpDesk.Api` loads configuration in standard ASP.NET Core order (later sources override earlier ones):
1. `backend/src/HelpDesk.Api/appsettings.json` (base defaults)
2. `backend/src/HelpDesk.Api/appsettings.{ASPNETCORE_ENVIRONMENT}.json` (e.g., `appsettings.Development.json` locally)
3. Environment variables (use double underscore `__` for nested sections, e.g., `Jwt__SecretKey` maps to `Jwt:SecretKey`)

---

## 2. Root `.env` Variables (Local & Docker Compose)

Template: [`.env.example`](../.env.example)

| Variable | Required | Default / Example | Scope | Description |
|---|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | Yes | `Development` (or `Production`) | Backend | Controls ASP.NET Core hosting environment (`Development` enables Swagger, dev seeding, and HTTP-friendly cookies; `Production` enforces HTTPS cookies, HSTS, forwarded headers, and encrypted Data Protection keys). |
| `ASPNETCORE_URLS` | Local / Docker | `http://localhost:5158` (local) / `http://+:8080` (Docker) | Backend | Listening URL(s) for Kestrel. |
| `ConnectionStrings__DefaultConnection` | Yes | `Server=localhost;Database=HelpDeskDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True` | Backend | SQL Server connection string. Overridden in `compose.yaml` to target the `sqlserver` container. |
| `Cors__AllowedOrigins__0` | Yes | `http://localhost:4200` (local) / `http://localhost:8080` (Docker) | Backend | Allowed CORS origin(s) for the Angular SPA. Add `__1`, `__2`, etc. for additional origins. |
| `Jwt__Issuer` | Yes | `HelpDesk.Api` | Backend | Expected JWT issuer claim. |
| `Jwt__Audience` | Yes | `HelpDesk.Client` | Backend | Expected JWT audience claim. |
| `Jwt__SecretKey` | Yes | *(>= 32 chars)* | Backend | Symmetric signing key for JWTs. Startup throws `InvalidOperationException` if missing or shorter than 32 characters. |
| `Jwt__AccessTokenExpirationMinutes` | No | `60` | Backend | Access token lifetime in minutes. |
| `Storage__AttachmentsRootPath` | No | `Storage/Attachments` (local) / `/var/lib/helpdesk/attachments` (Docker) | Backend | Directory where uploaded ticket attachments are persisted. |
| `FRONTEND_PORT` | No | `4200` | Local Frontend | Port used by local Angular dev tooling. |
| `API_BASE_URL` | No | `http://localhost:5158/api` | Local Frontend | Reference API base URL for local development. |
| `MSSQL_SA_PASSWORD` | Docker | *(strong complex password)* | Docker Compose | SQL Server `sa` password used by `sqlserver` and `api` containers in `compose.yaml`. Must satisfy SQL Server complexity rules. |
| `JWT_SECRET_KEY` | Docker | *(>= 32 chars)* | Docker Compose | Passed into the `api` container as `Jwt__SecretKey` in `compose.yaml`. |

---

## 3. Additional Backend Configuration Keys (`appsettings.json` / Env Overrides)

These keys are configured in [`appsettings.json`](../backend/src/HelpDesk.Api/appsettings.json) and [`Program.cs`](../backend/src/HelpDesk.Api/Program.cs) and can be overridden via environment variables using `__`:

| Key (`appsettings` / Env) | Default | Description |
|---|---|---|
| `Auth:IdleTimeoutMinutes` / `Auth__IdleTimeoutMinutes` | `30` | Sliding cookie session idle timeout in minutes. |
| `Auth:AbsoluteLifetimeHours` / `Auth__AbsoluteLifetimeHours` | `8` | Maximum absolute lifetime of a SQL-backed authentication session in hours. |
| `Storage:MaxFilesPerTicket` / `Storage__MaxFilesPerTicket` | `5` | Maximum number of attachments allowed per ticket. |
| `RateLimiting:LoginPermitLimit` / `RateLimiting__LoginPermitLimit` | `10` | Fixed-window permit limit per IP for `POST /api/auth/login`. |
| `RateLimiting:LoginWindowSeconds` / `RateLimiting__LoginWindowSeconds` | `60` | Fixed-window duration in seconds for `POST /api/auth/login`. |
| `Database:ApplyMigrationsOnStartup` / `Database__ApplyMigrationsOnStartup` | `false` (`true` in `compose.yaml`) | When `true`, `HelpDesk.Api` runs EF Core `MigrateAsync()` on startup. |
| `DataProtection:ApplicationName` / `DataProtection__ApplicationName` | `HelpDesk` | ASP.NET Core Data Protection application discriminator. |
| `DataProtection:KeyRingPath` / `DataProtection__KeyRingPath` | `Storage/DataProtection-Keys` (Dev) | **Required outside Development/Testing.** Path to a durable shared key-ring mount (e.g., `/var/lib/helpdesk/keys`). |
| `DataProtection:CertificatePath` / `DataProtection__CertificatePath` | `""` | **Required outside Development/Testing.** Path to PKCS#12 (`.pfx`) certificate used to encrypt the Data Protection key ring at rest. |
| `DataProtection:CertificatePassword` / `DataProtection__CertificatePassword` | `""` | Password for the Data Protection PKCS#12 certificate. |

---

## 4. Playwright E2E Test Variables

Template: [`tests/api/e2e/.env.example`](../tests/api/e2e/.env.example)

| Variable | Required | Default / Example | Description |
|---|---|---|---|
| `HELPDESK_E2E_API_URL` | Yes | `http://localhost:5158` | Target API URL for browser E2E tests. |
| `HELPDESK_E2E_FRONTEND_URL` | Yes | `http://localhost:4200` | Target Angular URL for browser E2E tests. |
| `HELPDESK_E2E_CONNECTION_STRING` | Yes | `Server=localhost;Database=HelpDeskE2E;...` | Dedicated E2E SQL Server connection string. The E2E runner refuses to run unless the database name is `HelpDeskE2E`. |
| `HELPDESK_TEST_PASSWORD` | Yes | *(seed password)* | Password used by test accounts during E2E runs. |
| `HELPDESK_EMPLOYEE_EMAIL` | Yes | — | Employee test account email. |
| `HELPDESK_SUPPORT_EMAIL` | Yes | — | SupportTeam test account email. |
| `HELPDESK_REPORTING_HEAD_EMAIL` | Yes | — | ReportingHead test account email. |
| `HELPDESK_ADMIN_EMAIL` | Yes | — | Admin test account email. |

---

## 5. Setup Usage

### Local Development
```powershell
Copy-Item .env.example .env
Copy-Item backend\src\HelpDesk.Api\appsettings.Development.example.json backend\src\HelpDesk.Api\appsettings.Development.json
```
Update `Jwt:SecretKey` (and `Jwt__SecretKey` in `.env`) with a random secret of at least 32 characters.

### Docker Compose
```powershell
Copy-Item .env.example .env
```
Set `MSSQL_SA_PASSWORD` (meeting SQL Server complexity rules) and `JWT_SECRET_KEY` (>= 32 characters) in `.env`, then run `docker compose up --build`.

### Production
Set `ASPNETCORE_ENVIRONMENT=Production` and provide all secrets via your orchestrator or secret manager:
- `ConnectionStrings__DefaultConnection`
- `Jwt__SecretKey`
- `Cors__AllowedOrigins__0`
- `DataProtection__KeyRingPath` (durable mount)
- `DataProtection__CertificatePath` and `DataProtection__CertificatePassword`
- `Storage__AttachmentsRootPath` (durable mount)
