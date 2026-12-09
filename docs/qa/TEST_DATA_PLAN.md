# QA Test Data Plan

> **Purpose:** Defines all baseline seeded records, test-created fixtures (users, tickets, comments, attachments), scenario-to-data mappings across **Sprint 1 (Phases 0–2)** and **Sprint 2 (Phases 3–7)**, and repeatable database/file-storage reset procedures.

---

## 1. Baseline Seed Data (Automatic on Migration & Dev Startup)

### 1.1 Reference Data (EF Core Configuration Seeds)
| Entity | Seeded Keys & Values | Source |
|---|---|---|
| **Roles** | `1 = Employee`, `2 = SupportTeam`, `3 = ReportingHead`, `4 = Admin` | `RoleConfiguration.cs` |
| **Departments** | `1 = IT` (`Information Technology`), `2 = ENG` (`Engineering`), `3 = HR` (`Human Resources`), `4 = FIN` (`Finance`), `5 = OPS` (`Operations`) | `DepartmentConfiguration.cs` |
| **SystemSettings** | `DefaultSupportCapacity = 3`, `AutoAssignmentEnabled = true`, `MaxAttachmentSizeBytes = 10485760` (10 MB), `AllowedAttachmentExtensions = .pdf,.png,.jpg,.jpeg,.txt,.log,.docx,.xlsx`, `TicketNumberPrefix = TKT` | `SystemSettingConfiguration.cs` |
| **Sequence** | `dbo.TicketNumberSeq` (`START WITH 1001`, `INCREMENT BY 1`, generates `TKT-1001`, `TKT-1002`, ...) | `schema.sql` / EF Migration |

### 1.2 Development Seed Users (`DatabaseSeeder.SeedDevelopmentUsersAsync`)
All seeded development accounts use the default password **`Password123!`** and start with `IsActive = true`:

| Seed Alias | Employee Code | Email | Role | Department | SupportProfile / Notes |
|---|---|---|---|---|---|
| `U-ADMIN` | `EMP-0001` | `admin@helpdesk.local` | `Admin` | `IT` (`1`) | Full system & user administration |
| `U-SUP1` | `EMP-0002` | `support1@helpdesk.local` | `SupportTeam` | `IT` (`1`) | `SupportProfile`: `IsAvailable = true`, `IsEligibleForAutoAssign = true`, `MaxActiveTickets = 3` |
| `U-HEAD-ENG` | `EMP-0003` | `head.eng@helpdesk.local` | `ReportingHead` | `ENG` (`2`) | Assigned as `Departments.ReportingHeadId` for `ENG` (`2`) |
| `U-EMP1` | `EMP-0004` | `employee1@helpdesk.local` | `Employee` | `ENG` (`2`) | Standard requester in `Engineering` |

---

## 2. Dynamic Test Fixtures (Created During QA Execution)

Because `DatabaseSeeder` creates one `SupportTeam` user and one `Employee` user by default, negative/cross-user isolation and multi-agent eligibility tests require creating controlled ephemeral records during test setup (or inside unit-test InMemory fixtures).

### 2.1 Ephemeral QA User Fixtures
| Fixture ID | Suggested Email | Role | Department | Used By Scenarios |
|---|---|---|---|---|
| `FIX-EMP2` | `qa.emp2@helpdesk.local` | `Employee` | `IT` (`1`) or `HR` (`3`) | Cross-employee ticket & attachment access-denial (`403`), cross-department `ReportingHead` visibility isolation |
| `FIX-SUP2` | `qa.sup2@helpdesk.local` | `SupportTeam` | `IT` (`1`) | Multi-member assignment eligibility, workload comparison, unassigned-support denial (`403`) on another support agent's ticket |
| `FIX-INACTIVE` | `qa.disabled@helpdesk.local` | `Employee` | `ENG` (`2`) | Disabled-user login rejection (`401`/`403`), inactive support exclusion from eligible candidates |
| `FIX-HEAD-HR` | `qa.head.hr@helpdesk.local` | `ReportingHead` | `HR` (`3`) | Department reassignment validation (`Departments` PUT/POST) |

