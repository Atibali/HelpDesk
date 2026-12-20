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

The current EF Core model contains **12 application tables** and the `dbo.TicketNumberSeq` sequence in `HelpDeskDb`. `InitialFullSchema` creates the initial tables, `AddTicketApprovalScopeIndex` adds the Reporting Head queue index, and `AddSupportMemberSkillsAndCrossDeptPermission` adds `SupportMemberSkills` and `SupportProfiles.CanHandleCrossDepartment` (see `backend/src/HelpDesk.Infrastructure/Persistence/Migrations/`). The migrations and model snapshot describe the current database shape.

> **Schema script drift:** `database/schema.sql` currently contains the initial schema and the approval-scope index, but does not yet include `AddSupportMemberSkillsAndCrossDeptPermission`. Do not treat that script as a complete representation of the current EF Core model until it is regenerated.

```mermaid
erDiagram
    Roles ||--o{ Users : "RoleId"
    Departments o|--o{ Users : "DepartmentId (nullable)"
    Users o|--o{ Departments : "ReportingHeadId (nullable)"
    Departments ||--o{ Tickets : "DepartmentId"
    Users ||--o| SupportProfiles : "UserId (unique)"
    SupportProfiles ||--o{ SupportMemberSkills : "SupportProfileId"
    Users ||--o{ Tickets : "CreatedByUserId"
    Users o|--o{ Tickets : "AssignedToUserId (nullable)"
    Users o|--o{ Tickets : "ReviewedByUserId (nullable)"
    Users o|--o{ Tickets : "ResolvedByUserId (nullable)"
    Users o|--o{ Tickets : "ClosedByUserId (nullable)"
    Tickets ||--o{ TicketAttachments : "TicketId"
    Tickets ||--o{ TicketComments : "TicketId"
    Tickets ||--o{ TicketAssignmentLogs : "TicketId"
    Tickets ||--o{ TicketAuditLogs : "TicketId"
    Tickets o|--o{ Notifications : "TicketId (nullable)"
    Users ||--o{ Notifications : "RecipientUserId"
    Users o|--o{ SystemSettings : "UpdatedByUserId (nullable)"
    Users o|--o{ TicketAssignmentLogs : "AssignedToUserId (nullable)"
    Users o|--o{ TicketAssignmentLogs : "PreviousAssignedToUserId (nullable)"
    Users o|--o{ TicketAuditLogs : "ActorUserId (nullable)"
    Users ||--o{ TicketAttachments : "UploadedByUserId"
    Users ||--o{ TicketComments : "AuthorUserId"
```

### Table responsibilities
- **Organization and identity:** `Roles` defines the seeded Employee, SupportTeam, ReportingHead, and Admin roles. `Users` references one role and optionally one department. `Departments` stores organizational scope and an optional assigned Reporting Head. `SupportProfiles` is an optional one-to-one extension of a support user; `SupportMemberSkills` stores that member's category skills. `SystemSettings` stores keyed operational configuration and the optional user who last updated each setting.
- **Ticket record:** `Tickets` stores the ticket number, title, description, category, priority, department, creator, optional assignee, workflow `Status`, intake `ReviewStatus`, review/resolution/closure actor and timestamp fields, resolution notes, reopen count, and SQL Server `RowVersion`. Assignment queue state is persisted in `IsQueuedForAssignment` and `QueuedAtUtc`.
- **Ticket history and collaboration:** `TicketAttachments` stores file metadata and storage references; `TicketComments` stores public comments and `IsInternalNote`; `TicketAssignmentLogs` records assignment, queue, and reassignment events; `TicketAuditLogs` stores chronological actor/action and before/after values, including an `IsRestricted` visibility marker; `Notifications` stores per-recipient messages and read state, with an optional link to a ticket.

