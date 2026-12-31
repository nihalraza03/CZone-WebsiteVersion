# Requirements and evidence

What each requirement has been tested for, and the limits of those tests. Results date from October–December 2026. Remaining work is in [progress.md](progress.md); the older dated logs are in Git history, up to commit `7a1875e`.

## P&DC requirements

| P&DC requirement | Current evidence | Remaining proof / limits |
| --- | --- | --- |
| C# / APIs | Four independent C# apps; actual authenticated business APIs and live OpenAPI/three-role examples passed. Hosted Release/instrumentation/publish CI passed for c2dafee. | Friend's exact-archive fresh setup/IDE acceptance. CI does not run SQL/browser business suites. |
| Concurrency | Real SQL stock/reservation/checkout contention, idempotency, terminal races, payment/overpayment races and measured reference load passed in their recorded suites. | Local profiles/data/load only; no universal or hosted-capacity claim. See reference-benchmark.md. |
| Authentication / authorization | Hashing/JWT/RBAC/reset/lockout, MVC sessions/antiforgery, order/receipt/export/payment ownership and human/machine separation passed. | Documented bounded token-disable window; no immediate distributed token revocation. |
| Sensitive-data encryption | Phone envelopes/masking/tamper and restart/disposable restore passed; V2 settings/phone/protection-ring staging drove the same-user restored runtime. | Genuine cross-Windows recovery/private-signer installation/user remapping remains open; ticket cache still requires fresh sign-in. |
| Communicating services | MVC → Orders → authenticated Inventory reserve/commit/release, interruption recovery, actual API outage and controlled owned-DB readiness recovery passed. | Single-laptop/native SQL environment; not multiple physical hosts or full-instance disaster recovery. |
| Distributed tracing | Actual exported checkout chain/SQL spans/correlated logs and exact persisted background-recovery span link passed; scoped privacy scans passed. | No guarantee against every possible private-value flow or trace loss before export. |
| Monitoring / alerting | Admin-only System health page in the website shows live service, speed, error, alert and trace data (31 December 2026). Actual Jaeger/Prometheus/Grafana/SMTP pipeline, real changing metrics, API/owned-DB outage and sustained 5xx/latency Firing/delivery/Resolved cycles passed. | Controlled local rules/profiles; no production availability/SLA claim. |
| Clean UI | Catalog lifecycle, receipt/report/account/checkout/payment flows and 57 M2 viewport/state cases passed; requested M7 shell cleanup inspected at desktop/mobile and packaged. | No full WCAG/screen-reader certification. Broader redesign optional; fresh friend IDE journey remains open. |

## Acceptance register

