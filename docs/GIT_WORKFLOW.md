# Git Workflow & Branching Guidelines

This document defines the branching, commit, and review conventions for the **IT Help Desk Ticketing System**, aligned with the incremental feature-wise delivery plan (`IT_Help_Desk_Project_Development_Plan_v1_1.docx`).

---

## 1. Branching Strategy

| Branch | Purpose | Rules |
| --- | --- | --- |
| `main` | Stable, demonstrable baseline at each phase/milestone gate. | Always builds cleanly and passes tests; no direct unreviewed pushes during feature work. |
| `feature/phase-<N>-<short-name>` | Feature branch for a planned development phase (backend + frontend + tests + docs). | Branched from `main`; merged back only after feature-level Definition of Done is met. |
| `fix/<issue-or-phase>` | Bug fixes identified during QA, integration, or regression phases. | Branched from `main`; includes reproduction/regression verification. |

### Recommended Phase Branch Names
- `feature/phase-0-setup-and-schema`
- `feature/phase-1-authentication`
- `feature/phase-2-users-and-roles`
- `feature/phase-3-ticket-creation`
- `feature/phase-4-attachments`
- `feature/phase-5-ticket-viewing`
- `feature/phase-6-ticket-workflow`
- `feature/phase-7-assignment-eligibility`
- `feature/phase-8-auto-assignment-queue`
- `feature/phase-9-support-dashboard`
- `feature/phase-10-reporting-head`
- `feature/phase-11-admin-dashboard`
- `feature/phase-12-notifications`
- `feature/phase-16-audit-timeline`

---

## 2. Commit Message Convention

Use **Conventional Commits** (`<type>(<scope>): <summary>`) in the imperative mood, keeping the subject line under 72 characters.

### Allowed Types
- `chore`: Repository setup, tooling, dependencies, configuration templates
- `feat`: New backend or frontend feature implementation
- `fix`: Bug fix or defect resolution
- `refactor`: Code restructuring without changing behavior
- `docs`: Documentation updates (`README.md`, `docs/`, API notes)
- `test`: Adding or updating unit/integration tests
- `db`: Database schema, EF Core migrations, or seed script updates

### Examples
```text
chore(setup): initialize phase 0 solution, angular app, and full database schema
feat(auth): implement jwt login endpoint and angular auth interceptor
feat(tickets): add ticket creation api with sequence number generation
feat(assignment): implement priority queue and support capacity auto-assignment
fix(workflow): reject invalid resolved-to-open transition without reopen action
docs(architecture): document clean architecture layers and database schema
```

---

## 3. Feature-Level Workflow (Per Phase)

1. **Pull latest `main`** and create the phase branch:
   ```powershell
   git checkout main
   git pull origin main
   git checkout -b feature/phase-1-authentication
   ```
2. **Implement incrementally:**
   - Backend domain/application/infrastructure changes + EF Core migrations (if schema changes)
   - Backend API endpoints, server-side validation, and authorization
   - Frontend Angular components, services, forms, and UI error/loading states
3. **Verify before committing:**
   - Backend builds with 0 errors and unit tests pass (`cd backend && dotnet build && dotnet test`)
   - Frontend builds and unit tests pass (`cd frontend && npx ng build --configuration development && npx ng test --watch=false`)
   - End-to-end API + UI flow tested manually or via automated tests
   - GitHub Actions CI passes for the pull request (backend build/tests and frontend production build/tests)
4. **Check `git status` and staged diff** to confirm no secrets are included:
   - Never commit `.env`, `appsettings.Development.json`, `appsettings.*.local.json`, or uploaded storage files (`Storage/`, `Uploads/`).
   - Commit templates (`.env.example`, `appsettings.Development.example.json`) instead of real credentials.
5. **Commit & merge** back to `main` after review/validation.

Configure branch protection or a ruleset for `main` to require both **Backend build and tests** and **Frontend build and tests** before merging.

---

## 4. Secret & Environment Hygiene Checklist

Before running `git add` / `git commit`, confirm:
- [ ] `.env` is ignored (`git status` does not list `.env`)
- [ ] `backend/src/HelpDesk.Api/appsettings.Development.json` is ignored
- [ ] `.env.example` and `appsettings.Development.example.json` contain placeholders only
- [ ] `backend/bin/`, `backend/obj/`, `frontend/node_modules/`, and `frontend/dist/` are ignored
