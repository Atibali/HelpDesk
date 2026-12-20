# Consolidated Security Findings & Severity Ratings (OWASP ZAP)

> **Scan Date:** `2026-12-17`
> **Remediation & Verification Date:** `2026-12-19`
> **Source Report:** [2026-12-17-ZAP-Report-.html](2026-12-17-ZAP-Report-.html)
> **Targets Scanned:** Frontend (`http://localhost:4200`), Backend API (`http://localhost:5158`)
> **Overall Security Status:** **PASS (Dev/App Hardened; Production TLS/Reverse-Proxy Headers Documented)**

---

## 1. Executive Summary

An OWASP ZAP passive/active scan was executed against the local development stack (`http://localhost:4200` Angular dev server and `http://localhost:5158` ASP.NET Core Web API). Reviewing the raw ZAP evidence revealed three distinct categories of alerts:

1. **Application & Dev-Server Findings (Remediated in Code):** Missing HTTP security headers (`Content-Security-Policy`, `X-Frame-Options`, `X-Content-Type-Options`), `Server` header disclosure (`Kestrel`), missing `Cache-Control` directives on `/api/*`, HSTS configuration for non-Development HTTPS, and rate-limiting / brute-force protection on `POST /api/auth/login`.
2. **Angular / Vite Dev-Server Artifacts:** Unix timestamp constants, `// node_modules/...` comments inside pre-bundled `.angular/cache/.../vite/deps` files, and Vite HMR WebSocket handshake (`/?token=...`). These only occur under `ng serve` development mode and are not part of the production `ng build` output.
3. **External Browser Traffic Captured in Proxy:** Google/Chrome background requests (`www.google.com`, `content-autofill.googleapis.com`, `gstatic.com`, `clientservices.googleapis.com`) captured during the proxied browser session generated the `SameSite=None` and `Loosely Scoped Cookie` alerts (`NID` cookie on `.google.com`). The HelpDesk application itself uses stateless JWT bearer tokens and sets no cookies.

---

## 2. Consolidated Findings Matrix

### 2.1 Application & Server Findings (Frontend & Backend)

| ID | Finding | ZAP Severity | Target | Root Cause / Evidence | Resolution & Verification | Status |
|---|---|---|---|---|---|---|
| **SEC-01** | **Content Security Policy (CSP) Header Not Set** | **Medium** | Frontend (`localhost:4200`), Backend (`localhost:5158`) | `GET /` from `ng serve` and API responses omitted `Content-Security-Policy`. | Added `Content-Security-Policy` in [angular.json](../../frontend/angular.json) (`serve.options.headers`) and [SecurityHeadersMiddleware.cs](../../backend/src/HelpDesk.Api/Middleware/SecurityHeadersMiddleware.cs) (`default-src 'none'; frame-ancestors 'none'` for API; Swagger-compatible policy for `/swagger`). | **Closed** |
| **SEC-02** | **Missing Anti-clickjacking Header** | **Medium** | Frontend (`localhost:4200`), Backend (`localhost:5158`) | Neither `X-Frame-Options` nor CSP `frame-ancestors` was present on `GET /` or API responses. | Added `X-Frame-Options: DENY` and CSP `frame-ancestors 'none'` to both [angular.json](../../frontend/angular.json) and [SecurityHeadersMiddleware.cs](../../backend/src/HelpDesk.Api/Middleware/SecurityHeadersMiddleware.cs). | **Closed** |
| **SEC-03** | **X-Content-Type-Options Header Missing** | **Low** | Frontend (`localhost:4200`), Backend (`localhost:5158`) | Responses (e.g., `/styles.css`, API JSON) lacked `X-Content-Type-Options: nosniff`. | Added `X-Content-Type-Options: nosniff` to [angular.json](../../frontend/angular.json) and [SecurityHeadersMiddleware.cs](../../backend/src/HelpDesk.Api/Middleware/SecurityHeadersMiddleware.cs). | **Closed** |
| **SEC-04** | **Server Leaks Version Information via `Server` Header** | **Low** | Backend (`localhost:5158`) | Kestrel emitted `Server: Kestrel` on HTTP responses (plus external `ESF`/`Proxima` headers in proxy capture). | Disabled Kestrel server header via `builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false)` in [Program.cs](../../backend/src/HelpDesk.Api/Program.cs). | **Closed** |
| **SEC-05** | **Strict-Transport-Security (HSTS) Header Not Set** | **Low** | Frontend & Backend (`http://localhost`) | Local dev runs over plain `http://`; browsers and ASP.NET Core `UseHsts()` only emit/honor HSTS over HTTPS. | Configured `AddHsts` (`MaxAge = 365 days`, `IncludeSubDomains = true`) and `app.UseHsts()` for non-Development environments in [Program.cs](../../backend/src/HelpDesk.Api/Program.cs). Production reverse proxy must also emit HSTS for static frontend assets. | **Closed (Prod Config)** |
| **SEC-06** | **Authentication Request Identified** (`POST /api/auth/login`) | **Informational** | Backend (`localhost:5158`) | Login endpoint had no brute-force / rate-limiting protection. | Added IP-partitioned fixed-window rate limiting (`"login"` policy, default `10` requests / `60s`, configurable via `RateLimiting:LoginPermitLimit` and `RateLimiting:LoginWindowSeconds`) on `AuthController.Login` in [Program.cs](../../backend/src/HelpDesk.Api/Program.cs) and [AuthController.cs](../../backend/src/HelpDesk.Api/Controllers/AuthController.cs). Verified `429 TooManyRequests` in integration tests. | **Closed** |
| **SEC-07** | **Re-examine Cache-Control Directives** | **Informational** | Backend (`/api/*`) & External | API endpoints did not enforce `no-store` caching directives on JSON responses. | Added `Cache-Control: no-store, no-cache, must-revalidate` and `Pragma: no-cache` for `/api/*` responses in [SecurityHeadersMiddleware.cs](../../backend/src/HelpDesk.Api/Middleware/SecurityHeadersMiddleware.cs). | **Closed** |
| **SEC-08** | **Session Management Response Identified** | **Informational** | Backend (`POST /api/auth/login`) | ZAP detected `data.accessToken` in login JSON response. | Verified stateless JWT bearer authentication (`Authorization: Bearer <token>`) with `ValidateIssuer`, `ValidateAudience`, `ValidateIssuerSigningKey`, `ValidateLifetime`, and `30s` clock skew. No session cookies used. | **Verified / No Action** |

