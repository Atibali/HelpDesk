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
| `features/` | Feature pages (`OverviewComponent`, `LoginComponent`, `TicketListComponent`, `CreateTicketComponent`, `TicketDetailComponent`, `SupportDashboardComponent`, `SupportCapacityComponent`, `ReportingHeadDashboardComponent`, `TeamDirectoryComponent`, `AdminDashboardComponent`, `AdminSettingsComponent`, `UserManagementComponent`, `NotificationsComponent`). |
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
    Users ||--o{ Tickets : "ReviewedByUserId"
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

## 5. Ticket Lifecycle, Roles & Review/Closure State Machine

Every ticket tracks both an operational **Workflow Status** (`TicketStatus`) and a department **Review Status** (`ReviewStatus`). The backend enforces both dimensions atomically inside `TicketService` and `TicketWorkflowRules`.

### 5.1 Ticket Workflow State Machine

```mermaid
stateDiagram-v2
    [*] --> Open: Employee submits ticket (ReviewStatus = Pending)
    Open --> Assigned: Auto-assign selects eligible Support
    Open --> InProgress: Admin / Support starts work directly
    Assigned --> InProgress: Assigned Support / Admin starts work
    InProgress --> Assigned: Paused / returned to Assigned
    Assigned --> Resolved: Assigned Support / Admin resolves
    InProgress --> Resolved: Assigned Support / Admin resolves (resets Rejected -> Pending)

    Resolved --> Resolved: Reporting Head / Admin Approves (Ready to Close)
    Resolved --> Reopened: Reporting Head / Admin Rejects (requires remarks)
    Resolved --> Closed: Head / Admin / Creator closes (Requires Review Approved)

    Closed --> Reopened: Creator / Reporting Head / Admin reopens
    Reopened --> Assigned: Reassigned if original Support unavailable or full
    Reopened --> InProgress: Assigned Support / Admin resumes work
    Reopened --> Resolved: Support / Admin re-resolves (resets Rejected -> Pending)
```

### 5.2 Role Activity & Approval Flow

```mermaid
flowchart TD
    A["Employee: Create Ticket (Open, Review = Pending)"] --> B{"Auto-Assign Engine: Support Eligible?"}
    B -->|Yes| C["Assigned to Support Member (Status = Assigned)"]
    B -->|No| D["Waiting Priority Queue (Status = Open, IsQueued = true)"]
    D -->|Capacity Frees| C

    C --> E["Support Team: Start Work (InProgress) and Resolve (Resolved)"]
    E -->|Frees Support Capacity| D
    E --> F{"Reporting Head / Admin: Review Resolved Ticket"}

    F -->|Reject with Remarks >= 5 chars| G["Status -> Reopened, Review = Rejected"]
    G --> E

    F -->|Approve Only| H["Review = Approved, Status = Resolved"]
    H -->|Creator / Head / Admin Closes| I["Status -> Closed"]

    F -->|Approve and Close| I
    I -->|Creator / Head / Admin Reopens| J["Status -> Reopened, Review -> Pending"]
    J --> C
```

### 5.3 Role Responsibilities & Permitted Actions Matrix

| Activity / Transition | Employee (Creator) | Support Team (Assignee) | Reporting Head (Own Dept) | Admin | Guard / Rule Enforced |
| --- | :---: | :---: | :---: | :---: | --- |
| **Create Ticket (`Open`)** | Yes | No | No | No | Generates `TKT-YYYY-NNNNN` via `TicketNumberSeq`; sets `ReviewStatus = Pending`; auto-assigns or queues. |
| **Edit Details** | `Open` / `Reopened` only | Assigned non-closed | No | Non-closed | Blocked once `Closed`. |
| **Start Work (`InProgress`)** | No | Assigned only | No | Yes | Valid from `Open`, `Assigned`, `Reopened`. |
| **Resolve (`Resolved`)** | No | Assigned only | No | Yes | Requires `ResolutionNotes` (>= 5 chars); frees Support capacity & triggers waiting-queue assignment; resets non-`NotRequired` `ReviewStatus` back to `Pending` so every new resolution is reviewed. |
| **Review / Approve / Reject** | No | No | Own dept, **`Resolved` only** | **`Resolved` only** | Cannot review `Open`/`Assigned`/`InProgress`/`Reopened` tickets before Support resolves them. `Rejected` requires `Remarks` (>= 5 chars) and automatically transitions **`Resolved -> Reopened`** back to Support. |
| **Close (`Closed`)** | Own ticket (`Resolved` + Approved) | **Never** (`403`) | Own dept (`Resolved` + Approved) | `Resolved` + Approved | **Only `Resolved` tickets** may be closed. Tickets with `ReviewStatus = Pending` or `Rejected` are **blocked** until approved. Support Team cannot close tickets. |
| **Approve & Close (1-Step)** | No | No | Own dept (`Resolved`) | `Resolved` | Approves `ReviewStatus = Approved` and closes `Resolved -> Closed` atomically; frees Support capacity if still assigned. |
| **Reopen (`Reopened`)** | Own ticket (`Closed` only) | No | Own dept (`Closed` only) | `Closed` only | Manual reopen is restricted strictly to `Closed` tickets (requires `Reason` >= 5 chars); `Resolved` tickets are returned to Support via **Review -> Reject**. Clears closure fields, resets `ReviewStatus -> Pending`, and checks assignee capacity. |
| **Public Comment / Attachments** | Own non-closed ticket | Assigned non-closed | Own dept (read attachments; comment non-closed) | Non-closed | Blocked on `Closed`; Internal notes visible to `SupportTeam`, `ReportingHead`, and `Admin` only. |

---

## 6. Architecture Implementation Roadmap

- **Phases 1–2 (Auth & RBAC):** JWT bearer authentication (`JwtTokenService`), salted password hashing, user/department CRUD, and backend policy enforcement (`Admin`, `SupportTeam`, `ReportingHead`, `Employee`).
- **Phases 3–6 (Ticket Lifecycle):** Ticket creation (`ITicketNumberGenerator` / `SqlTicketNumberGenerator`), validated file attachments, scoped search/filter/pagination, and backend-enforced workflow (`TicketWorkflowRules` + `TicketService`).
- **Phases 7–8 (Auto-Assignment Engine):** Eligibility and workload calculation against `SupportProfiles`, priority queue ordering (`Critical > High > Medium > Low`), waiting queue persistence, and automatic dequeue when support capacity frees up.
- **Phases 9–10 (Support & Reporting Head Dashboards):** Role-scoped support desk (`/support-dashboard`), reporting-head team review dashboard (`/reporting-head`), department approval/rejection workflow, and strict review-before-closure enforcement.
- **Phases 11–12 & 16 (Admin Dashboard, Notifications & Timeline):** Admin operational dashboard, in-app notifications, and chronological ticket activity timeline backed by `TicketAuditLogs`.
