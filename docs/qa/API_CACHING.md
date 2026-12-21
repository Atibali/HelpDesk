# API and Frontend Caching

This document describes the caching implemented in the Help Desk application. Caching is applied at two layers:

- The ASP.NET Core API caches selected computed responses to reduce repeated database work.
- The Angular frontend shares and briefly reuses selected HTTP responses to reduce repeat network requests.

Both layers use bounded lifetimes and invalidate entries after relevant changes. Ticket lists and ticket details are intentionally not cached in the frontend so those views continue to show current status and assignment data.

## Backend caching

The backend uses `IMemoryCache` through the reusable `IAppCache` abstraction. It is an in-process cache and is appropriate for the current single API instance. Cache groups use versioned keys, so invalidation makes old entries unreachable and the next read recalculates the response.

| Response | Lifetime | Cache scope |
| --- | ---: | --- |
| Admin dashboard statistics | 3 minutes | Global admin dashboard |
| Reporting Head dashboard | 3 minutes | Current user and role, department, and requested department |
| Support dashboard | 2 minutes | Support user and paging, status, active-only, and search parameters |
| Support capacity overview | 2 minutes | Shared support overview |
| Assignment queue overview | 2 minutes | Queue/log paging parameters and log inclusion setting |
| Department lookup | 10 minutes | Current user and authorization scope |

The cached objects are service DTO/results, not raw database entities. Existing authorization and visibility checks remain in the feature services. Department filtering is applied before the response is cached, and user-specific dashboard keys prevent responses from being reused across users or departments.

### Backend invalidation

Successful writes invalidate the cache groups that depend on the changed information:

- Ticket create/update, status transitions, resolution, reopening, closing, review, comments, and assignment-related writes invalidate admin, reporting, support workload, and queue views.
- Queue processing invalidates support workload, queue, and admin dashboard data when it assigns tickets.
- Support availability, member configuration, and capacity settings invalidate support workload, queue, and admin dashboard data.
- Department create/update invalidates department lookups and admin/reporting/support overview data.
- User create/update/status changes invalidate department lookups and dashboard/workload data.
- Admin system settings changes invalidate the admin dashboard and related support/queue summaries.

Cache misses for the same key are serialized inside the cache service. Concurrent requests wait for the first factory to complete instead of issuing duplicate database work.

## Frontend caching

Angular uses `ResponseCacheService`, which stores shared observables using RxJS `shareReplay(1)`. Concurrent subscribers share an in-flight request. A completed successful HTTP response remains reusable until its TTL expires or it is explicitly invalidated. HTTP errors remove the entry.

| Response | Lifetime | Cache key scope |
| --- | ---: | --- |
| Admin dashboard | 30 seconds | User ID, role, and department |
| Support dashboard | 30 seconds | User ID, role, department, and dashboard filters |
| Reporting Head dashboard | 30 seconds | User ID, role, department, and requested department |
| Department lookup | 10 minutes | User ID, role, and department |

No cache is added to `getTickets`, `getTicketById`, ticket history, or other ticket read methods. They continue to call the API on each request.

### Frontend invalidation and security

- Department creation/update clears department lookup and dashboard entries.
- Successful ticket mutations clear admin, support, and reporting dashboard entries.
- Successful support availability/configuration/settings updates and queue processing clear dashboard entries.
- Admin settings and user changes clear dashboard entries.
- Logout, expired-session cleanup, and a change in the signed-in user ID, role, or department clear all cached frontend responses.

User and department scope are included in each personalized key. The service does not rely on a cached response as an authorization decision; the backend remains responsible for authorization.

## Performance effect

On a backend cache hit, the relevant feature service can return its cached DTO without repeating its dashboard aggregation or lookup queries. This reduces database query volume and the work required to calculate counts and summaries.

On a frontend cache hit, Angular can return a recent dashboard or lookup response without making another HTTP request. `shareReplay(1)` also combines simultaneous subscribers into one request. The largest gains are expected for frequently revisited dashboards and lookup data. The exact latency reduction depends on database load, network conditions, and how often entries are reused; no fixed speedup is guaranteed.

Invalidation means a successful mutation is reflected by the next relevant read rather than waiting for the normal expiry window. Entries also expire as a fallback for changes made outside the application’s mutation paths.

## Implementation map

### Backend

- `backend/src/HelpDesk.Application/Common/Interfaces/IAppCache.cs`
- `backend/src/HelpDesk.Application/Common/Services/MemoryAppCache.cs`
- `backend/src/HelpDesk.Infrastructure/DependencyInjection.cs`
- Department, user, support, assignment, admin, reporting, and ticket feature services under `backend/src/HelpDesk.Application` and `backend/src/HelpDesk.Infrastructure`

### Frontend

- `frontend/src/app/core/services/response-cache.service.ts`
- `frontend/src/app/core/services/auth.service.ts`
- `frontend/src/app/core/services/admin.service.ts`
- `frontend/src/app/core/services/support.service.ts`
- `frontend/src/app/core/services/reporting-head.service.ts`
- `frontend/src/app/core/services/user-management.service.ts`
- `frontend/src/app/core/services/ticket.service.ts` (mutation invalidation only; ticket reads are not cached)

## Verification

- Backend: `dotnet test backend/HelpDesk.slnx --no-restore` passed with 74 unit tests and 20 integration tests.
- Frontend: `npm.cmd test` passed with 24 test files and 61 tests.
- Coverage includes cache reuse, expiration, invalidation, scoped keys, concurrent cache misses, dashboard request reuse, ticket mutation invalidation, and Reporting Head department authorization.
