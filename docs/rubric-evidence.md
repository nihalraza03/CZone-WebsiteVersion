# Requirements and honest evidence

Status after secured-catalog milestone 2, 31 October 2026. The full project is **not complete**. SQL TLS, restricted databases, migrations/seeds, Debug/Release builds, SQL/HTTP/browser checks and normal-profile startup/outage checks passed. Detailed outcomes and corrected failures are recorded in [progress.md](progress.md). The table distinguishes scoped checks from later acceptance work.

| P&DC requirement | Current evidence | Remaining proof |
| --- | --- | --- |
| C# / APIs | Four independent C# apps; real authenticated account/catalog HTTP operations; Development OpenAPI. | Orders business API and complete contract examples. |
| Concurrency | Async API/EF operations; real-SQL duplicate-key and competing adjustment races passed. | Distributed reservation/payment races, recovery and load measurements. |
| Authentication / authorization | Identity hashing/JWT/RBAC/reset/lockout and MVC session/antiforgery/browser checks passed. | Order ownership and reservation mutation permissions when those routes exist. |
| Sensitive-data encryption | SQL TLS validated; JWT signing and DPAPI keys exist. These do not satisfy phone encryption. | AES-256-GCM envelopes, masking and key/tamper/restore tests. |
| Communicating services | MVC calls three actual API processes over trusted HTTPS. | Orders → Inventory reservation/commit/release and recovery. |
| Distributed tracing | OpenTelemetry ASP.NET/HTTP/SQL instrumentation, optional exporter and privacy filtering written; trace IDs in JSON logs. | Real exported MVC → Orders → Inventory → SQL checkout trace and privacy proof. |
| Monitoring / alerting | Identity/Inventory owned-table readiness and real Inventory dashboard summary; basic metrics instrumentation. Orders remains deliberately not ready. | Jaeger, Prometheus, Grafana and fired/delivered/resolved alerts. |
| Clean UI | Role-aware accounts/catalog/staff pages; 18 page/viewport browser checks passed. | Checkout, receipt, pending/error coverage and final accessibility review. |

## Acceptance register

| Tests | Status | Evidence / reason |
| --- | --- | --- |
| AT-01 | Partial | Locked restore, builds, startup, assets/publish and migrations/seeds passed on this configured machine. Clean-machine reproduction remains pending. |
| AT-02–03 | Passed scoped harness | Real valid/invalid/unknown login, lockout/429; missing/expired/tampered/wrong issuer/audience/kind/algorithm/key JWTs rejected. |
| AT-04 | Partial | Catalog/user RBAC and concurrent last-active-Admin protection passed. Order/export/receipt ownership awaits those workflows. |
| AT-05 | Passed local profile | Salted supported hashes; reset link only in private local mail files, single use and expiry passed. Expiry mechanism uses the isolated five-second setting. SMTP/container delivery is not claimed. |
| AT-06 | Not implemented / not run | Phone encryption, masking, tamper handling and preserved-key restart remain checkout work. |
| AT-07 | Catalog scenarios passed | Product creation/edit/deactivation, SKU/name uniqueness, safe literal search, page bounds, image cases and stale versions passed. Final workflow/edge coverage continues with business completion. |
| AT-08 | Partial | Concurrent adjustments, nonnegative/integer bounds and reserved-counter fixture passed. Real reservation contention is not implemented. |
| AT-09–16 | Not implemented / not run | Checkout, totals, reservations, payments, idempotency and recovery pending. |
| AT-17 | Partial | Actual machine issuance and denial of staff/catalog/user operations passed. Human denial on reservation mutations awaits real reservation endpoints. |
| AT-18 | Not implemented / not run | Date/report/export business tests pending. |
| AT-19 | Partial | Sign-in, overview, catalog, create-product, staff and order preview checked in Edge at 390/768/1366. Skip link/mobile focus/Escape, local assets and no page overflow passed. Tables scroll internally. Checkout/receipt/pending flows absent. |
| AT-20 | Foundation only | Instrumentation/privacy processor/optional OTLP exporter exist; JSON trace IDs. No completed exported checkout trace. |
| AT-21 | Not implemented / not run | Metrics/dashboards/alerting pending; Docker/WSL missing. |
| AT-22 | Catalog checks passed | Antiforgery 400, role denials, literal injection-shaped search, Razor encoding, unsafe image/size/pixel rejection and stock validation passed. Later business paths need their own checks. |
| AT-23 | Scoped browser checks passed | No token in HTML/localStorage/sessionStorage; required session flags; logout ticket replay denied. Ten-minute token/role window and MVC restart logout are documented; no time-advanced ten-minute expiry run claimed. |
| AT-24 | Not run | No benchmark dataset or throughput/latency claims. |
| AT-25 | Partial | Four hosts, separate restricted databases; no MVC SQL/shared business DbContext/legacy dependency. Normal-profile Inventory outage shown honestly; image proxy returned 503. Full SQL outage and Orders recovery remain pending. |
| AT-26 | Not implemented / not run | Database/key backup/restore pending. |
| AT-27 | Partial | CLI/PowerShell locked restore, builds, setup, startup, console harness, publish and owned shutdown tested. VS Code tasks updated/parsed; interactive F5 attachment not automated. |
| AT-28 | Not implemented / not run | OOAD artifacts planned; detailed marking rubric not supplied. |

## Verification boundaries

`dotnet test` does not execute the console integration project. Run `scripts/Test-Milestone2.ps1` for the actual SQL/HTTP/Edge suite. It provisions isolated test databases and starts/stops ports 7110–7113. The final run passed after corrections. Current screenshots are ignored under `.local/milestone2-browser`; earlier `.local/screenshots` images record milestone 1. Browser automation uses the installed Edge/CDP, with no TLS bypass or added frontend tooling. No full WCAG certification is claimed.

Earlier SQL trust/timeouts are resolved using explicit loopback transport and validated certificate hostname; service connections and isolation passed. Six service-owned development/test databases now have migrations/seeds as appropriate. The original database is confirmed missing; no triggers/history/import mapping is claimed. See [environment.md](environment.md) and [sql-setup.md](sql-setup.md).

One intermediate rebuild failed with Windows file-lock errors because the apps were still running; the final build must be performed after stopping them. The first shutdown attempt exposed PowerShell 5's JSON-array output behavior; direct assignment fixed iteration of the four entries, and owned-process shutdown was then verified. These failures are retained here rather than silently labelled successful.

Final restore/build and MVC publish passed. Duplicate startup refused without replacing recorded ownership; after an Inventory outage, MVC reported one unreachable API and two running APIs. Shutdown removed all recorded processes/state. All 203 legacy reference file hashes match the preimplementation snapshot. Git has no commit or remote. The application set is stopped at handoff.
