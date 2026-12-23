# IT Help Desk Ticketing System

Enterprise IT issue tracking and service desk platform built with **ASP.NET Core Web API (.NET 10)**, **Entity Framework Core + SQL Server**, and **Angular 21**.

The platform centralizes IT issue reporting, role- and department-scoped access control, file attachments, lifecycle workflow management (`Open → Assigned → InProgress → Resolved → Closed`, with `Reopened`), automatic priority- and capacity-based assignment, role-specific dashboards, and immutable ticket audit trails.

---

## Repository Structure

```text
HelpDesk/
├── backend/
│   ├── HelpDesk.slnx
│   ├── src/
│   │   ├── HelpDesk.Domain/          # Core entities, enums, and domain constants
│   │   ├── HelpDesk.Application/     # Service contracts, DTOs, options, and business rules
│   │   ├── HelpDesk.Infrastructure/  # HelpDeskDbContext, EF configurations, migrations, storage, services
│   │   └── HelpDesk.Api/             # ASP.NET Core Web API, controllers, authorization policies, middleware
│   └── tests/
│       └── HelpDesk.UnitTests/       # xUnit unit test suite
├── database/
│   └── schema.sql                    # Idempotent SQL Server schema and seed script
├── docs/
│   ├── ARCHITECTURE.md               # System, layer, and database schema architecture
│   └── GIT_WORKFLOW.md               # Branching, commit conventions, and PR checklist
├── frontend/
│   ├── angular.json                  # Build & environment configuration
│   └── src/
│       ├── environments/             # Production and development API settings
│       └── app/
│           ├── core/                 # Auth, guards, HTTP interceptor, models, and API services
│           ├── shared/               # Layout shell, reusable components, and utilities
│           └── features/             # Home, auth, dashboard, tickets, team, and admin modules
├── .env.example                      # Environment variable template (copy to .env)
└── README.md
```

---

## Database Overview (`HelpDeskDb`)

| Table | Purpose |
| --- | --- |
| `Roles` | System roles: `Employee` (1), `SupportTeam` (2), `ReportingHead` (3), `Admin` (4) |
| `Departments` | Organizational departments (`IT`, `ENG`, `HR`, `FIN`, `OPS`) and `ReportingHeadId` mapping |
| `Users` | User accounts, password hashes, role/department links, and active status |
| `SupportProfiles` | Support member availability, auto-assignment eligibility, and `MaxActiveTickets` capacity |
| `Tickets` | Core ticket record, category, priority (`1..4`), status, queue state, resolution, closure, and review |
| `TicketAttachments` | Uploaded attachment metadata, storage references, MIME type, and size |
| `TicketComments` | User updates and internal support notes |
| `TicketAssignmentLogs` | Automatic assignment, queue, and reassignment records |
| `TicketAuditLogs` | Chronological activity timeline with actor and before/after change values |
| `Notifications` | In-app notifications for assignment, status, and review events |
| `SystemSettings` | Configurable system defaults (support capacity, attachment limits, ticket prefix) |

Ticket numbers are generated atomically using the SQL Server sequence `dbo.TicketNumberSeq` (starting at `1001`).

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0.x` or newer)
- [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet): `dotnet tool install --global dotnet-ef`
- SQL Server (local default instance `localhost`)
- [Node.js](https://nodejs.org/) (`v20+`) and npm
- Angular CLI (`npm install -g @angular/cli`)

---

## Local Setup & Running

### 1. Environment Configuration
`.env` and `appsettings.Development.json` are excluded from source control. Copy the provided templates before running locally (see [Environment Variables & Configuration](docs/ENVIRONMENT_VARIABLES.md) for all keys and defaults):

```powershell
Copy-Item .env.example .env
Copy-Item backend\src\HelpDesk.Api\appsettings.Development.example.json backend\src\HelpDesk.Api\appsettings.Development.json
```

Default local SQL Server connection string in `appsettings.Development.json`:
```text
Server=localhost;Database=HelpDeskDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True
```

### 2. Initialize the Database
**Option A — Apply EF Core migrations:**
```powershell
cd backend
dotnet ef database update --project src\HelpDesk.Infrastructure --startup-project src\HelpDesk.Api
```

**Option B — Execute SQL script directly:**  
Create the `HelpDeskDb` database and run `database/schema.sql`.

### 3. Start the Backend API
```powershell
cd backend
dotnet run --project src\HelpDesk.Api\HelpDesk.Api.csproj --launch-profile http
```
- **API Base URL:** `http://localhost:5158`
- **Health Check:** `GET http://localhost:5158/api/health`
- **Interactive API Docs (Swagger):** `http://localhost:5158/swagger`

