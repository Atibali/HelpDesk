# Backend Integration Test Report

| Report field | Value |
|---|---|
| Execution date | 2026-12-18 |
| Test command | `dotnet test backend\HelpDesk.slnx --verbosity minimal` |
| Overall result | **Pass: 85 passed, 0 failed, 0 skipped** |

## 1. Scope

The backend solution test run included the unit and integration test projects:

| Suite | Coverage | Result |
|---|---|---|
| `HelpDesk.IntegrationTests` | Login and JWT responses, unauthorized access, role boundaries, department create/list permissions, ticket lifecycle, and missing-ticket behavior | **15 passed** |
| `HelpDesk.UnitTests` | Existing application, API, security, and domain unit tests | **70 passed** |

The integration tests exercise the ASP.NET Core HTTP pipeline with an isolated EF Core InMemory database. They do not verify behavior against a live SQL Server instance.

## 2. Test host setup correction

The initial test run found that login-backed integration tests returned `401` because the API's Development seeder ran before the factory initialized its InMemory database. The test host now uses a dedicated `Testing` environment, configures test-only JWT settings, creates the InMemory database first, and then seeds the test accounts. This ensures model-seeded roles and departments are available before authentication tests run.

## 3. Warnings

Restore emitted `NU1903` for `Microsoft.Bcl.Cryptography` 10.0.2, reporting a high-severity advisory: [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). The warning did not fail the test run; package remediation was outside this test-verification scope.

## 4. Result

The full backend solution test run completed successfully with **85 passed, 0 failed, and 0 skipped**. The test run does not include frontend tests or live database validation.