### 2.2 Attachment Test Files (Local QA Fixture Pack)
Store a clean local fixture pack outside `Storage/Attachments` before running Phase 4 tests:

| File Fixture | Filename | Size | Extension | Expected Outcome |
|---|---|---|---|---|
| `ATT-VALID-LOG` | `vpn-error.log` | ~2 KB | `.log` | **200/201 Pass** — uploads, lists, downloads, deletes |
| `ATT-VALID-PNG` | `screenshot.png` | ~50 KB | `.png` | **200/201 Pass** — valid image upload & download |
| `ATT-VALID-PDF` | `invoice.pdf` | ~100 KB | `.pdf` | **200/201 Pass** — valid document upload |
| `ATT-BAD-EXT` | `payload.exe` | ~1 KB | `.exe` | **400 Fail** — rejected by extension whitelist |
| `ATT-OVERSIZE` | `oversize-11mb.txt` | > 10,485,760 bytes | `.txt` | **400 Fail** — rejected against `MaxAttachmentSizeBytes` |
| `ATT-EMPTY` | `empty.txt` | 0 bytes | `.txt` | **400 Fail** — rejected as empty file |
| `ATT-BATCH-6` | `f1.txt` .. `f6.txt` | ~1 KB each | `.txt` | **400 Fail on 6th** — enforces `Storage:MaxFilesPerTicket = 5` |

---

## 3. Scenario-to-Data Matrix (Tests -> Seed Users & Tickets)

### 3.1 Sprint 1 (Phases 0–2) Test Data Mapping
| Test Area / ID Group | Accounts Used | Target Data / Setup State |
|---|---|---|
| **Health & Bootstrap (`P0-*`)** | Unauthenticated | SQL Server `HelpDeskDb` migrated; `DatabaseSeeder` completed |
| **Auth Login / Token / Logout (`P1-AUTH-*`)** | `U-EMP1`, `U-ADMIN`, `FIX-INACTIVE` | Valid credentials (`Password123!`), wrong password negative check, disabled user rejection, `/api/auth/me` & `/api/auth/logout` |
| **Route Guards & Interceptor (`P1-UI-*`)** | `U-EMP1`, `U-SUP1`, `U-HEAD-ENG`, `U-ADMIN` | Verify `Bearer` token attached, `guestGuard` redirects logged-in user away from `/login`, `roleGuard` blocks `/admin`, `/team`, `/support-capacity` for unauthorized roles |
| **User & Department CRUD (`P2-USR-*`, `P2-DEPT-*`)** | `U-ADMIN`, `U-HEAD-ENG`, `FIX-EMP2`, `FIX-SUP2` | Admin creates/edits/resets password & toggles active status; Admin self-deactivation blocked; `U-HEAD-ENG` only sees `ENG` users |

