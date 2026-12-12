# HelpDesk API Performance Test Report

| Report field | Value |
|---|---|
| Test date | 2026-12-10 |
| System under test | HelpDesk ASP.NET Core API + local SQL Server |
| Environment | Local Development; `http://localhost:5158` |
| Tool | Grafana k6 v2.4.0 |
| Workload script | [`tests/performance/k6/helpdesk.js`](../../tests/performance/k6/helpdesk.js) |
| Workload | Authenticated read-only `GET /api/tickets?page=1&pageSize=10` |
| Overall result | **PARTIAL — spike p99 threshold failed; investigate tail latency** |

## 1. Executive summary

Four k6 scenarios were executed against the local Development API: load, stress, spike, and soak. The ticket-list endpoint returned no HTTP failures and all response checks passed in every run. Load, stress, and soak met the configured latency thresholds. The spike profile exceeded the p99 target: **1.27 s against a target below 1.00 s**. The soak profile also recorded a **10.03 s maximum** despite meeting p95 and p99 thresholds.

The tests identify intermittent long-tail latency under a burst and a rare slow response during sustained load. They do **not** prove whether the cause was API processing, SQL Server, host contention, or another dependency: resource and database telemetry were not collected. Treat this as a local QA result, not production capacity certification or a production SLO.

## 2. Scope and execution profile

The script authenticates once in k6 `setup()` and shares the JWT with virtual users. Each VU repeatedly requests the first 10 tickets and sleeps for one second after each response. The run is read-only and does not create, update, or delete tickets.

| Scenario | VU stages | Duration | Purpose |
|---|---|---:|---|
| Load | 0 → 5 over 1m; 5 → 10 over 2m; 10 → 0 over 1m | 4m | Establish a modest-load baseline |
| Stress | 0 → 10 over 1m; 10 → 25 over 2m; 25 → 50 over 2m; 50 → 0 over 1m | 6m | Observe response as concurrency increases |
| Spike | 0 → 5 over 1m; 5 → 50 over 10s; hold 50 for 1m; 50 → 5 over 10s; 5 → 0 over 1m | 3m20s | Observe burst response and recovery |
| Soak | 0 → 10 over 2m; hold 10 for 30m; 10 → 0 over 2m | 34m | Observe stability under sustained concurrency |

## 3. Acceptance thresholds

Thresholds are scoped to requests tagged `endpoint:ticket_list`, excluding the one-time setup login.

| Metric | Target |
|---|---:|
| Ticket-list HTTP failure rate | `< 1%` |
| Ticket-list p95 response duration | `< 500 ms` |
| Ticket-list p99 response duration | `< 1,000 ms` |
| Functional checks | 100%: HTTP 200 and JSON `success: true` |

These are starter QA thresholds, not formally approved service-level objectives.

## 4. Results

Percentiles and maximums below are for ticket-list requests only. “Ticket requests” excludes the single setup login request per run. Functional checks comprise two checks per ticket request.

| Scenario | Peak VUs | Ticket requests | HTTP failures | Checks passed | p50 | p95 / target | p99 / target | Maximum | Outcome |
|---|---:|---:|---:|---:|---:|---|---|---:|---|
| Load | 10 | 1,238 | 0 / 0% | 2,476 / 100% | 9.98 ms | 131.75 ms / <500 ms | 608.75 ms / <1,000 ms | 987.82 ms | **Pass** |
| Stress | 50 | 7,725 | 0 / 0% | 15,450 / 100% | 44.37 ms | 298.05 ms / <500 ms | 553.41 ms / <1,000 ms | 860.2 ms | **Pass** |
| Spike | 50 | 3,667 | 0 / 0% | 7,334 / 100% | 14.1 ms | 146.55 ms / <500 ms | **1.27 s / <1,000 ms** | 1.99 s | **Fail — p99** |
| Soak | 10 | 17,762 | 0 / 0% | 35,524 / 100% | 12.92 ms | 260.24 ms / <500 ms | 800.55 ms / <1,000 ms | **10.03 s** | **Pass thresholds; investigate maximum** |

The spike run exited with k6 threshold-failure code `99`. The other three scenarios met the configured thresholds. A threshold pass for soak does not make the 10.03-second outlier acceptable; it remains a diagnostic finding.

## 5. Bottlenecks and observations

### Observed performance symptoms

1. **Burst-related tail latency:** The spike's p95 remained within target, but p99 exceeded the target by approximately 270 ms, and the maximum was 1.99 s. The degradation is concentrated in the slowest requests rather than typical responses.
2. **Rare soak outlier:** During the 34-minute soak run, p95 and p99 remained within target and there were no HTTP failures, but one or more requests reached a maximum of 10.03 s. This suggests an intermittent stall that percentiles alone do not reveal.
3. **No sustained error-rate degradation:** All four profiles had a 0% ticket-list HTTP failure rate and all functional checks passed.

### Root-cause status

No specific API, database, or infrastructure bottleneck can be confirmed from these results. The k6 run did not collect application CPU/memory, SQL Server CPU/memory, query duration, connection-pool, thread-pool, or dependency telemetry. The run revision, exact database row count at execution, and test-host specifications were also not recorded. The local Development API and SQL Server were tested together, so the result is not a controlled production-like capacity measurement.

### Recommended investigation

- Repeat the spike and soak profiles on a recorded build with a representative, documented database size.
- Capture time-correlated API and SQL Server CPU/memory, request traces, database query durations, connection-pool waits, and relevant host metrics.
- Identify whether the slow requests coincide with particular SQL queries, garbage collection, thread-pool starvation, or host contention before assigning a root cause.
- Keep the p99 target unchanged until the service objective is reviewed; do not tune the threshold only to obtain a pass.
- Archive the next k6 `--summary-export` JSON with the run ID and environment metadata.

## 6. Evidence limitations

The results were transcribed from the k6 CLI summaries captured during execution. A `--summary-export` JSON file was **not retained**, and the exact code revision, test-host specification, and dataset size at the time of these runs were not recorded. Future executions should follow the [k6 runbook](./PERFORMANCE_TESTING_K6.md), save a summary JSON, and complete its execution record.

The tests exercise one authenticated API endpoint only. They do not measure browser rendering, a full user journey, or a mixed endpoint workload. The local Development results should not be used as a production SLO or capacity guarantee.

## 7. References

- [k6 runbook and repeatable PowerShell steps](./PERFORMANCE_TESTING_K6.md)
- [Phase 13 integration and QA evidence](./PHASE_13_INTEGRATION_QA_REPORT.md)
- [Weekly test status report](./WEEKLY_TEST_STATUS_REPORT.md)
- [Requirements Traceability Matrix](./RTM.md)
