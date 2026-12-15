# Exploratory Session Notes - 2026-12-15

## Environment

- API: `http://localhost:5158`
- API health: healthy; Development environment and database reported healthy
- Frontend: `http://localhost:4200`
- Seed employee: `employee1@helpdesk.local`
- Seed support: `support1@helpdesk.local`
- Seed reporting head: `head.eng@helpdesk.local`
- Seed admin: `admin@helpdesk.local`
- Browser: integrated Chromium/Playwright session

## Charters

1. **Ticket creation boundary charter**
   - Explore required fields, category selection, title/description limits, and successful submission.
   - Verify that browser validation prevents empty and over-length values and that server validation rejects invalid API payloads.

2. **Submission resilience charter**
   - Interrupt a ticket POST request and refresh a ticket form during entry.
   - Verify whether entered data remains available or is lost and whether the user receives a clear result.

3. **Ticket lifecycle charter**
   - Follow ticket data from creation through assignment, work status, resolution, review, and closure.
   - Compare UI-observed state and API-observed state.

4. **Authorization and response charter**
   - Re-run the role-gated authorization matrix.
   - Exercise ticket API validation and lifecycle response codes.

## Areas Covered

- Employee sign-in and dashboard navigation
- Empty ticket submission
- Title length boundary: 201 characters attempted
- Description length boundary: 4001 characters attempted
- Ticket creation at UI boundaries
- Ticket detail view after creation
- Page refresh on creation form and detail route
- Forced network interruption during ticket submission
- API empty and over-length payload validation
- API ticket creation
- API status change, resolution, review, and close
- Role-gated Playwright API authorization suite
- Backend unit test suite

## Reproducible Results

| Area | Result |
|---|---|
| API health | Passed: API and database reported healthy. |
| Empty UI submission | Browser validation displayed `Title is required`, `Description is required`, and `Please select a category`; no API request was submitted. |
| 201-character title input | Browser enforced the `maxlength=200` HTML constraint; resulting value was 200 characters and the UI showed `200/200`. |
| 4001-character description input | Browser enforced the `maxlength=4000` HTML constraint; resulting value was 4000 characters and the UI showed `4000/4000`. |
| Maximum-size UI creation | A 200-character title and 3994-character description were created successfully. UI reported ticket `TKT-2026-01015` as Assigned to Alex Support. |
| API empty ticket payload | HTTP `400`. |
| API title/description overlength payload | HTTP `400`. |
| Valid API ticket creation | HTTP `2xx`; ticket ID `35` created. |
| Lifecycle with Admin and ReportingHead | InProgress: `2xx`; Resolved: `2xx`; Review and close: `2xx`; final status: Closed. |
| Support mutation on a ticket not assigned to that support account | HTTP `403` for status change and resolution. |
| Refresh on `/tickets/new` | Unsaved title, description, category, and priority state were lost. The browser showed an empty form after reload. |
| Refresh on `/tickets/34` | Ticket detail route reloaded successfully with ticket metadata and assignment activity. |
| Interrupted ticket POST | Request failed with `net::ERR_FAILED`; UI showed `Failed to fetch`, preserved the title, description, and category, and re-enabled submission controls. |
| Authorization matrix | 25/25 Playwright tests passed. |
| Backend unit suite | 48/48 tests passed. |

## Bugs

No definite new product defect remains open from this session.

## Unexpected Behavior / UX Findings

1. **Refresh of an unfinished ticket form loses all draft fields** - **Fixed**
   - Steps: open `/tickets/new`, enter title/description/category, reload the browser.
   - Observed before fix: all fields reset to defaults with no unsaved-draft warning.
   - Fix: title, description, category, and priority now autosave to session storage and restore after refresh.
   - Verification: browser retest restored title, description, category, and priority after reload. Component regression coverage passed (`2/2`).

2. **Interrupted submission exposes a raw browser/network message** - **Fixed**
   - Steps: fill a valid ticket, interrupt the POST request.
   - Observed before fix: `Failed to fetch` is shown after `net::ERR_FAILED`.
   - Fix: status `0` network failures now show an actionable connection-interruption message and preserve entered values.
   - Verification: browser retest showed `Connection interrupted. Your entered values are preserved on this page. Check your connection and retry.`; title and description remained populated.

## Questions

1. Should `/tickets/new` preserve draft data across refresh using local storage or session state?
2. Is the refresh draft-loss behavior intentional, or should a browser before-unload warning be added?
3. Should interrupted submission display a product-level message such as "Connection lost. Your entered values are saved on this page; retry when the connection returns."?
4. Can support/status mutation tests use an isolated support ticket fixture to prove the 403-allow boundary beyond role-gated GET coverage?
5. For cross-department and cross-user ticket access, should inaccessible IDs consistently return `403`, `404`, or an agreed non-disclosing alternative?

## Follow-up Test Backlog

- AUTH-005: employee/support cross-ticket isolation with isolated fixtures
- AUTH-006: cross-department reporting/user/ticket access
- AUTH-007: mutations by unassigned support, unrelated employee, and wrong-department reporting head
- AUTH-008: employee internal-note visibility and request tampering
- AUTH-009: notification ID user isolation
- AUTH-010: unauthorized attachment metadata/content/delete
- AUTH-011: malformed, expired, wrong-signature, and wrong-audience JWTs
- AUTH-012: deactivated-account token re-check
