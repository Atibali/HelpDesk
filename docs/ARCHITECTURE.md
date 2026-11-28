# System Architecture — IT Help Desk Ticketing System

## 1. High-Level Overview

The **IT Help Desk Ticketing System** follows a separated client–server architecture:
- **Backend:** ASP.NET Core Web API (`.NET 10`) structured with **Clean / Layered Architecture** (`Domain`, `Application`, `Infrastructure`, `Api`, and `UnitTests`).
- **Database:** Microsoft SQL Server (`HelpDeskDb`) managed via **Entity Framework Core** code-first migrations and exported idempotent SQL (`database/schema.sql`).
- **Frontend:** **Angular 21** standalone-component SPA using environment-driven API configuration, lazy/feature-oriented structure, and a shared responsive application shell.

```mermaid
flowchart LR
    UI["Angular 21 SPA (http://localhost:4200)"] -->|HTTPS/HTTP REST + JSON| API["HelpDesk.Api (http://localhost:5158)"]
    API --> APP["HelpDesk.Application (DTOs, Contracts)"]
    API --> INFRA["HelpDesk.Infrastructure (EF Core, Persistence)"]
    APP --> DOM["HelpDesk.Domain (Entities, Enums, Constants)"]
    INFRA --> APP
    INFRA --> DOM
    INFRA -->|EF Core SqlServer| DB[("SQL Server: HelpDeskDb")]
```

---

## 2. Solution & Project Layering

### 2.1 Backend (`backend/HelpDesk.slnx`)

| Project | Responsibility | Allowed Dependencies |
| --- | --- | --- |
| `HelpDesk.Domain` | Core entities, domain enums, and system constants (`SystemSettingKeys`). Zero external persistence or framework dependencies. | None |
| `HelpDesk.Application` | Persistence interface (`IHelpDeskDbContext`), response wrappers (`ApiResponse<T>`), DTOs (`SystemHealthResponse`), and future application services/validators. | `HelpDesk.Domain`, `Microsoft.EntityFrameworkCore` |
| `HelpDesk.Infrastructure` | `HelpDeskDbContext`, `IEntityTypeConfiguration<T>` mappings, `HelpDeskDbContextFactory`, EF Core migrations, and DI registration (`AddInfrastructure`). | `HelpDesk.Application`, `HelpDesk.Domain`, EF Core SQL Server |
| `HelpDesk.Api` | HTTP controllers (`HealthController`), global middleware (`ExceptionHandlingMiddleware`), Swagger/OpenAPI, CORS, and host configuration (`Program.cs`). | `HelpDesk.Application`, `HelpDesk.Infrastructure` |
| `HelpDesk.UnitTests` | xUnit test suite for domain rules, workflow transitions, and application services. | `HelpDesk.Domain`, `HelpDesk.Application` |

### 2.2 Frontend (`frontend/src/app/`)

| Folder | Responsibility |
| --- | --- |
| `core/` | Singleton services (`HealthService`), API models (`ApiResponse<T>`, `SystemHealth`), and upcoming auth/error interceptors and route guards. |
| `shared/` | Reusable UI components and layout shells (`MainLayoutComponent` with sidebar navigation, responsive drawer, and topbar health indicator). |
| `features/` | Feature pages (`OverviewComponent`, `ComingSoonComponent` placeholders for tickets, ticket creation, login, and admin modules). |
| `environments/` | Build-time environment configuration (`environment.ts`, `environment.development.ts`) mapped via `angular.json` `fileReplacements`. |

---

## 3. Database Schema & Entity Relationships

All 11 tables and the `dbo.TicketNumberSeq` sequence are created in `HelpDeskDb` via `InitialFullSchema` (`backend/src/HelpDesk.Infrastructure/Persistence/Migrations/`) and exported in `database/schema.sql`.

```mermaid
erDiagram
    Roles ||--o{ Users : "RoleId"
    Departments ||--o{ Users : "DepartmentId"
    Departments ||--o{ Tickets : "DepartmentId"
    Users ||--o| SupportProfiles : "UserId"
    Users ||--o{ Tickets : "CreatedByUserId"
    Users ||--o{ Tickets : "AssignedToUserId"
    Tickets ||--o{ TicketAttachments : "TicketId"
    Tickets ||--o{ TicketComments : "TicketId"
    Tickets ||--o{ TicketAssignmentLogs : "TicketId"
    Tickets ||--o{ TicketAuditLogs : "TicketId"
    Tickets ||--o{ Notifications : "TicketId"
    Users ||--o{ Notifications : "RecipientUserId"
    Users ||--o{ SystemSettings : "UpdatedByUserId"
```

### Design Decisions
- **SQL Server Cascade Safety:** Foreign keys to `Users` and cross-table references use `DeleteBehavior.Restrict` to prevent SQL Server multiple-cascade-path errors and preserve historical ticket/audit records.
- **Immutable Audit Trail:** `TicketAuditLogs` uses `bigint` identity keys, `DeleteBehavior.Restrict` on `TicketId`, and `IsRestricted` flag so audit history cannot be accidentally cascaded away and supports role-filtered visibility.
- **Concurrency-Safe Auto-Assignment:** `Tickets.RowVersion` provides optimistic concurrency control during auto-assignment and status transitions; `SupportProfiles` tracks `IsAvailable`, `IsEligibleForAutoAssign`, `MaxActiveTickets` (check constraint `>= 1`), and `LastAssignedAtUtc`.
- **Priority Queue Indexing:** `Tickets` has a composite index on `(IsQueuedForAssignment, Priority, QueuedAtUtc)` for priority-first, FIFO tie-broken waiting-queue selection, and `(AssignedToUserId, Status)` for active workload queries.
- **Atomic Ticket Numbers:** `dbo.TicketNumberSeq` (starts at `1001`, increments by `1`) ensures unique human-readable ticket identifiers under concurrent requests.

---

## 4. Configuration & Secrets Strategy

- **Tracked templates:** `appsettings.json`, `appsettings.Development.example.json`, and `.env.example`.
- **Gitignored local secrets:** `.env`, `.env.*` (except `!.env.example`), `appsettings.Development.json`, and `appsettings.*.local.json`.
- ASP.NET Core configuration binds environment variables using the `__` hierarchy separator (for example, `ConnectionStrings__DefaultConnection` and `Jwt__SecretKey`).

---

## 5. Planned Phase Architecture Roadmap

- **Phases 1–2 (Auth & RBAC):** JWT bearer authentication, secure password hashing, user/department CRUD, and backend policy/role enforcement (`Admin`, `SupportTeam`, `ReportingHead`, `Employee`).
- **Phases 3–6 (Ticket Lifecycle):** Ticket creation (`TicketNumberSeq`), validated file attachments, scoped search/filter/pagination, and backend-enforced state machine (`Open → Assigned → InProgress → Resolved → Closed`, plus `Reopened`).
- **Phases 7–8 (Auto-Assignment Engine):** Eligibility and workload calculation against `SupportProfiles`, priority queue ordering (`Critical > High > Medium > Low`), waiting queue persistence, and automatic dequeue when support capacity frees up.
- **Phases 9–12 & 16 (Dashboards, Notifications & Timeline):** Role-scoped dashboards, reporting-head approval actions, admin capacity settings, in-app notifications, and chronological ticket activity timeline backed by `TicketAuditLogs`.
