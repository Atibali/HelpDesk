# IT Help Desk Ticketing System

Full-stack IT Help Desk Ticketing System built with **ASP.NET Core Web API (.NET 10)**, **Entity Framework Core + SQL Server**, and **Angular 21**.

---

## Current Status: Phase 1 – Authentication (Completed)

Implemented deliverables:
- **Phase 0 – Setup & Full Schema:** Clean layered .NET 10 solution (`backend/HelpDesk.slnx`), full SQL Server schema (`11` domain tables + `dbo.TicketNumberSeq` + seed data in `database/schema.sql`), Swagger/CORS/health API (`GET /api/health`), and Angular 21 shell.
- **Phase 1 – Authentication:** PBKDF2 password hashing (`PasswordHasherService`), HMAC-SHA256 JWT token issuance/validation (`JwtTokenService`), `AuthController` (`POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/logout`), development test user seeder (`DatabaseSeeder`), Angular `LoginComponent`, `AuthService`, `authInterceptor`, `authGuard`/`guestGuard`/`roleGuard`, and logout flow.

---

## Repository Structure

```text
HelpDesk/
├── backend/
│   ├── HelpDesk.slnx
│   ├── src/
│   │   ├── HelpDesk.Domain/          # Domain entities, enums, and constants
│   │   ├── HelpDesk.Application/     # Interfaces (IHelpDeskDbContext), DTOs, response models
│   │   ├── HelpDesk.Infrastructure/  # HelpDeskDbContext, EF configurations, migrations, DI
│   │   └── HelpDesk.Api/             # ASP.NET Core Web API, controllers, middleware, config
│   └── tests/
│       └── HelpDesk.UnitTests/       # xUnit unit test project
├── database/
│   └── schema.sql                    # Idempotent full SQL Server schema & seed script
├── docs/
│   ├── ARCHITECTURE.md               # System, layer, and database schema architecture
│   └── GIT_WORKFLOW.md               # Branching, Conventional Commits, and PR checklist
├── frontend/
│   ├── angular.json                  # Development fileReplacements configured
│   └── src/
│       ├── environments/             # environment.ts & environment.development.ts
│       └── app/
│           ├── core/                 # API models & HealthService
│           ├── shared/layout/        # MainLayoutComponent (sidebar, topbar, health badge)
│           └── features/             # OverviewComponent & phase placeholder routes
├── .env.example                      # Environment variable template (copy to .env)
└── README.md
```

---

## Database Schema Overview (`HelpDeskDb`)

| Table | Purpose |
| --- | --- |
| `Roles` | Seeded system roles: `Employee` (1), `SupportTeam` (2), `ReportingHead` (3), `Admin` (4) |
| `Departments` | Seeded departments (`IT`, `ENG`, `HR`, `FIN`, `OPS`) and optional `ReportingHeadId` |
| `Users` | User accounts, password hash, role FK, department FK, and active state |
| `SupportProfiles` | Support member availability, auto-assign eligibility, and `MaxActiveTickets` capacity |
| `Tickets` | Core ticket record, category, priority (`1..4`), lifecycle status, auto-assign queue flags, resolution, closure, and reporting-head review |
| `TicketAttachments` | File metadata, storage path, MIME type, and file size constraints |
| `TicketComments` | Ticket updates and internal support notes |
| `TicketAssignmentLogs` | Auto-assignment, waiting-queue, and reassignment history |
| `TicketAuditLogs` | Immutable chronological activity timeline with actor and before/after values |
| `Notifications` | In-app notifications for assignment, status, and review events |
| `SystemSettings` | Seeded defaults (`DefaultSupportCapacity=3`, `AutoAssignmentEnabled=true`, attachment rules, ticket prefix) |

Plus SQL Server sequence `dbo.TicketNumberSeq` (starts at `1001`, increments by `1`) for race-free ticket number generation.

---

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`10.0.x` or newer)
- [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet): `dotnet tool install --global dotnet-ef`
- SQL Server (local default instance `localhost`)
- [Node.js](https://nodejs.org/) (`v20+` / `v24+`) and npm
- Angular CLI (`npm install -g @angular/cli`)

---

## Local Setup & Run Instructions

### 1. Configure Backend & Environment Settings
`.env` and `appsettings.Development.json` are excluded from git to keep secrets and environment-specific settings out of source control. Copy the example templates if they do not already exist:

```powershell
Copy-Item .env.example .env
Copy-Item backend\src\HelpDesk.Api\appsettings.Development.example.json backend\src\HelpDesk.Api\appsettings.Development.json
```

Default local connection string in `appsettings.Development.json`:
```text
Server=localhost;Database=HelpDeskDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True
```

### 2. Create / Update the Database Schema
Option A — Apply via EF Core migrations:
```powershell
cd backend
dotnet ef database update --project src\HelpDesk.Infrastructure --startup-project src\HelpDesk.Api
```

Option B — Run the exported SQL script directly against SQL Server:
- Create database `HelpDeskDb` (if not present) and execute `database/schema.sql`.

### 3. Run the Backend API
```powershell
cd backend
dotnet run --project src\HelpDesk.Api\HelpDesk.Api.csproj --launch-profile http
```
- API base URL: `http://localhost:5158`
- Health check: `GET http://localhost:5158/api/health`
- Swagger UI: `http://localhost:5158/swagger`

### 4. Run the Angular Frontend
```powershell
cd frontend
npm install
npm start
```
- Frontend URL: `http://localhost:4200`
- The top bar and Overview page automatically query `http://localhost:5158/api/health` to confirm API and SQL Server connectivity.

### 5. Build & Test Commands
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

### 6. Development Seeded Test Accounts (Phase 1)
When running `HelpDesk.Api` in `Development` mode, `DatabaseSeeder` idempotently seeds one active account per role (all using password `Password123!`):

| Role | Email | Department |
| --- | --- | --- |
| `Admin` | `admin@helpdesk.local` | Information Technology (`IT`) |
| `SupportTeam` | `support1@helpdesk.local` | Information Technology (`IT`) |
| `ReportingHead` | `head.eng@helpdesk.local` | Engineering (`ENG`) |
| `Employee` | `employee1@helpdesk.local` | Engineering (`ENG`) |

Auth endpoints:
- `POST /api/auth/login` — Issues JWT bearer token and user profile
- `GET /api/auth/me` — Protected endpoint returning authenticated user profile
- `POST /api/auth/logout` — Protected endpoint acknowledging logout