### Design Decisions
- **Delete behavior and retained history:** Most user, department, and ticket ownership references use `DeleteBehavior.Restrict`/`NO ACTION`. Ticket attachments, comments, and assignment logs cascade with their ticket; audit logs restrict ticket deletion; deleting a ticket sets a notification's nullable `TicketId` to `NULL`. Skills cascade with their support profile. `TicketAuditLogs` uses a `bigint` key and stores actor/ticket-number snapshots; `IsRestricted` is used for visibility, not deletion.
- **Support eligibility and routing:** `SupportProfiles` stores availability, auto-assignment eligibility, per-member capacity (`MaxActiveTickets`, constrained to at least 1), cross-department permission, a legacy `SpecialtyCategory`, and `LastAssignedAtUtc`. Skill rows are unique per `(SupportProfileId, Category)`; when a profile has no skill rows, `SpecialtyCategory` supplies its effective skill. Auto-assignment prefers matching support in the ticket's department, then eligible cross-department support.
- **Concurrency and consistency:** `Tickets.RowVersion` supports optimistic concurrency. Intake review and queue processing use serializable database transactions and an in-process assignment semaphore; the semaphore coordinates requests only within one API process.
- **Query indexes:** Ticket indexes support unique ticket numbers, status/priority/creation sorting, queue ordering `(IsQueuedForAssignment, Priority, QueuedAtUtc)`, assignee/status workload queries, department/status lists, and department/review/status approval scope. The latter is `IX_Tickets_DepartmentId_ReviewStatus_Status`.
- **Atomic ticket numbers:** `dbo.TicketNumberSeq` starts at `1001` and increments by one; `SqlTicketNumberGenerator` combines the sequence with the configured prefix and year to produce unique human-readable numbers such as `TKT-2026-01001`.

---

## 4. Configuration & Secrets Strategy

- **Tracked templates:** `appsettings.json`, `appsettings.Development.example.json`, and `.env.example`.
- **Gitignored local secrets:** `.env`, `.env.*` (except `!.env.example`), `appsettings.Development.json`, and `appsettings.*.local.json`.
- ASP.NET Core configuration binds environment variables using the `__` hierarchy separator (for example, `ConnectionStrings__DefaultConnection` and `Jwt__SecretKey`).

---

## 5. Ticket Lifecycle, Roles & Review/Closure State Machine

Tickets have two distinct state dimensions:
- **Workflow status (`TicketStatus`):** `Open`, `Assigned`, `InProgress`, `Resolved`, `Closed`, or `Reopened`.
- **Intake review (`ReviewStatus`):** `Pending`, `Approved`, `Rejected`, or `NotRequired`. New employee tickets are always `Pending`; the normal workflow requires the department's assigned Reporting Head to review them before work starts. `NotRequired` is accepted by work/assignment guards but is not set by the normal ticket-creation or review flow.

Review is an **intake gate**, not a post-resolution quality review. Once approved, the ticket is routed to support or queued; after resolution, an authorized requester, Reporting Head, or Admin may close it without another review decision.

### 5.1 Ticket Workflow State Machine

```mermaid
stateDiagram-v2
    [*] --> Open: Employee creates (Review = Pending)
    Open --> Assigned: Reporting Head approves and auto-assignment finds support
    Open --> Open: Approved and queued if assignment is disabled or support is unavailable
    Open --> InProgress: Admin starts approved work
    Open --> Closed: Reporting Head rejects intake, terminal service side effect
    Assigned --> InProgress: Assigned Support or Admin starts work
    InProgress --> Assigned: Support or Admin returns work to Assigned
    Assigned --> Resolved: Assigned Support or Admin resolves
    InProgress --> Resolved: Assigned Support or Admin resolves
    Resolved --> Closed: Creator, assigned Reporting Head, or Admin closes
    Closed --> Reopened: Creator, assigned Reporting Head, or Admin reopens (not rejected)
    Reopened --> Assigned: Support or Admin changes work status
    Reopened --> InProgress: Assigned Support or Admin resumes work
    Reopened --> Resolved: Assigned Support or Admin resolves
```

An intake rejection is a terminal side effect rather than a `TicketWorkflowRules` transition: the Reporting Head sets `ReviewStatus = Rejected`, closes the ticket, records closure/review details, and clears assignment and queue fields. Rejected tickets cannot be reopened; the requester must submit a new ticket. Assignment on reopening can retain the current support member if still eligible and under capacity, otherwise it attempts reassignment and may queue the reopened ticket.

### 5.2 Intake Approval, Assignment & Queue Flow

```mermaid
flowchart TD
    A["Employee creates ticket (Open, Pending, unassigned)"] --> B{"Department has active assigned Reporting Head?"}
    B -->|No| B1["Keep Pending; notify Admins to assign a Reporting Head"]
    B -->|Yes| C["Assigned Reporting Head reviews Open + Pending ticket"]
    C -->|Reject; reason at least 5 chars| D["Rejected + Closed; clear assignment/queue; terminal"]
    C -->|Approve| E{"Auto-assignment enabled and eligible support available?"}
    E -->|Yes| F["Assign matching support; Status = Assigned"]
    E -->|No| G["Keep Status = Open; set assignment queue fields"]
    G -->|Queue processed when a match has capacity| F
    F --> H["Assigned Support or Admin starts work"]
    H --> I["InProgress; resolve with notes (at least 5 chars)"]
    I -->|Capacity freed; process waiting queue| G
    I --> J["Resolved"]
    J --> K["Creator / assigned Reporting Head / Admin closes"]
    K --> L["Closed"]
    L -->|Creator / assigned Reporting Head / Admin reopens with reason| M["Reopened; retain or reassign support"]
    M --> H
```

