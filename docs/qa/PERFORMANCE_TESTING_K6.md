# HelpDesk API Performance Test Plan (k6)

| Document field | Value |
|---|---|
| System under test | HelpDesk ASP.NET Core API |
| Test tool | Grafana k6 |
| Script | [`tests/performance/k6/helpdesk.js`](../../tests/performance/k6/helpdesk.js) |
| Scope | Authenticated, read-only `GET /api/tickets?page=1&pageSize=10` |
| Default local API | `http://localhost:5158` |
| Owner / execution date | Record for each run |

For the formal analysis of the completed k6 scenarios, threshold outcomes, latency findings, and evidence limitations, see the [HelpDesk API Performance Test Report](./PERFORMANCE_TEST_REPORT.md). This document remains the repeatable execution runbook.

## 1. Purpose and scope

This procedure provides repeatable load, stress, spike, and soak tests for the HelpDesk ticket-list API. k6 logs in once during setup and reuses the JWT for virtual-user requests. Each iteration reads the first page of tickets and waits one second. The test does not create, update, or delete tickets.

These runs measure the API and its connected database together. They do not measure Angular/browser performance, and the current script tests one endpoint rather than a representative mix of all application traffic.

## 2. Test profiles

Profiles and thresholds are defined in the script. Durations below include all ramp-up, steady, and ramp-down stages.

| Profile (`K6_TEST_TYPE`) | VU stages | Total | Purpose |
|---|---|---:|---|
| `load` (default) | 0 -> 5 over 1m; 5 -> 10 over 2m; 10 -> 0 over 1m | 4m | Baseline at modest concurrency |
| `stress` | 0 -> 10 over 1m; 10 -> 25 over 2m; 25 -> 50 over 2m; 50 -> 0 over 1m | 6m | Observe increasing load and degradation |
| `spike` | 0 -> 5 over 1m; 5 -> 50 over 10s; hold 50 for 1m; 50 -> 5 over 10s; 5 -> 0 over 1m | 3m20s | Observe response to a rapid burst and recovery |
| `soak` | 0 -> 10 over 2m; hold 10 for 30m; 10 -> 0 over 2m | 34m | Look for degradation during sustained use |

`ramping-vus` maintains the target number of active virtual users for each stage. Each VU repeatedly requests the ticket list and sleeps for one second after the response. Actual request rate depends on response time and the test host.

## 3. Acceptance criteria

The script applies thresholds only to requests tagged `endpoint:ticket_list`, not the one-time login:

| Metric | Default target | Meaning |
|---|---:|---|
| Ticket-list HTTP failure rate | `< 1%` | Failed ticket-list HTTP requests divided by all ticket-list requests |
| Ticket-list p95 duration | `< 500 ms` | 95% of ticket-list responses complete within this time |
| Ticket-list p99 duration | `< 1,000 ms` | 99% of ticket-list responses complete within this time |
| k6 checks | 100% passed | Each response is HTTP 200 and has `success: true` in its JSON envelope |

These are starter targets for this QA run, not approved production SLOs. If a team-approved target differs, record the approved value and change `P95_THRESHOLD_MS` as appropriate before the run. The p99 target is currently set in the script. Do not loosen a target just to turn a failed run into a pass.

A k6 exit code of `0` means configured thresholds passed. Exit code `99` means one or more thresholds failed. Other non-zero exit codes indicate a script, setup, or execution error; investigate rather than reporting a performance failure.

## 4. Entry criteria and safety

Complete these checks before **each** profile:

- [ ] Confirm the target is an isolated local or QA/staging environment that you are authorized to test. Never run these profiles against production or an environment shared with active users.
- [ ] Record the build/commit, API base URL, environment, database/data-set, test date, and operator.
- [ ] Ensure the database is migrated and has representative ticket data. A nearly empty database does not represent a production-sized workload.
- [ ] Start the API. From the repository root, the local Development command is:

  ```powershell
  dotnet run --project backend\src\HelpDesk.Api\HelpDesk.Api.csproj --launch-profile http
  ```

- [ ] Confirm `GET /api/health` reports `Healthy` and `DatabaseStatus: Connected`.
- [ ] Have a dedicated, active QA account with permission to view tickets. For local development only, use the seeded Employee QA account. Do not put its password or any other password in this document, the script, shell history, or source control. For shared QA, request a dedicated account from the environment owner.
- [ ] Install k6 and confirm `k6 version` works.
- [ ] Close unrelated load generators and avoid running multiple profiles simultaneously. Do not use the test machine for unrelated heavy work during a run.
- [ ] Start with `load`. Proceed to stress, spike, and soak only if the target stays healthy and the earlier run is understood.