---

### 2.2 Non-App / Dev-Server Artifacts (No App Defect)

| Finding | ZAP Severity (Count) | Observed Source | Assessment |
|---|---|---|---|
| **Cookie with SameSite Attribute None** | Low (`2`) | `https://www.google.com` (`NID` cookie) | External Google traffic captured by browser proxy; HelpDesk sets no cookies. |
| **Loosely Scoped Cookie** | Informational (`2`) | `https://www.google.com` (`domain=.google.com`) | External Google traffic captured by browser proxy; HelpDesk sets no cookies. |
| **Timestamp Disclosure - Unix** | Low (`9`) | `http://localhost:4200/@fs/.../.angular/cache/.../vite/deps/*.js` | Numeric constants inside Vite pre-bundled dev dependencies; not sensitive timestamps and absent from `ng build` output. |
| **Information Disclosure - Suspicious Comments** | Informational (`3`) | `http://localhost:4200/@fs/.../vite/deps/*.js` | Source path comments (`// node_modules/rxjs/...`) in Vite dev bundles; stripped in production `ng build`. |
| **Information Disclosure - Sensitive Info in URL** | Informational (`1`) | `GET http://localhost:4200/?token=...` (`101 Switching Protocols`) | Vite HMR WebSocket handshake token in `ng serve`; not present in production builds. |

---

## 3. Additional Hardening Applied

- **`Referrer-Policy: strict-origin-when-cross-origin`** and **`Permissions-Policy: camera=(), microphone=(), geolocation=()`** added to both [SecurityHeadersMiddleware.cs](../../backend/src/HelpDesk.Api/Middleware/SecurityHeadersMiddleware.cs) and [angular.json](../../frontend/angular.json) (`serve.options.headers`).

---

## 4. Verification Results (`2026-12-19`)

| Suite / Check | Command | Result | Details |
|---|---|---|---|
| **Backend Unit Tests** | `dotnet test backend\HelpDesk.slnx --no-restore` | **PASS** | `70 / 70` passed (`HelpDesk.UnitTests`) |
| **Backend Integration Tests** | `dotnet test backend\HelpDesk.slnx --no-restore` | **PASS** | `17 / 17` passed (`HelpDesk.IntegrationTests`, including `ApiResponses_IncludeSecurityAndCacheControlHeaders` and `Login_ExceedingRateLimit_ReturnsTooManyRequests`) |
| **Frontend Production Build** | `npm run build` (from `frontend\`) | **PASS** | Build succeeded (with existing initial bundle and component SCSS budget warnings) |
| **Frontend Unit / Component Tests** | `npm test -- --watch=false` (from `frontend\`) | **PASS** | `54 / 54` passed across `23` spec files |

---

## 5. Follow-Up Recommendations

1. **Scoped ZAP Re-Scan:** Re-run OWASP ZAP with scope restricted strictly to `http://localhost:4200` and `http://localhost:5158` (excluding third-party domains) to confirm all application-level Medium/Low header findings are cleared.
2. **Production Reverse Proxy Headers:** Ensure the production web server / reverse proxy serving `frontend/dist/helpdesk-ui` applies the same `Content-Security-Policy`, `X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy`, and `Strict-Transport-Security` headers over HTTPS.
