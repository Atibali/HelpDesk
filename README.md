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
`.env` and `appsettings.Development.json` are excluded from source control. Copy the provided templates before running locally:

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

### Playwright API authorization tests

Start the Development API and SQL Server first, then run from the repository root:

```powershell
cd tests\api
npm install
npm run test:authz
```

The latest local Playwright authorization run passed all 25 tests. See [the API test guide](tests/api/README.md) and [authorization matrix](docs/qa/AUTHORIZATION_MATRIX.md) for prerequisites and coverage.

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
- [Git Workflow & Branching Guidelines](docs/GIT_WORKFLOW.md)
- [Phase 14 Regression & Fixes Report](docs/qa/PHASE_14_REGRESSION_REPORT.md)
- [Phase 13 Integration & QA Report](docs/qa/PHASE_13_INTEGRATION_QA_REPORT.md)
- [HelpDesk API Performance Test Report](docs/qa/PERFORMANCE_TEST_REPORT.md)
- [API Performance Testing with k6](docs/qa/PERFORMANCE_TESTING_K6.md)
- [Authorization Matrix & Security Test Cases](docs/qa/AUTHORIZATION_MATRIX.md)
- [Playwright API Tests](tests/api/README.md)