### 4. Start the Angular Frontend
```powershell
cd frontend
npm install
npm start
```
- **Application URL:** `http://localhost:4200`

### 5. Build & Test
```powershell
# Backend build & unit tests
cd backend
dotnet build
dotnet test

# Frontend build & unit tests
cd frontend
npx ng build --configuration development
npx ng test --watch=false

```

## Docker Setup

Docker is an additional run mode; local development above continues to use your local SQL Server, `dotnet run`, and `npm start`. Install Docker Desktop (or Docker Engine with the Compose plugin), then prepare Compose settings. If you do not already have a `.env`, copy the template. If you already have one, keep it and add the two Docker variables below rather than replacing your local settings:

```powershell
Copy-Item .env.example .env
```

Set `MSSQL_SA_PASSWORD` to a unique SQL Server password meeting SQL Server's complexity rules and set `JWT_SECRET_KEY` to a unique random value of at least 32 characters. Keep `.env` private; it is ignored by Git. The example values are placeholders and should be replaced.

Build and start all services:

```powershell
docker compose up --build
```

Open `http://localhost:8080`. Useful commands:

```powershell
docker compose ps
docker compose logs -f
docker compose down
```

Compose runs SQL Server 2022, the ASP.NET Core API, and Angular served by Nginx. Nginx forwards same-origin `/api` requests to the API, so browser authentication cookies and antiforgery requests stay same-origin. SQL Server must pass its health check before the API starts. On API startup, `Database__ApplyMigrationsOnStartup=true` applies the existing EF Core migrations through `MigrateAsync`; this updates the database schema using migration history and does not drop, recreate, or reset the database. Development seeding remains idempotent.

Named volumes `sqlserver-data`, `ticket-attachments`, and `data-protection-keys` persist the database files, uploaded attachments, and ASP.NET Core Data Protection keys across container recreation. `docker compose down` preserves them. Do not use `docker compose down -v` if you need to retain that data.

The Compose profile uses the Development environment for local HTTP access and the existing development seed users. Cookie names, `HttpOnly`, `SameSite=Strict`, SQL-backed authentication sessions, and antiforgery validation remain configured by the API. The API uses secure cookies automatically in Production. For a production deployment, terminate HTTPS at a trusted reverse proxy, set `ASPNETCORE_ENVIRONMENT=Production`, configure the required encrypted Data Protection certificate using `DataProtection__CertificatePath` and `DataProtection__CertificatePassword`, and supply the certificate through a protected deployment secret or mount. Do not expose the API or SQL Server ports publicly; only publish the HTTPS Nginx endpoint.

To verify Docker startup and database-backed health:

```powershell
docker compose ps
Invoke-RestMethod http://localhost:8080/api/health
```

For local mode, continue using the Local Setup commands above. Docker uses its own SQL Server volume and does not replace or connect to the local SQL Server unless you explicitly change the Compose connection settings.

---

## Production Deployment

1. **Provision SQL Server & Apply Migrations:**
   - Ensure the target `HelpDeskDb` database exists and apply EF Core migrations:
     ```powershell
     dotnet ef database update --project backend\src\HelpDesk.Infrastructure --startup-project backend\src\HelpDesk.Api
     ```
   - Alternatively, set `Database__ApplyMigrationsOnStartup=true` on the API container.
