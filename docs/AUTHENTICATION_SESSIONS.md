# HelpDesk BFF Authentication Architecture

This document describes the HelpDesk browser-to-API authentication flow. Angular never receives an access token or refresh token. ASP.NET Core owns the authentication session and sends the browser an opaque HttpOnly cookie. The ticket behind that cookie is stored in SQL Server.

## Architecture

```mermaid
flowchart LR
    subgraph Browser[Browser: Angular]
      UI[Login, public home and role-aware dashboard routes]
      AS[AuthService: user profile and identity-bound CSRF token in memory]
      INT[HTTP interceptor: credentials, CSRF header and 401 routing]
      C[(HttpOnly session cookie)]
    end

    subgraph API[ASP.NET Core API]
      HTTPS[HTTPS redirection and security headers]
      AUTH[Cookie authentication and authorization]
      CSRF[Antiforgery validation middleware]
      CTRL[AuthController and protected API controllers]
      STORE[SqlAuthenticationTicketStore]
    end

    subgraph SQL[Existing SQL Server database]
      SES[(AuthenticationSessions)]
      APP[(HelpDesk users, roles, departments and tickets)]
    end

    subgraph DP[Shared durable deployment storage]
      RING[(Data Protection key ring)]
      CERT[Certificate protects key-ring files]
    end

    UI --> AS
    AS --> INT
    C -. browser-managed .-> INT
    INT -->|HTTPS API requests with credentials| HTTPS
    HTTPS --> AUTH
    AUTH --> CSRF
    CSRF --> CTRL
    CTRL -->|validate credentials, read profile/data| APP
    AUTH <-->|retrieve, renew, revoke ticket| STORE
    STORE --> SES
    STORE -->|protect and unprotect serialized ticket| RING
    CERT --> RING
```

## Login and request flow

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser / Angular
    participant A as ASP.NET Core API
    participant U as SQL user data
    participant S as SQL session store
    participant K as Data Protection key ring

    B->>A: GET /api/auth/csrf
    A-->>B: Antiforgery cookie (HttpOnly) and request token
    Note over B: Keep only the request token in AuthService memory
    B->>A: POST /api/auth/login + credentials + X-CSRF-TOKEN
    A->>A: Validate antiforgery token and rate limit
    A->>U: Check password and active account
    U-->>A: Valid user, role and department
    A->>A: Build authenticated claims ticket
    A->>K: Protect serialized ticket
    A->>S: Store protected ticket, key hash and expiry times
    A-->>B: User profile and opaque HttpOnly session cookie
    Note over B: Clear the anonymous CSRF request token after login
    B->>B: Navigate to safe return URL or role dashboard

    B->>A: GET /api/auth/me or protected API, cookie included
    A->>K: Unprotect opaque cookie reference as needed
    A->>S: Retrieve ticket by session key hash
    S-->>A: Protected ticket, if not expired or revoked
    A->>A: Authenticate claims and enforce endpoint authorization
    A-->>B: Profile or authorized API response

    B->>A: POST /api/auth/logout + cookie + X-CSRF-TOKEN
    A->>S: Delete the server-side session
    A-->>B: Expire session cookie
    B->>B: Clear profile and authenticated CSRF token
    B->>A: Next login starts with GET /api/auth/csrf
    A-->>B: New anonymous CSRF request token
```

### Login

1. Angular gets an antiforgery request token from `GET /api/auth/csrf`. ASP.NET Core also sets the antiforgery cookie.
2. Angular posts the email and password to `POST /api/auth/login`, with the request token in `X-CSRF-TOKEN`.
3. The API checks the CSRF token, applies IP-based login throttling, and validates the password and account status using the existing user data.
4. The API creates role and department claims, then asks ASP.NET Core cookie authentication to issue the session.
5. `SqlAuthenticationTicketStore` makes a random session key, stores only its SHA-256 hash with the Data Protection protected ticket in SQL Server, and returns the key to the cookie handler.
6. The browser receives the cookie and the necessary user profile. The API response does not contain an access token or refresh token.
7. Angular discards the CSRF request token used for anonymous login. It is bound to the anonymous identity and must not be reused for a later authenticated request.
8. If there is no valid `returnUrl`, Angular routes Employee to `/dashboard`, SupportTeam to `/support-dashboard`, ReportingHead to `/reporting-head`, and Admin to `/admin-dashboard`. A safe requested URL takes precedence.

### Authenticated requests and refresh

The Angular interceptor sends API requests with browser credentials. It attaches the in-memory CSRF request token to POST, PUT, PATCH, and DELETE requests. On each protected request, cookie authentication asks the ticket store to retrieve the session. SQL expiry checks reject and remove expired tickets. A normal GET to `/api/auth/me` after a page refresh rebuilds the Angular user state from the browser cookie; Angular does not need to persist authentication data in Local Storage or Session Storage.

ASP.NET Core sliding expiration renews active sessions. Store renewal runs in a serializable SQL transaction, updates only a still-valid session, and never moves the idle expiration beyond the original absolute expiration. The absolute session lifetime defaults to eight hours; the idle timeout defaults to 30 minutes.

### Logout and cleanup

`POST /api/auth/logout` requires both the session cookie and a valid CSRF request token. ASP.NET Core calls `ITicketStore.RemoveAsync`, deleting the SQL row, then expires the browser cookie. A replay of the old cookie cannot retrieve a ticket. Expired rows are also removed by the hosted cleanup service every 15 minutes; retrieval rejects expiry immediately without waiting for cleanup.

Angular clears its in-memory CSRF token when it clears the local session. The next login first requests a new CSRF token for the anonymous identity. This prevents the authenticated token used for logout from being reused by a later login and rejected with HTTP 400.

At application startup, Angular probes `/api/auth/me` to restore a session after a refresh. An expected 401 from that probe clears the local profile but does not redirect the public `/` route to login. Protected routes are redirected by their guards; protected API 401 responses still send the user to login.

## Cookies and CSRF

| Environment | Session cookie | Secure behavior | Other attributes |
|---|---|---|---|
| Development | `HelpDesk.Session` | `CookieSecurePolicy.SameAsRequest`; supports `http://localhost:4200` | HttpOnly, SameSite Strict, Path `/`, no Domain |
| Production | `__Host-HelpDesk.Session` | `CookieSecurePolicy.Always`; HTTPS redirection and HSTS remain enabled | HttpOnly, SameSite Strict, Path `/`, no Domain |

