# Requirements and honest evidence

V1.2-M1 first slice, 1 November 2026: safe brand/category deletion is implemented. The focused catalog suite passed actual MVC create/edit/delete/version/antiforgery checks, API roles, active/inactive product-reference blocking, retained atomic audit and eight real SQL create-reference/delete races. Twelve catalog list/confirmation viewport cases and keyboard cancellation/Cashier denial passed in Edge after correcting a heading selector in the test. This provides scoped V12-AT-01 and part of V12-AT-02/03 evidence; complete lifecycle, reassignment races and full inventory journey remain open. See progress.md and decision 0006. No IDE/archive/release completion is claimed.

Milestone 5 update, 1 November 2026: Docker/WSL and digest-pinned tools verified. The final live operations suite passed a real MVC/API/SQL checkout trace (33 spans, four correlated log events), scoped private-value filtering, real metrics, thirteen Grafana queries, API and owned test-database outages with Firing/delivered/Resolved mail, and reset SMTP capture. These are scoped AT-20/21 results, not full milestone completion. Sustained error/latency rules, exported background-recovery links, reference benchmark, complete recovery/clean setup/hosted CI and OOAD remain pending. See progress.md for failures corrected before the final pass.

Milestone 4 completion update: the full SQL/browser suite passed reports, separate sales/cash dates, current due, ownership, Karachi midnight grouping, protected masked CSV and real 5001-row rejection, live stock and all three owned Admin audit APIs/views. Browser coverage totals 36 page/viewport combinations, including actual populated audit rows. Debug/Release/publish and normal report/audit smoke passed. Corrected failures and test limits are in progress.md. AT-18's report/export cases are now passed by the scoped harness; remaining operational/accessibility/backup/OOAD proof is still milestone 5. Earlier part 1 notes below are historical.

Milestone 4 part 1 update: scoped SQL/browser suite, Debug/Release and publish passed. History/detail/receipt/payment ownership, masked receipt, append-only cash/idempotency/overpayment races, restart replay and Karachi history date boundaries are verified. Browser coverage adds 9 history/detail/receipt layouts to the 18 baseline cases, plus print CSS and an actual MVC payment. AT-16 is now passed by this scoped harness; AT-09 receipt DTO/UI is checked alongside the prior snapshot/financial tests. Reports/CSV/audit views (part 2), remaining AT-18/19, full operational proof and disaster recovery remain open. See progress.md for exact limits and the corrected Edge startup failure. Work is paused at the owner's request.

Status after milestone 3, 31 October 2026. The full project is **not complete**. The final checkout SQL/HTTP/restart/backup/browser suite passed, including canonical decimal-scale replay. Accounts/catalog regression, locked restore, builds, development migrations and normal-profile startup/checkout-shell/outage checks passed. Details and corrected failures are in [progress.md](progress.md). Scoped passes do not imply unimplemented receipt/report/monitoring work is complete.

| P&DC requirement | Current evidence | Remaining proof |
| --- | --- | --- |
| C# / APIs | Four independent C# apps; real authenticated account/catalog HTTP operations; Development OpenAPI. | Orders business API and complete contract examples. |
| Concurrency | Real SQL adjustment/reservation contention, duplicate checkout keys, all-line reservation rollback, terminal races and 100 orders/concurrency 50 passed. | Later payment races and reference-dataset performance measurements. |
| Authentication / authorization | Identity hashing/JWT/RBAC/reset/lockout and MVC session/antiforgery/browser checks passed. | Order ownership and reservation mutation permissions when those routes exist. |
| Sensitive-data encryption | AES-256-GCM phone envelopes, masking, authenticated detail, tamper/AAD/unknown-key rejection, persistent-key restart and disposable SQL restore passed. | Full Windows-profile/signing/session-key disaster recovery and rotation procedures. |
| Communicating services | Real MVC → Orders → authenticated Inventory reserve/commit/release plus restart/outage recovery passed. | Exported tracing and operational failure demonstrations. |
| Distributed tracing | OpenTelemetry ASP.NET/HTTP/SQL instrumentation, optional exporter and privacy filtering written; trace IDs in JSON logs. | Real exported MVC → Orders → Inventory → SQL checkout trace and privacy proof. |
| Monitoring / alerting | Identity/Inventory owned-table readiness and real Inventory dashboard summary; basic metrics instrumentation. Orders remains deliberately not ready. | Jaeger, Prometheus, Grafana and fired/delivered/resolved alerts. |
| Clean UI | Role-aware accounts/catalog/staff pages; 18 page/viewport browser checks passed. | Checkout, receipt, pending/error coverage and final accessibility review. |

## Acceptance register