2. **Configure Production Environment Variables:**
   - Set `ASPNETCORE_ENVIRONMENT=Production`.
   - Provide `ConnectionStrings__DefaultConnection`, `Jwt__SecretKey` (at least 32 characters), and `Cors__AllowedOrigins__0` via your secret manager or orchestrator (see [Environment Variables & Configuration](docs/ENVIRONMENT_VARIABLES.md)).
   - Configure durable mounts for `Storage__AttachmentsRootPath` and `DataProtection__KeyRingPath`.
   - Provide a PKCS#12 (`.pfx`) encryption certificate via `DataProtection__CertificatePath` and `DataProtection__CertificatePassword` (startup fails outside `Development`/`Testing` if omitted).
3. **Terminate TLS at a Trusted Reverse Proxy:**
   - Publish only the HTTPS reverse proxy (e.g., Nginx/ALB/Ingress) forwarding `X-Forwarded-For` and `X-Forwarded-Proto` to the frontend/API; keep SQL Server and internal API ports private.
   - Outside `Development`, `HelpDesk.Api` enforces `__Host-HelpDesk.Session` / `__Host-HelpDesk.Antiforgery` (`Secure`, `HttpOnly`, `SameSite=Strict`) and HSTS (`365` days).
4. **Verify Health:**
   - Confirm `GET /api/health` returns `200 OK`.

---

## Testing

### Playwright API authorization tests

Start the Development API and SQL Server first, then run from the repository root:

```powershell
cd tests\api
npm install
npm run test:authz
```

The final local Playwright API run passed all 136 tests. See the [test closure report](docs/qa/TEST-CLOSURE-REPORT.md), [API test guide](tests/api/README.md), and [authorization matrix](docs/qa/AUTHORIZATION_MATRIX.md) for results and coverage.

### Playwright browser end-to-end tests

The browser suite covers login/logout, role access, dashboard visibility, ticket submission, priority, details, activity, and validation. It requires a dedicated local SQL Server database named `HelpDeskE2E`, starts Angular automatically, and refuses to run unless the configured database name and API health check are correct. It does not use Docker. Follow the [browser E2E setup and reporting guide](tests/api/e2e/README.md) for commands and evidence archiving.

## GitHub Actions

The `CI` workflow runs on every branch push and on pull requests targeting `main`. It restores, builds, and tests the .NET solution, then installs dependencies from the frontend lockfile and runs the Angular production build and unit tests. It does not deploy the application.

To require these checks before merging, configure branch protection or a ruleset for `main` and mark **Backend build and tests** and **Frontend build and tests** as required status checks.

---

## Development Seed Accounts

When running `HelpDesk.Api` in the `Development` environment, `DatabaseSeeder` idempotently creates one starter account per role (default password: `Password123!`):

| Role | Email | Department |
| --- | --- | --- |
| `Admin` | `admin@helpdesk.local` | Information Technology (`IT`) |
| `SupportTeam` | `support1@helpdesk.local` | Information Technology (`IT`) |
| `ReportingHead` | `head.eng@helpdesk.local` | Engineering (`ENG`) |
| `Employee` | `employee1@helpdesk.local` | Engineering (`ENG`) |

---

## Documentation

- [System Architecture](docs/ARCHITECTURE.md)
- [Environment Variables & Configuration](docs/ENVIRONMENT_VARIABLES.md)
- [Technical Handover Documentation](docs/TECHNICAL_HANDOVER.md)
- [Release Notes (v1.0.0)](docs/RELEASE_NOTES.md)
- [Git Workflow & Branching Guidelines](docs/GIT_WORKFLOW.md)
- [Defect Triage Log](docs/qa/DEFECT_TRIAGE_LOG.md)
- [Test Closure Report](docs/qa/TEST-CLOSURE-REPORT.md)
- [Phase 14 Regression & Fixes Report](docs/qa/PHASE_14_REGRESSION_REPORT.md)
- [Phase 13 Integration & QA Report](docs/qa/PHASE_13_INTEGRATION_QA_REPORT.md)
- [HelpDesk API Performance Test Report](docs/qa/PERFORMANCE_TEST_REPORT.md)
- [API Performance Testing with k6](docs/qa/PERFORMANCE_TESTING_K6.md)
- [Authorization Matrix & Security Test Cases](docs/qa/AUTHORIZATION_MATRIX.md)
- [Playwright API Tests](tests/api/README.md)