| Tests | Status | Evidence / reason |
| --- | --- | --- |
| AT-01 | Local checks and owner-reported fresh-PC workflow passed | Local restore/build/assets/migrations/seeds retained. Earlier ZIP followed START-HERE on another PC with fresh CZone state; sign-in, Confirmed order, all-service stop and restart with preserved credentials/data explicitly reported passed. Exact tool versions and updated UI artifact recipient run remain to be recorded. |
| AT-02–03 | Passed scoped harness | Real valid/invalid/unknown login, lockout/429; missing/expired/tampered/wrong issuer/audience/kind/algorithm/key JWTs rejected. |
| AT-04 | Scoped ownership/RBAC checks passed | Catalog/user/last-Admin policies and order detail/status/cancel/receipt/payment/report/export ownership passed in the business suites. Human/machine separation independently reconfirmed by the API reference check. |
| AT-05 | Scoped local reset/hash checks passed | Salted hashes; pickup link single use/expiry passed with isolated five-second lifetime. Actual local SMTP reset-message delivery passed separately; same-user restored runtime token continuity/reuse checks passed with ordinary 15-minute behavior. No external mail delivery claim. |
| AT-06 | Scoped checks passed | SQL stores an authenticated encrypted envelope; authorized detail decrypts; status/browser masks; tag/cipher/AAD/unknown-key tests reject tampering. Restart and restored SQL fixture decrypt with preserved keys under the same Windows identity. |
| AT-07 | Scoped catalog workflow passed | Product create/edit/deactivate/stock/image/filter/version cases and actual MVC forms passed; V1.2-M1 adds safe unused lookup deletion/reference protection, lifecycle flow and 16 create/reassignment races. |
| AT-08 | Scoped SQL checks passed | Atomic reservations and concurrent physical adjustment/reserve race preserve Reserved/OnHand bounds; adjustment reasons persist. |
| AT-09 | Scoped order/receipt checks passed | Authoritative snapshots, decimal totals, zero/partial/full-discount payment cases and matching masked receipt DTO/MVC print layouts passed in recorded milestone 3/4 suites. No physical printer output claim. |
| AT-10 | Passed | 100 distinct one-unit orders, concurrency 50, stock 10: exactly 10 Confirmed/90 insufficient-stock Failed, OnHand=0/Reserved=0. Correctness run, not the reference p95 benchmark. |
| AT-11 | Passed | Unavailable multi-product cart leaves no partial allocation or physical deduction. |
| AT-12 | Passed | Concurrent same-key equivalent cart/phone/money-scale payloads and restart replay produce one order, stock effect and initial payment. Changed payload returns 409. |
| AT-13 | Passed | Expected-total mismatch fails with PRICE_CHANGED and durable release; no confirmation at an unacknowledged price. |
| AT-14 | Passed scoped restart harness | Abrupt Orders interruptions after reserve, persisted Confirming and remote commit recover within 30 seconds with one stock effect/payment. |
| AT-15 | Scoped races passed | Actual commit/release/expiry races have one terminal effect; Pending cancellation/restart release and delayed tombstone reserve passed; Confirming cancellation is rejected. Exhaustive chaos coverage is not claimed. |
| AT-16 | Scoped SQL checks passed | Concurrent same-key, changed payload, competing balance consumption, full settlement and restart replay preserve one effect and ledger/paid consistency. |
| AT-17 | Passed | Actual internal mutation routes reject human Admin/Cashier/InventoryManager; machine identity cannot manage staff/catalog or submit staff checkout. |
| AT-18 | Scoped SQL/export checks passed | Karachi sales/cash boundaries, ownership, masking, formula/CSV protection and actual export bounds verified. No claim of universal spreadsheet/re-save safety. |
| AT-19 | Scoped usability review passed | V1.2-M2's 57 browser state/viewport cases cover cart/checkout/pending/cancel/payment/report/account feedback; prior catalog layouts/receipt checks remain separate evidence. Keyboard/focus, no page overflow and sampled contrast reviewed. Later branding cleanup checked at 1366/390 and mobile-menu open. No full WCAG certification. |
| AT-20 | Scoped live proof passed | Actual MVC checkout trace preserves Web → Orders → Inventory HTTP parents and both owned SQL paths; correlated logs/private-value checks passed. Separate 21-span background recovery trace links the exact persisted acceptance span after an owned restart. No pre-export crash-losslessness claim. |
| AT-21 | Scoped live proof passed | Live metrics/Grafana queries and actual API/TestDb outage Firing/SMTP/Resolved passed. Sustained slow-500 traffic also fired unchanged two-minute 5xx/p95 rule copies after 147.69 seconds, delivered and resolved with fast 409 traffic; no production fault route or business-endpoint performance inference. |
| AT-22 | Scoped validation/security checks passed | Antiforgery/role denials, literal injection-shaped search, Razor encoding, unsafe image/size/pixel rejection and stock validation passed; later checkout/payment/report suites also recorded invalid money, overpayment, ownership, filter and CSV bounds. No universal penetration-test claim. |
| AT-23 | Scoped browser checks passed | No token in HTML/localStorage/sessionStorage; required session flags; logout ticket replay denied. Ten-minute token/role window and MVC restart logout are documented; no time-advanced ten-minute expiry run claimed. |
| AT-24 | Measured profile passed | Warm 1,000-product/10,000-order/20-client API workload; p50/p95/max, counts, throughput/failures and separate checkout acceptance/completion measured. Seven read p95 values <1s; 200 checkouts completed or returned persisted 202 within 2s. Exact hardware/profile, two completion tails, correctness and limits in reference-benchmark.md. |
| AT-25 | Scoped service/dependency checks passed | Four hosts/owned restricted databases; no MVC SQL/shared business DbContext/legacy runtime dependency. Actual API outages return stable Pending and recover; owned-DB offline/liveness/readiness/alert recovery passed. The shared SQL instance was not shut down; this is a scope limit, not an added requirement to interrupt unrelated databases. |
| AT-26 | Same-user snapshot and restored runtime passed; full recovery partial | Three disposable restores plus V2-staged settings/phone/protection rings drove four ready apps, real HTTP/MVC order/image access, restart-safe single-use reset, fresh sign-in after cache loss and new checkout/stock checks. Restores/owned apps/source fixtures removed. Same Windows user/login SIDs/original signer store; fresh-Windows/private-key installation and recipient setup remain unproven. |
| AT-27 | Partial | CLI/PowerShell, VS MSBuild/extracted archive and hosted CI build evidence retained. Owner reported shared-profile launch/sign-in/order confirmation and reaching the second MVC/API breakpoint. On 1 January 2027 the owner reported Ctrl+F5 launch, four ready services, a paid order and a later run without the health-check exception. A recorded stop of all four apps and a new-computer run of the latest archive remain pending. |
| AT-28 | Proposal-scoped model/source review complete | Seven model types/20 editable draw.io views reviewed against actual roles, boundaries, classes and order/reservation/payment behavior; 14 use cases, database/OOP explanation and representative test traceability. Official XSD/reference checks and rendered SVG review passed. Report/interface/viva material prepared. Instructor rubric beyond the proposal and grading remain unspecified; no new business-test result inferred. |

## How the tests run

`dotnet test` does not run the integration checks. Use the `scripts/Test-*.ps1` runners one at a time. They use separate test databases and ports 7110–7113, and installed Microsoft Edge for the browser checks. New screenshots go under `.local/`, which is not in Git.

For database setup and connection details, see [sql-setup.md](sql-setup.md).
