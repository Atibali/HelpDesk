# Authorization Matrix (Draft)

This draft reflects the current API controller policies and service-level checks. It is a test baseline, not a substitute for confirming the product's intended permissions. A JWT must be valid and the account active where the service checks account state. Controller policy failures return `401` for missing/invalid authentication and `403` for an authenticated role mismatch.

## Role and endpoint matrix

| Endpoint group | Anonymous | Employee | SupportTeam | ReportingHead | Admin | Additional scope |
|---|---:|---:|---:|---:|---:|---|
| `GET /api/health` | Allow | Allow | Allow | Allow | Allow | Reports API/database status; response includes environment and schema table count. |
| `POST /api/auth/login` | Allow | Allow | Allow | Allow | Allow | Invalid credentials return `401`. |
| `GET /api/auth/me`, `POST /api/auth/logout` | `401` | Allow | Allow | Allow | Allow | Any authenticated user. |
| `GET /api/departments` | `401` | Allow | Allow | Allow | Allow | Non-admins see active departments; a ReportingHead sees only their own department when assigned. Admin sees all. |
| `POST /api/departments`, `PUT /api/departments/{id}` | `401` | `403` | `403` | `403` | Allow | Admin only. |
| Tickets: list, details, create, update, status, resolve, reopen, close, comments | `401` | Allow* | Allow* | Allow* | Allow | `*` Service rules apply per ticket and action; see ticket scopes below. |
| `POST /api/tickets/{id}/review` | `401` | `403` | `403` | Allow* | `403` | `*` `ReportingHeadOnly` policy (`Admin` gets `403`); ReportingHead must belong to the ticket department and ticket must be `Open` (`Pending` review). |
| Ticket attachments: list, upload, download, delete | `401` | Allow* | Allow* | Allow* | Allow | `*` Service checks the actor's access to the parent ticket and the requested action. |
| `GET /api/notifications`, `PATCH /api/notifications/{id}/read`, `POST /api/notifications/read-all` | `401` | Allow | Allow | Allow | Allow | Operations use the authenticated user ID; records must remain user-scoped. |
| `GET /api/support/me`, `/dashboard`, `/assigned-tickets`; `PATCH /api/support/me/availability` | `401` | `403` | Allow | `403` | `403` | Exact `SupportTeam` role is required by these routes. |
| `GET /api/support`, `/eligible`; `PUT /api/support/members/{userId}`, `/settings`; `GET /api/support/queue`; `POST /api/support/queue/process` | `401` | `403` | `403` | `403` | Allow | Admin only. |
| `GET /api/reporting-head/dashboard`, `/tickets` | `401` | `403` | `403` | Allow* | Allow | `*` ReportingHead is limited to their department; Admin may select a department. |
| `GET /api/roles` | `401` | `403` | `403` | Allow | Allow | ReportingHead or Admin. |
| `GET /api/users`, `GET /api/users/{id}` | `401` | `403` | `403` | Allow* | Allow | `*` ReportingHead is limited to users in their department. |
| `POST /api/users`, `PUT /api/users/{id}`, `PATCH /api/users/{id}/status`, `POST /api/users/{id}/reset-password` | `401` | `403` | `403` | `403` | Allow | Admin only. |

## Ticket resource and action scopes

These are enforced in the ticket service after the common `[Authorize]` controller gate:

| Role | Ticket visibility | Ticket updates and actions |
|---|---|---|
| Employee | Tickets created by that employee. | Can edit own tickets while `Open` or `Reopened`; can reopen or close own tickets when workflow/review state permits. Cannot change work status, resolve, or review. |
| SupportTeam | Tickets assigned to that support member. | Can edit assigned tickets and change work status/resolve them. Cannot reopen, close, or review tickets. |
| ReportingHead | Tickets in the ReportingHead's assigned department. | Can review, reopen, or close tickets in that department when workflow state permits. Cannot edit ticket details or manage support work status. |
| Admin | All tickets. | Can edit, change work status, resolve, reopen, and close tickets. Cannot review/approve intake tickets (`ReportingHeadOnly`). |

Workflow constraints still apply (for example, only `Open` tickets can be reviewed for intake approval, only `Resolved` tickets can be closed, and a pending/rejected review cannot be closed). For nonexistent versus inaccessible resource IDs, assert the service's documented/current response rather than assuming a uniform `403` or `404`.

## Security test cases

| ID | Priority | Test | Expected result | Status |
|---|---|---|---|---|
| AUTH-001 | P0 | Call a protected route without a bearer token. | `401`; no protected data is returned. | Automated; passed in the latest 25-test local run. |
| AUTH-002 | P0 | Call admin-only routes as Employee, SupportTeam, and ReportingHead. | `403`; Admin succeeds. | Representative GETs automated and passed; mutation-route coverage remains. |
| AUTH-003 | P0 | Call ReportingHead/Admin routes as Employee and SupportTeam. | `403`; ReportingHead/Admin succeed. | Representative GETs automated and passed. |
| AUTH-004 | P0 | Call SupportTeam-only self-service routes as other roles, including Admin. | `403`; SupportTeam succeeds. | Representative GET automated and passed. |
| AUTH-005 | P0 | Confirm an Employee cannot read another employee's ticket; a SupportTeam member cannot read an unassigned ticket. | No cross-user ticket data; forbidden/not-found response consistent with the chosen disclosure policy. | Requires isolated ticket fixtures. |
| AUTH-006 | P0 | Attempt to query another department as a ReportingHead through reporting, user, ticket, and department endpoints. | No data outside the ReportingHead's assigned department; cross-department detail access denied. | Requires at least two departments and role accounts. |
| AUTH-007 | P0 | Try each ticket mutation as an unassigned SupportTeam member, unrelated Employee, and wrong-department ReportingHead. | `403` (or agreed non-disclosing `404`); ticket state and audit trail unchanged. | Requires isolated ticket fixtures. |
| AUTH-008 | P1 | Verify employees cannot see internal notes while authorized support/admin users can, and cannot create an internal note by setting the request flag. | Internal notes are omitted from employee list/detail responses; an Employee comment request is stored as a public comment. | Requires internal-note fixture. |
| AUTH-009 | P1 | Use one user's notification ID with another user's token for read/read-all operations. | No other user's notification is changed or disclosed. | Requires two-user notification fixture. |
| AUTH-010 | P1 | Access/download/delete an attachment using an unauthorized ticket or attachment ID. | No attachment metadata/content is disclosed or changed. | Requires attachment fixture. |
| AUTH-011 | P1 | Call protected endpoints with malformed, expired, wrong-signature, and wrong-audience JWTs. | `401`; no service operation occurs. | Automated in `tests/api/specs/jwt-security.spec.js` and `JwtTokenServiceTests.cs`. |
| AUTH-012 | P1 | Use a token for an account deactivated after token issuance against an endpoint that rechecks account status (for example, `GET /api/tickets`). | `403`; no ticket data is returned. | Requires account-status fixture. |

## Follow-up / assumptions to confirm

- `SupportOrAdmin` is registered as a policy but is not currently attached to a controller action. The matrix follows the actual route attributes, including the exact `SupportTeam` requirement on support self-service routes.
- Confirm whether Admin is intentionally excluded from SupportTeam self-service routes (`/api/support/me`, dashboard, assigned tickets, and availability).
- Confirm the intended public exposure of `/api/health`, which includes environment and schema metadata.
- Add isolated data setup/cleanup for cross-user and cross-department tests before automating AUTH-005 through AUTH-010 and AUTH-012.
