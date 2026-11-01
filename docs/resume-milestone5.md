# Milestone 5 handoff — tracing and outage alerts verified

**Latest checkpoint, 1 November 2026: V1.2-M3 sustained error/latency alerts passed.** `Test-SustainedAlerts.ps1 -NoBuild` used a disposable loopback HTTP host with shared instrumentation and unmodified two-minute thresholds/sample minimums in owned test rule copies. Both Firing/local mail and Resolved/local mail cycles passed; 409-only recovery produced 0% measured 5xx. Rules/folder/probe/containers were cleaned up; source development rules and business databases were untouched. Docker/WSL are shut down at handoff. M3 now remains open for the 1,000-product/10,000-order/20-client benchmark, not these controlled probe timings. See latest progress.md / operations.md for measurements and scope. Older pending-sustained-alert notes below are historical.

**Latest checkpoint, 1 November 2026: V1.2-M3 recovery-link slice passed.** `Test-RecoveryTracing.ps1 -NoBuild` verified an actual Orders restart, separate 21-span background trace linked to the exact persisted acceptance span, Orders/Inventory HTTP/SQL and one stock/payment effect. Privacy checks and test SQL isolation passed. Evidence is ignored under `.local/operations-evidence/recovery-*.json`; see operations.md for the pre-export-crash limitation. Apps/containers stopped and Docker/WSL are shut down at handoff, with volumes retained. Next: sustained 5xx/latency alert cycles and reference-data benchmark; M3 remains open. Older pending-recovery-link notes below are historical. M4/M5 IDE/recovery/archive work is unchanged.

**Current checkpoint, 1 November 2026: V1.2-M2 is complete within the recorded usability scope.** The main checkbox is now checked after the remaining checkout/payment/report/account, reserved-stock, error/focus and contrast cases passed. Final `Test-Usability.ps1 -NoBuild` passed 57 browser captures and real payment/report SQL checks; the inventory/catalog regression and Release asset check also passed. Next is V1.2-M3 (remaining sustained alerts, recovery links and measured load). Apps/Docker/WSL are stopped, SQL is running. See [progress.md](progress.md) and [usability-review-v1.2.md](usability-review-v1.2.md) for actual failures, evidence and accessibility limits. Earlier M2-open notes below are historical. Visual Studio/recovery/archive handover remains M4/M5.

**Latest checkpoint, 1 November 2026: V1.2-M2 inventory slice verified.** Product return links preserve filters through forms/errors/redirects; availability explanations, All-products MVC/API fix and mobile long-name catalog rows are implemented. The final focused suite passed 12 product and 22 catalog layout cases plus prior SQL/lifecycle regressions; Release frontend assets passed. All 203 legacy hashes remain unchanged. Apps/Docker/WSL are stopped, SQL is running. Next is the remaining checkout/payment/report/account/accessibility review in [usability-review-v1.2.md](usability-review-v1.2.md). Full M2 and remaining old milestone 5 stay open. See the latest [progress.md](progress.md) entry for failures, exact evidence and scope; earlier next-M2 statements below are historical.

**Current checkpoint, 1 November 2026: V1.2-M1 is complete.** The final scoped suite passed the actual MVC daily inventory journey, explicit Deactivate/Reactivate and retained filters, 16 SQL create/reassignment deletion races, nested SQL retry-error handling and 22 catalog browser layouts. All 203 legacy hashes are unchanged. See [progress.md](progress.md), [inventory-workflow.md](inventory-workflow.md) and [roadmap-v1.2.md](roadmap-v1.2.md). Next is V1.2-M2 usability work; remaining old milestone 5 evidence stays in M3–M5. Test apps were stopped, normal apps were not started and SQL remains running. Older M1-open/planning-only/running-demo statements below are historical; the latest shutdown details are in progress.md.

**Latest implementation checkpoint, 1 November 2026:** V1.2-M1 first slice is implemented and verified: safe brand/category Delete, named confirmation/Cancel, version/role/reference protection and atomic retained audit. The final focused catalog suite passed actual MVC/API/SQL checks, eight reference-creation/delete races and twelve catalog list/confirmation viewport cases. Test apps stopped afterward; normal apps and monitoring were not started. Next: workflow matrix, explicit lifecycle actions/filtering, complete daily stock journey and reassignment-race coverage. See the newest section in [progress.md](progress.md) and [decision 0006](decisions/0006-catalog-deletion.md). V1.2-M1 and remaining old milestone 5 are still open; the earlier planning-only/no-Delete paragraphs below are historical.

Owner handover clarification: both the owner and friends should eventually run/debug the project in Visual Studio IDE. The active roadmap now makes Visual Studio the primary IDE handover path and requires the exact RAR/ZIP to pass clean-recipient IDE restore/build/run/debug/stop with a shared four-project startup profile. CLI-only verification is insufficient. This changes plans only; IDE execution remains unverified and apps remain stopped.

**Latest direction, 1 November 2026:** the owner adopted a CZone Web **version 1.2** improvement/release plan and chose inventory/catalog first. Read [roadmap-v1.2.md](roadmap-v1.2.md) before implementing. Next is V1.2-M1, including safe deletion of unreferenced brands/categories and complete MVC workflow checks. Remaining old milestone 5 work maps to V1.2-M3–M5; it is not cancelled. Visual Studio verification and a clean-recipient source RAR/ZIP are explicit delivery goals. This planning turn did not implement Delete or produce archives. On the owner's stop request, all four recorded apps and all five monitoring containers were stopped, preserving data; SQL Server/Docker Desktop remain running. Earlier running-demo notes below are superseded.

Checkpoint: **1 November 2026**. Milestone 4 is committed as `476d721`; milestone 5 changes remain uncommitted. This operational slice passed; the broader milestone/project is not complete. See progress.md for detailed results and corrected failures.