### 3.2 Sprint 2 (Phases 3–7) Test Data Mapping
| Test Area / ID Group | Accounts Used | Ticket & Attachment Fixture State |
|---|---|---|
| **Ticket Creation (`P3-TKT-*`)** | `U-EMP1` (`ENG`), `U-ADMIN` | Create tickets across categories/priorities (`Low`, `Medium`, `High`, `Critical`); verify `TKT-1001+` sequence formatting & validation errors on missing fields |
| **Attachments (`P4-ATT-*`)** | `U-EMP1` (creator), `FIX-EMP2` (other employee), `U-HEAD-ENG` (creator's dept head), `U-SUP1` (support), `U-ADMIN` | Upload `ATT-VALID-LOG/PNG/PDF` onto `U-EMP1`'s ticket; verify `FIX-EMP2` denied access (`403`), `U-HEAD-ENG` read/download allowed & delete blocked, `ATT-BAD-EXT`/`ATT-OVERSIZE`/`ATT-BATCH-6` rejected |
| **Ticket Viewing & Filtering (`P5-VIEW-*`)** | `U-EMP1`, `FIX-EMP2`, `U-HEAD-ENG`, `U-SUP1`, `U-ADMIN` | Mix of tickets created by `U-EMP1` (`ENG`) and `FIX-EMP2` (`IT`/`HR`) across `Open`, `InProgress`, `Resolved`, `Closed`; verify role scoping, search text, priority/status filters, sorting, pagination, and internal comment hiding from `Employee` |
| **Ticket Workflow (`P6-WF-*`)** | `U-EMP1` (creator), `U-SUP1` (assignee), `FIX-SUP2` (unassigned support), `U-ADMIN` | Full lifecycle (`Open` -> `InProgress` -> `Resolved` -> `Closed`, and `Resolved` -> `Reopened` -> `InProgress`); invalid transitions rejected; `Employee` blocked from resolving; `FIX-SUP2` blocked from modifying `U-SUP1`'s ticket; `TicketAuditLogs` & `TicketComments` verified |
| **Assignment Eligibility (`P7-ELIG-*`)** | `U-SUP1` (`MaxActiveTickets=3`), `FIX-SUP2` (`MaxActiveTickets=3`), `U-ADMIN` | Active workload counts (`Open`/`InProgress`/`Reopened` tickets), toggle `/api/support/me/availability`, update `MaxActiveTickets`, toggle `AutoAssignmentEnabled` system setting, verify eligible candidate filtering & ordering |

---

## 4. Data Reset Procedures

### 4.1 Reset Transactional Data Only (Recommended Between Sprint 2 Test Cycles)
Preserves seeded `Roles`, `Departments`, `SystemSettings`, and the 4 baseline users (`EMP-0001`..`EMP-0004`), while wiping tickets, attachments, workflow logs, and any ephemeral `qa.*` users:

```sql
USE HelpDeskDb;
GO

BEGIN TRANSACTION;

DELETE FROM dbo.Notifications;
DELETE FROM dbo.TicketAssignmentLogs;
DELETE FROM dbo.TicketAuditLogs;
DELETE FROM dbo.TicketAttachments;
DELETE FROM dbo.TicketComments;
DELETE FROM dbo.Tickets;

-- Remove ephemeral QA SupportProfiles and Users created during tests
DELETE FROM dbo.SupportProfiles
WHERE UserId IN (SELECT Id FROM dbo.Users WHERE Email LIKE 'qa.%');

DELETE FROM dbo.Users
WHERE Email LIKE 'qa.%';

-- Reset baseline support agent profile & system settings to clean defaults
UPDATE dbo.SupportProfiles
SET IsAvailable = 1,
    IsEligibleForAutoAssign = 1,
    MaxActiveTickets = 3
WHERE UserId = (SELECT Id FROM dbo.Users WHERE EmployeeCode = 'EMP-0002');

UPDATE dbo.SystemSettings SET SettingValue = '3' WHERE SettingKey = 'DefaultSupportCapacity';
UPDATE dbo.SystemSettings SET SettingValue = 'true' WHERE SettingKey = 'AutoAssignmentEnabled';

-- Reset ticket numbering sequence to start cleanly at TKT-1001
ALTER SEQUENCE dbo.TicketNumberSeq RESTART WITH 1001;

COMMIT TRANSACTION;
```

After running the SQL script, clear physical uploaded files on disk (Windows PowerShell from repo root):

```powershell
if (Test-Path "backend\src\HelpDesk.Api\Storage\Attachments") {
    Get-ChildItem "backend\src\HelpDesk.Api\Storage\Attachments" -Force | Remove-Item -Recurse -Force
}
```

### 4.2 Full Clean Database Rebuild (Before Major Milestones / Fresh Environment Setup)
1. Stop the running backend API (`Ctrl+C` on port `5158`).
2. Delete `backend\src\HelpDesk.Api\Storage\Attachments\*`.
3. Drop and re-apply EF Core migrations from `backend/`:
   ```powershell
   dotnet ef database drop --force --project src/HelpDesk.Infrastructure --startup-project src/HelpDesk.Api
   dotnet ef database update --project src/HelpDesk.Infrastructure --startup-project src/HelpDesk.Api
   ```
4. Start the API once in `Development` mode (`dotnet run --project src/HelpDesk.Api`) so `DatabaseSeeder.SeedDevelopmentUsersAsync` re-populates `EMP-0001`..`EMP-0004`.
5. Clear browser `localStorage` (`helpdesk_auth_session`) before starting UI tests.