Auto-assignment considers active SupportTeam users with an available, eligible profile, capacity, and a matching category skill. It prefers same-department candidates; cross-department candidates are fallback-only and must allow cross-department work. The candidate with the lowest active workload is preferred, with last-assigned time and stable identifiers as tie-breakers. The waiting queue orders by `Critical > High > Medium > Low`, then oldest queue time, creation time, and ticket ID. `Assigned`, `InProgress`, and `Reopened` count toward active support capacity; resolving or closing a still-assigned ticket triggers queue processing.

### 5.3 Role Responsibilities & Permitted Actions Matrix

| Activity / Transition | Employee (Creator) | Support Team (Assignee) | Reporting Head (Own Dept) | Admin | Guard / Rule Enforced |
| --- | :---: | :---: | :---: | :---: | --- |
| **Create Ticket** | Yes | No | No | No | Only an active Employee with an active department can create one. Starts `Open` + `Pending`, unassigned; notifies the assigned active Reporting Head, or Admins if none is available. |
| **Review intake** | No | No | Assigned Reporting Head; own department | No | Only `Open` + `Pending` tickets. Approval starts auto-assignment/queueing. Rejection requires a reason of at least 5 characters and closes the ticket terminally. Review is not repeated after resolution. |
| **Edit details** | Own `Open` / `Reopened` ticket | Assigned ticket, while not closed/rejected | No | Any ticket, while not closed/rejected | Employee edits are limited to `Open` / `Reopened`; support edits are limited to tickets assigned to that member. |
| **Start / change work status** | No | Assigned ticket only | No | Yes | Support or Admin may change work status only along allowed transitions and after review is Approved or NotRequired. Admin may start from `Open`; support work requires assignment. |
| **Resolve** | No | Assigned ticket only | No | Yes | Requires an allowed transition and resolution notes of at least 5 characters; Pending/Rejected tickets cannot be resolved. Frees active capacity and processes the waiting queue. |
| **Close** | Own `Resolved` ticket | **Never** (`403`) | Own department, `Resolved` ticket | Any `Resolved` ticket | Review must be Approved or NotRequired. This is a separate closure action after resolution; intake rejection is the only path that directly closes an unworked ticket. |
| **Reopen** | Own `Closed` ticket | No | Own department, `Closed` ticket | Any `Closed` ticket | Requires a reason of at least 5 characters; rejected tickets cannot be reopened. Clears closure fields, increments `ReopenCount`, and retains or reassigns support based on eligibility/capacity. |
| **Comment / internal note** | Own visible, non-closed, non-rejected ticket; public only | Assigned, non-closed, non-rejected ticket | Own department, non-closed, non-rejected ticket | Any non-closed, non-rejected ticket | Only non-Employee roles can post internal notes; employees do not see internal notes. Closed/rejected tickets do not accept comments. |
| **Attachments** | Upload to own non-closed, non-rejected ticket | Upload to assigned non-closed, non-rejected ticket | Read within department scope | Upload/read across tickets | Upload/delete is blocked for closed/rejected tickets. Non-admin deletion is limited to the uploader; file validation and storage are handled by the attachment service. |

---

## 6. Architecture Implementation Roadmap

- **Phases 1–2 (Auth & RBAC):** JWT bearer authentication (`JwtTokenService`), salted password hashing, user/department CRUD, and backend policy enforcement (`Admin`, `SupportTeam`, `ReportingHead`, `Employee`).
- **Phases 3–6 (Ticket Lifecycle):** Ticket creation (`ITicketNumberGenerator` / `SqlTicketNumberGenerator`), validated file attachments, scoped search/filter/pagination, and backend-enforced workflow (`TicketWorkflowRules` + `TicketService`).
- **Phases 7–8 (Auto-Assignment Engine):** Eligibility and workload calculation against `SupportProfiles`, priority queue ordering (`Critical > High > Medium > Low`), waiting queue persistence, and automatic dequeue when support capacity frees up.
- **Phases 9–10 (Support & Reporting Head Dashboards):** Role-scoped support desk (`/support-dashboard`), reporting-head team review dashboard (`/reporting-head`), department approval/rejection workflow, and strict review-before-closure enforcement.
- **Phases 11–12 & 16 (Admin Dashboard, Notifications & Timeline):** Admin operational dashboard, in-app notifications, and chronological ticket activity timeline backed by `TicketAuditLogs`.