Post-demo correction: LookupForm/ProductForm Version is nullable for creation. The real MVC catalog-form regression passed creation, valid edits, stale/missing edit-version rejection and required names; run `scripts/Test-CatalogForms.ps1` after dedicated test databases are initialized. API If-Match/rowversion checks remain enforced. The owner's normal demo is restarted in its original observability mode after this fix; this supersedes the earlier stopped-app checkpoint below.

## Current state

- Docker Desktop 4.97.0, Engine 29.9.2, Compose 5.6.1 and WSL 3.0.3.0 verified after reboot. Native approved Docker access works; the sandbox cannot read the user's configuration/named pipe.
- Five images pulled, validated and pinned by actual repository digests: Collector 0.164.0, Jaeger 2.22.0, Prometheus 3.15.1, Grafana 13.3.0 and Mailpit 1.33.0. Apps and SQL remain native Windows processes; no firewall opening or certificate bypass.
- The final complete live operations suite passed actual MVC checkout tracing/privacy, live metrics/Grafana queries, both controlled outage alert cycles and reset SMTP delivery.
- All native app sets and the five operations containers are **stopped**. SQL is running, the test database is online, strict SQL isolation passed again, fixtures were cleaned and temporary Grafana rules/folder removed. Only four permanent rules remain. Volumes, local password, keys and images are preserved. Docker Desktop itself was not stopped.

## Implemented and verified

Hosting exports OTLP gRPC through loopback, with five-second metrics and separate `czone.profile` attributes. HTTP histograms have only bounded status-group labels, exclude health probes and avoid double counting MVC exception re-execution. Domain counters are best-effort observations after persistence/commit, not a financial ledger. Backlog comes from a persisted-intent worker count. A registered host check now ensures MVC publishes its existing host-only readiness; API readiness also requires its real database. Automatic publication is regression-tested.

Compose supplies private scrape/export paths, persistent data, resource limits, local SMTP and versioned Grafana configuration. Grafana evaluates every ten seconds (its minimum); metrics/dashboard refresh remain five seconds. Dashboard defaults to development, with an explicit test selector. Files poll every thirty seconds because Windows bind-mount events did not refresh changes reliably. Plugin preinstallation/update checks are disabled. Telemetry freshness detects the process/export path, not an independent HTTP network partition; decision 0005 states that limit.

The final `--operations-live` suite:

1. Warms one synthetic checkout, then submits an actual MVC form with sign-in/antiforgery. Retrieves Jaeger v3 JSON and checks Web â†’ Orders â†’ Inventory HTTP parents plus SQL spans in both owning APIs. Final trace: **33 spans and four correlated log events**. Actual trace/log scans reject private fixture/phone/password/token/machine-secret values and forbidden SQL/query fields.
2. Generates forty real concurrent reads (concurrency eight), verifies readiness/outcome/request metrics, and executes **13 actual queries for 12 panels through Grafana**, including populated rate/p95/process/managed-memory results. This is not the reference benchmark.
3. Copies permanent availability/database rules into a separate temporary test-profile folder. Stops only the recorded Inventory test API and proves Firing/mail, then restart/Resolved/mail. Validates the exact Inventory TestDb name and ownership marker, temporarily takes only that database offline, verifies live=200/ready=503 and database Firing/mail, then online/Resolved/mail. Recovery is in `finally`; temporary rules/folder are deleted.
4. Creates a unique test cashier, verifies the existing generic 202 reset acknowledgement and exactly one addressed SMTP message in Mailpit. No mail body/link is exported. Expiry/reuse remain earlier account-suite evidence.

The versioned runner `scripts/Test-LiveOperations.ps1` initializes dedicated TestDb databases and owns startup/shutdown under the test lock. Ignored `.local/Run-LiveOperations.ps1` reran the identical suite against already initialized databases during development. The runner leaves tools available for inspection; they were stopped separately at this checkpoint.

Ignored `.local/operations-evidence/last-result.json` records trace/span/log/query counts and four firing/resolved message IDs, without passwords or mail bodies. `checkout-trace.json` is the private-value-checked raw trace. Normal development business data was not mutated. All 203 legacy hashes matched. No migration/package/signing/phone-key change was needed; no commit/push or public deployment occurred.

Debug/Release builds and updated instrumentation checks passed. Hosted CI remains prepared but unexecuted. Full milestone 2/3/4 suites were not rerun in this post-reboot slice; earlier scoped results remain in progress.md.

## Reproduce and next work

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-Observability.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -WithObservability
# Alternatively, run the isolated acceptance suite sequentially with other suites:
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-LiveOperations.ps1
```

Stop an existing app set before another startup or rebuild. Grafana: http://localhost:3000 (`czone-operator`, private password in ignored `.local/observability/grafana-password`). Jaeger: http://localhost:16686; mail/alert sink: http://localhost:8025. The demo guide explains profile selection, historical graphs, expected alerts while development apps are stopped and shutdown. Never interrupt the controlled-outage test before its recovery blocks run.

Remaining milestone 5 work:

- Force sustained 5xx/latency rules with adequate traffic; assert exported background-recovery links.
- Reference data (1,000 products/10,000 orders), twenty clients, hardware/resource record, p50/p95/throughput/failures and acceptance versus completion latency.
- Full backup/signing/session/phone-key and fresh-Windows recovery; clean-checkout setup and actual hosted CI evidence.
- Remaining API examples, running UI/operations screenshots, final accessibility/handover checks and editable OOAD models/use cases/traceability.

Do not rerun SQL certificate/server setup, change credentials, overwrite legacy reference, deploy publicly or commit/push without a separate request. Missing deadline/roster/OOAD rubric details remain nonblocking.