**Stop the run** if the API becomes unavailable, health checks fail, the database becomes unhealthy, unexpected errors occur, or the environment owner requests a stop. Do not immediately rerun a failed profile repeatedly; save the evidence and investigate first.

## 5. Install k6

On Windows, install Grafana k6 using the official [installation instructions](https://grafana.com/docs/k6/latest/set-up/install-k6/). If `winget` is available, this is one option:

```powershell
winget install --id Grafana.k6 --exact
```

Open a new PowerShell terminal if needed, then verify:

```powershell
k6 version
```

## 6. Run a profile (PowerShell)

Run commands from the repository root. Start the API in a separate terminal and complete the entry criteria first.

### 6.1 Select profile and target

Set `$Profile` to exactly one of `load`, `stress`, `spike`, or `soak`. Start with `load`. Use the default URL locally; for a QA server set its API root, including `https://` if required.

```powershell
$Profile = "load"
$env:API_BASE_URL = "http://localhost:5158"
$env:K6_TEST_TYPE = $Profile
$env:P95_THRESHOLD_MS = "500"
```

### 6.2 Enter the QA credentials without echoing the password

Use the local development Employee account only against your local Development API. For other environments, enter the dedicated QA account.

```powershell
$Credential = Get-Credential -Message "Enter the HelpDesk QA account for this target"
$env:PERF_EMAIL = $Credential.UserName
$env:PERF_PASSWORD = [System.Net.NetworkCredential]::new("", $Credential.Password).Password
```

Credentials are passed to k6 as environment variables for this PowerShell process. Do not print them, commit them, or send them in a test report. The API login occurs once in `setup()`; a failed login stops the test before the VU stages.

### 6.3 Save a summary and run

The command saves a k6 summary JSON for this run under `tests\performance\k6\results`. The generated results directory is excluded from Git. Keep the summary with the QA evidence; sanitize it before sharing outside the team.

```powershell
$ResultsDir = Join-Path (Get-Location) "tests\performance\k6\results"
New-Item -ItemType Directory -Force -Path $ResultsDir | Out-Null
$RunId = Get-Date -Format "yyyyMMdd-HHmmss"
$SummaryFile = Join-Path $ResultsDir "summary-$Profile-$RunId.json"

k6 run --summary-export $SummaryFile tests\performance\k6\helpdesk.js
$K6ExitCode = $LASTEXITCODE

if ($K6ExitCode -eq 0) {
    "PASS: k6 thresholds passed. Summary: $SummaryFile"
} elseif ($K6ExitCode -eq 99) {
    "FAIL: one or more performance thresholds failed. Review the k6 output and summary: $SummaryFile"
} else {
    "ERROR: k6 exited with code $K6ExitCode. Check setup, connectivity, and script output."
}
```

The console summary is the quickest way to inspect the outcome. The exported JSON preserves summary metrics for later comparison. Do not treat a generated summary file alone as a pass; verify the process exit code and threshold section.

### 6.4 Clean up the terminal credentials

After k6 exits, clear the environment variables from this PowerShell session:

```powershell
Remove-Item Env:PERF_EMAIL, Env:PERF_PASSWORD, Env:K6_TEST_TYPE, Env:P95_THRESHOLD_MS -ErrorAction SilentlyContinue
$Credential = $null
```

Repeat sections 6.1–6.4 for one profile at a time. For each profile, change `$Profile`, prompt for the credential again, and use the new summary file.

## 7. Review and analyze results

1. **Record pass/fail from the threshold block and exit code.** A threshold failure is a failed profile even if all functional checks passed.
2. **Check functional checks and HTTP failures.** All ticket-list responses should return HTTP 200 with `success: true`. Investigate `401` as an account/token issue, `403` as an account/authorization issue, and `5xx` or timeouts as API/dependency failures.
3. **Review ticket-list latency**, identified by `endpoint:ticket_list`:
   - p50/median represents a typical response.
   - p95 is the response time at or below which 95% of requests completed.
   - p99 exposes the slowest 1% and may reveal intermittent stalls hidden by the average.
   - Compare p95 and p99 with their thresholds; also note max latency, but do not use max alone as the acceptance criterion.
4. **Review throughput and VUs together.** Requests per second is influenced by response time and the one-second sleep; it is not the maximum possible API throughput.
5. **Compare like with like.** Keep profile, target build, database size/data, threshold, and relevant host configuration consistent. Record differences; a local development run is not directly comparable to a differently sized staging host.
6. **For stress/spike/soak failures**, capture API and SQL Server CPU, memory, connection-pool, and database timing metrics if available. Note when latency rose and whether it recovered after ramp-down. The k6 script does not collect host resource metrics.
7. **Verify recovery** by checking `GET /api/health` after the profile. Record the result; stop further tests if health has not recovered.

Useful k6 metrics include `http_req_failed`, `http_req_duration`, `http_reqs`, `iterations`, and `vus`. The one-time `POST /api/auth/login` is tagged `endpoint:auth_login`; use the `endpoint:ticket_list` series for API acceptance results.

## 8. Troubleshooting

| Symptom | Checks / action |
|---|---|
| `k6` command not found | Finish installation, reopen PowerShell, and check `k6 version`. |
| Script says credentials are missing | Complete section 6.2 in the same PowerShell window used to run k6. |
| `QA login failed` | Confirm API URL, QA account/password, account active status, and that this account can sign in through the API. Never print or paste the token. |
| Connection refused / timeout | Confirm the API is listening at `API_BASE_URL`; check local launch profile, network access, and TLS requirements. |
| `401` on ticket requests | Confirm login succeeded and the token has not expired; repeat a shorter test with the QA account. |
| `403` or all functional checks fail | Confirm the account has ticket-list access and inspect the response status/body in a safe local run. |
| Threshold exit code `99` | Treat as a performance failure. Identify which tagged threshold failed; preserve the summary, verify health, and investigate before changing targets or repeating high load. |
| API/database unhealthy during or after a run | Stop testing, notify the environment owner, and do not start another profile until the target is healthy. |

## 9. Execution record

### 9.1 Completed local runs

Executed on 2026-12-10 against the local Development API (`http://localhost:5158`) using k6 v2.4.0 and the seeded QA Employee account. Endpoint counts and percentiles below are for `GET /api/tickets`, excluding setup login. All runs had 0% ticket-list HTTP failures and 100% of functional checks passed. The post-run health check reported `Healthy` and database `Connected`.

| Profile | Peak VUs / stages | Ticket requests | p95 | p99 | Maximum | Threshold outcome |
|---|---|---:|---:|---:|---:|---|
| Load | 5 -> 10, 4m | 1,238 | 131.75 ms | 608.75 ms | 987.82 ms | Pass |
| Stress | 10 -> 25 -> 50, 6m | 7,725 | 298.05 ms | 553.41 ms | 860.2 ms | Pass |
| Spike | 5 -> 50 (10s ramp), 1m at 50, ramp down; 3m20s total | 3,667 | 146.55 ms | 1.27 s | 1.99 s | **Fail: p99 exceeded 1,000 ms** |
| Soak | 10 VUs, 30m steady; 34m total | 17,762 | 260.24 ms | 800.55 ms | 10.03 s | Pass |

**Assessment:** The spike's long-tail latency did not meet the p99 target, although p95, HTTP error rate, and functional checks passed. The soak met percentile/error thresholds but had a 10.03-second maximum. Investigate these outliers and collect API/SQL Server resource metrics on future runs. These are single-machine Development results, not production capacity certification or a production SLO.

An earlier, initial load run applied aggregate thresholds to both login and ticket-list requests; it failed p95 and p99. The script was corrected to apply thresholds only to ticket-list requests. Use the endpoint-scoped results above for this script.

### 9.2 Record the next run

Copy this block into the QA cycle report for every execution, including failed, interrupted, and errored runs. Attach the sanitized k6 summary JSON and note any environment telemetry.

| Field | Entry |
|---|---|
| Run ID / date and time / timezone | |
| Operator | |
| Build branch and commit | |
| Target environment and API URL (no credentials) | |
| API health and database status before / after | |
| Database size / representative data notes | |
| k6 version and test-host details | |
| Profile and configured VU stages | |
| Thresholds used (failure rate / p95 / p99) | |
| Ticket-list request count / throughput | |
| Ticket-list HTTP failure rate / checks | |
| Ticket-list p50 / p95 / p99 / max | |
| k6 exit code and overall result | |
| API / SQL Server resource observations | |
| Summary JSON path | |
| Defects, investigation, or follow-up | |

## 10. Script maintenance

Update this plan and the execution record when endpoint behavior, profiles, thresholds, or environment procedure changes. Keep the script read-only unless a separately reviewed test-data lifecycle is added; do not introduce ticket-creation traffic without defining safe setup, unique data, cleanup, and failure recovery first.