| Tests | Status | Evidence / reason |
| --- | --- | --- |
| AT-01 | Partial | Locked restore, builds, startup, assets/publish and migrations/seeds passed on this configured machine. Clean-machine reproduction remains pending. |
| AT-02–03 | Passed scoped harness | Real valid/invalid/unknown login, lockout/429; missing/expired/tampered/wrong issuer/audience/kind/algorithm/key JWTs rejected. |
| AT-04 | Partial | Catalog/user RBAC, last-Admin protection and order detail/status/cancel ownership passed. Receipt/export/later-payment ownership awaits those workflows. |
| AT-05 | Passed local profile | Salted supported hashes; reset link only in private local mail files, single use and expiry passed. Expiry mechanism uses the isolated five-second setting. SMTP/container delivery is not claimed. |
| AT-06 | Scoped checks passed | SQL stores an authenticated encrypted envelope; authorized detail decrypts; status/browser masks; tag/cipher/AAD/unknown-key tests reject tampering. Restart and restored SQL fixture decrypt with preserved keys under the same Windows identity. |
| AT-07 | Catalog scenarios passed | Product creation/edit/deactivation, SKU/name uniqueness, safe literal search, page bounds, image cases and stale versions passed. Final workflow/edge coverage continues with business completion. |
| AT-08 | Scoped SQL checks passed | Atomic reservations and concurrent physical adjustment/reserve race preserve Reserved/OnHand bounds; adjustment reasons persist. |
| AT-09 | Partial | Authoritative item snapshots, decimal totals and zero/partial/full-discount initial payments passed. Receipt DTO/UI is milestone 4. |
| AT-10 | Passed | 100 distinct one-unit orders, concurrency 50, stock 10: exactly 10 Confirmed/90 insufficient-stock Failed, OnHand=0/Reserved=0. Correctness run, not the reference p95 benchmark. |
| AT-11 | Passed | Unavailable multi-product cart leaves no partial allocation or physical deduction. |
| AT-12 | Passed | Concurrent same-key equivalent cart/phone/money-scale payloads and restart replay produce one order, stock effect and initial payment. Changed payload returns 409. |
| AT-13 | Passed | Expected-total mismatch fails with PRICE_CHANGED and durable release; no confirmation at an unacknowledged price. |
| AT-14 | Passed scoped restart harness | Abrupt Orders interruptions after reserve, persisted Confirming and remote commit recover within 30 seconds with one stock effect/payment. |
| AT-15 | Scoped races passed | Actual commit/release/expiry races have one terminal effect; Pending cancellation/restart release and delayed tombstone reserve passed; Confirming cancellation is rejected. Exhaustive chaos coverage is not claimed. |
| AT-16 | Scoped SQL checks passed | Concurrent same-key, changed payload, competing balance consumption, full settlement and restart replay preserve one effect and ledger/paid consistency. |
| AT-17 | Passed | Actual internal mutation routes reject human Admin/Cashier/InventoryManager; machine identity cannot manage staff/catalog or submit staff checkout. |
| AT-18 | Scoped SQL/export checks passed | Karachi sales/cash boundaries, ownership, masking, formula/CSV protection and actual export bounds verified. No claim of universal spreadsheet/re-save safety. |
| AT-19 | Partial | Existing 18 layouts plus actual checkout, preserved-request retry, masked Pending status and polling to correct Confirmed paid/due passed. Pending checked at 390/768/1366; confirmed at 390/1366. Skip link/mobile focus/Escape and no page overflow passed; tables scroll internally with a mobile hint. Receipt and final workflow/accessibility review remain. |
| AT-20 | Scoped live proof passed | Warmed actual MVC checkout trace preserves Web → Orders → Inventory HTTP parents and SQL spans in both owning APIs; trace-correlated logs/private-value scan passed. Exported background-recovery links remain unasserted. |
| AT-21 | Scoped live proof passed | Real traffic changed counters and provisioned Grafana rate/latency/runtime queries returned data. Separate owned API and Inventory TestDb outages produced Firing/local SMTP delivery and recovered/Resolved delivery. Sustained 5xx/latency rule triggering remains pending. |
| AT-22 | Catalog checks passed | Antiforgery 400, role denials, literal injection-shaped search, Razor encoding, unsafe image/size/pixel rejection and stock validation passed. Later business paths need their own checks. |
| AT-23 | Scoped browser checks passed | No token in HTML/localStorage/sessionStorage; required session flags; logout ticket replay denied. Ten-minute token/role window and MVC restart logout are documented; no time-advanced ten-minute expiry run claimed. |
| AT-24 | Not run | No benchmark dataset or throughput/latency claims. |
| AT-25 | Partial | Four hosts and owned restricted databases; no MVC SQL/shared business context/legacy dependency. Real API outage returns a stable Pending order under two seconds and recovers; Orders interruption cases pass. Full SQL service outage remains operational work. |
| AT-26 | Partial | COPY_ONLY/checksummed Orders test backup restored into a newly named disposable database; separately preserved DPAPI key file decrypts its phone. Verified disposable database removed. Missing key fails without replacement. Fresh-Windows/signing/session-key disaster recovery is unproven. |
| AT-27 | Partial | CLI/PowerShell locked restore, builds, setup, startup, console harness, publish and owned shutdown tested. VS Code tasks updated/parsed; interactive F5 attachment not automated. |
| AT-28 | Not implemented / not run | OOAD artifacts planned; detailed marking rubric not supplied. |

## Verification boundaries

`dotnet test` does not execute the console integration project. Run `scripts/Test-Milestone2.ps1` and `scripts/Test-Milestone3.ps1` sequentially for the actual suites. They provision isolated databases and own ports 7110–7113. Milestone 3's final complete suite passed after corrections. New screenshots are ignored under `.local/milestone3-browser`; previous milestone screenshots are historical. Automation uses installed Edge/CDP, with no TLS bypass or added frontend tooling. No full WCAG certification is claimed.

Earlier SQL trust/timeouts are resolved using explicit loopback transport and validated certificate hostname; service connections and isolation passed. Six service-owned development/test databases now have migrations/seeds as appropriate. The original database is confirmed missing; no triggers/history/import mapping is claimed. See [environment.md](environment.md) and [sql-setup.md](sql-setup.md).

One intermediate rebuild failed with Windows file-lock errors because the apps were still running; the final build must be performed after stopping them. The first shutdown attempt exposed PowerShell 5's JSON-array output behavior; direct assignment fixed iteration of the four entries, and owned-process shutdown was then verified. These failures are retained here rather than silently labelled successful.

Final restore/build and MVC publish passed. Duplicate startup refused without replacing recorded ownership; after an Inventory outage, MVC reported one unreachable API and two running APIs. Shutdown removed all recorded processes/state. All 203 legacy reference file hashes match the preimplementation snapshot. Git has no commit or remote. The application set is stopped at handoff.