The Development cookie omits the `__Host-` prefix because browsers require `__Host-` cookies to be Secure, which prevents their use over local HTTP. The antiforgery cookie uses the matching environment policy and remains HttpOnly and SameSite Strict. CSRF validation remains active in both environments; SameSite is an additional control, not the only CSRF defense.

## SQL session storage

Migration [`20261221130000_AddAuthenticationSessions`](../backend/src/HelpDesk.Infrastructure/Persistence/Migrations/20261221130000_AddAuthenticationSessions.cs) creates `AuthenticationSessions` in the existing SQL Server database. The table contains:

- `SessionKeyHash`: SHA-256 hash of the random key; the raw key is not stored.
- `ProtectedTicket`: Data Protection protected serialized authentication ticket.
- `CreatedAtUtc`, `IdleExpiresAtUtc`, and `AbsoluteExpiresAtUtc`.
- `Version`: SQL row version for concurrent updates.
- Indexes on both expiry columns for cleanup and expiry processing.

The migration was applied to the configured Development database `HelpDeskDb`. The migration history and table/index metadata were checked directly in SQL Server. No database was dropped or reset.

## Data Protection across API instances

The API persists Data Protection keys under `DataProtection:KeyRingPath` and uses the stable `DataProtection:ApplicationName` (default `HelpDesk`). Production startup requires an explicit key-ring path and certificate configuration. The certificate with its private key encrypts key-ring files at rest. All instances must use the same path, application name, and compatible certificate/key material so they can read each other's protected tickets and cookies.

## Authorization and request pipeline

Cookie authentication reconstructs the server-issued claims. ASP.NET Core authorization policies and endpoint attributes enforce role boundaries; Angular guards only control navigation and are not the security boundary. The existing roles are Employee, SupportTeam, ReportingHead, and Admin. Domain services continue to apply the existing ownership and department-level data access rules.

The request pipeline applies security headers and exception handling, HTTPS redirection, exact-origin credentialed CORS, rate limiting, cookie authentication, antiforgery validation, then authorization and controller actions. Unsafe HTTP methods are rejected when their antiforgery token is missing or invalid.

## Configuration and operations

Set these deployment values outside source control:

- `ConnectionStrings__DefaultConnection`: intended SQL Server database.
- `DataProtection__KeyRingPath`: shared durable mount with restricted API-identity access.
- `DataProtection__ApplicationName`: identical across instances.
- `DataProtection__CertificatePath` and `DataProtection__CertificatePassword`: PFX certificate and secret password.
- `Auth__IdleTimeoutMinutes` and `Auth__AbsoluteLifetimeHours`: optional timeout overrides.
- HTTPS endpoint/proxy configuration so production requests are served over HTTPS.

Back up the key ring and protect the certificate private key. Losing either can make existing sessions unreadable. Certificate rotation must retain access to keys needed to decrypt existing key-ring entries.

## Verification

The backend test suite includes SQL Server tests for the session table and indexes, login, session persistence after a new host starts, two-host sharing and revocation, renewal, and idle/absolute expiration. A separate Development database integration check verifies login, an authenticated `/api/auth/me` request after refresh, and logout revocation against `HelpDeskDb`. In-memory tests remain for unrelated fast regression coverage; they are not used as substitutes for the SQL session tests.

Relevant implementation files:

- [`Program.cs`](../backend/src/HelpDesk.Api/Program.cs): cookie, antiforgery, Data Protection, HTTPS and middleware configuration.
- [`AuthController.cs`](../backend/src/HelpDesk.Api/Controllers/AuthController.cs): CSRF token, login, current-user and logout endpoints.
- [`SqlAuthenticationTicketStore.cs`](../backend/src/HelpDesk.Infrastructure/Security/SqlAuthenticationTicketStore.cs): durable ticket storage, renewal, retrieval and revocation.
- [`AntiforgeryMiddleware.cs`](../backend/src/HelpDesk.Api/Middleware/AntiforgeryMiddleware.cs): validation for state-changing methods.
- [`auth.service.ts`](../frontend/src/app/core/services/auth.service.ts) and [`auth.interceptor.ts`](../frontend/src/app/core/interceptors/auth.interceptor.ts): browser profile state, CSRF token handling and credentialed requests.
