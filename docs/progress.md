# CZone implementation checklist

Baseline: the two v1.2 documents in the repository root. P&DC is primary; OOAD (120751) describes the same implementation. Checkboxes mean completed work, not planned work.

## Resume checkpoint — 31 October 2026

**Milestone 4 is complete after the owner resumed part 2.** History, payments, receipts, reports/CSV, Admin audit views and live dashboard data are implemented and verified. Current changes are uncommitted on milestone 3 commit `5d80e53`. See [resume-milestone4.md](resume-milestone4.md) for the current hand-off. Stop at this milestone boundary; milestone 5 has not started.

Milestones 1/2 are committed in `018911f`. Milestone 3 is complete within the durable-checkout scope below; its changes are uncommitted. The final checkout suite, accounts/catalog regression, locked restore and development upgrade/startup checks passed. See [resume-milestone3.md](resume-milestone3.md) and [security.md](security.md) for hand-off and limits. All owned app sets are stopped; SQL is left running.

SQL certificate validation is resolved. Development and isolated test databases were provisioned, migrated and seeded; encrypted connections and service database isolation were verified. The original database is confirmed missing, so the replacement uses fresh migrations and clearly synthetic data. The legacy project remains reference material.

Identity/JWT/RBAC, server-held MVC sessions, recovery and secured catalog are verified. Milestone 3 adds checkout, phone encryption and durable stock recovery. Full monitoring/alerting demonstration and OOAD deliverables remain pending.

## Milestone 1 — discovery and runnable interface

- [x] Read Codex context first and both specifications fully before editing.
- [x] Inspect installed .NET, Git, VS Code/C# Dev Kit, SQL instance, certificate, Docker/WSL.
- [x] Reinspect legacy source, SQL, reporting queries and compiled DLL method bodies; record limitations.
- [x] Pin SDK, create four independently runnable projects and service configuration.
- [x] Build Bootstrap dashboard and order-entry shell with local versioned assets.
- [x] Add honest liveness/readiness and safe diagnostic foundations.
- [x] Provide PowerShell start/stop/smoke checks and VS Code tasks/debug guidance.
- [x] Restore, build, publish/static-asset check, HTTPS smoke test and shutdown check.
- [x] Record results and next steps. Milestone 1 does not complete AT-01 or AT-27 in full.

### Milestone 1 result — 31 October 2026

The requested structure/UI milestone is complete. The broader SRS discovery/setup phase remains partial until migrations, synthetic seeds and restricted database identities are implemented in milestone 2; this scope decision is recorded in [0001-foundation.md](decisions/0001-foundation.md).

| Verification actually run | Result |
| --- | --- |
| Locked restore; Debug solution build; Release MVC publish | Passed. Final solution build: zero warnings/errors. Required published assets match source hashes. |
| Local tool restore / DLL review | Passed; 74 managed method bodies decoded. No legacy binary executed. |
| Legacy preservation | All 203 reference file SHA-256 hashes unchanged. Original RAR is not supplied. |
| PowerShell startup with and without build | Passed; four separate processes on trusted localhost HTTPS ports 7100–7103, per-service logs. |
| HTTP smoke | Passed; both pages, all local framework/icon/custom assets, three real API health probes, safe headers, expected 503 API readiness, absent checkout route, antiforgery 400. |
| Browser shell review | Six page/viewport combinations passed at 390/768/1366 px; no horizontal page overflow, local assets/fonts, keyboard skip link; mobile navigation focus/Escape/restore. Screenshots in ignored `.local/screenshots`. |
| Dependency outage | Stopped the owned Inventory process; MVC remained available and showed one Unreachable service plus two Running services. |
| Startup ownership and shutdown | Duplicate startup refused without overwriting state. Stop script verified ownership, stopped the remaining owned apps and removed state; final app set also shut down successfully. |
| Script syntax / asset manifest | PowerShell parsing passed; exact URLs and hashes recorded in frontend-assets.json. |
| SQL | Actual shared-memory Windows-authenticated query passed. Encrypted SQL failed certificate trust. No databases/schema/data/settings modified. |
| dotnet test | Exited successfully with no test projects: **zero tests executed**. No business test suite is claimed. |
| Git | Initialized local repository; no commit or remote. Verified legacy extraction/local state ignored. |

Intermediate failures: initial sandbox could not access user template/certificate/credential stores or NuGet; checks were rerun with native tool approval. A rebuild while apps ran failed due to Windows DLL locks, then passed after shutdown. Shutdown's first implementation exposed a PowerShell 5 JSON-array iteration issue; corrected and retested. See [rubric-evidence.md](rubric-evidence.md) for partial/not-run AT statuses and [environment.md](environment.md) for tooling evidence.

The app set is stopped at handoff. Follow README to start it. No authentication, business persistence, catalog/checkout, phone encryption, OpenTelemetry exporter, metrics/dashboard/alerting or OOAD diagram is claimed implemented. Next: resolve SQL certificate trust, provision three service databases and restricted identities, add owned migrations/seeds and implement Identity plus secured Inventory. Missing deadline/roster/rubric details do not block that work.

## Milestone 2 — database and secured catalog

- [x] Resolve SQL TLS trust and verify application connections; provision only the three development databases and separate restricted service credentials.
- [x] Pin EF Core/provider/local EF tool; add service-owned migrations, Identity roles and explicit synthetic seeds.
- [x] Identity password hashing, RS256 JWTs, strict validation, user/service token separation, login throttling/lockout.
- [x] Server-held MVC tokens, secure session-reference cookie, persistent protected data-protection keys, antiforgery and logout.
- [x] Account recovery through local mail sink, single-use expiring reset tokens, last-Admin protection.
- [x] Inventory brands/categories/products, pagination, validated images, rowversion/ETags and audited adjustments.
- [x] Early OpenTelemetry/logging foundations; real API-backed dashboard/catalog and role-aware UI.
- [x] Run AT-02–08, AT-17, AT-22–23 as applicable; update evidence with actual results. AT-06 phone encryption and reservation/order-specific portions remain explicitly deferred.

### Milestone 2 result

SQL TLS now passes with Microsoft.Data.SqlClient: explicit `127.0.0.1` transport, validated certificate name `localhost`, encryption enabled, and no trust bypass. Native Windows SQL clients' handling of `localhost` caused timeouts with loopback-only listeners; waiting/retrying alone did not resolve it. The administrator helper now uses the actual .NET provider. It has been executed successfully through Windows UAC. SQL listens only on IPv4/IPv6 loopback, and no firewall rule was added.

Fresh CZoneIdentityDb, CZoneInventoryDb and CZoneOrdersDb have service-owned migrations. Each app has a different SQL login with DML rights on its own schema; checks passed for encrypted TCP, no DDL/db_owner/sysadmin and denied access to the other databases. Runtime credentials are in per-project .NET user-secrets. The legacy database is confirmed missing and is not needed for the synthetic replacement.

The three staff roles/accounts and three explicitly labelled demo products were seeded through restricted service connections. Existing seeds/passwords are preserved on rerun. Orders currently contains only its audit schema; no checkout workflow is claimed. Development initialization was rerun successfully after adding its machine-client seed. A vulnerable transitive PKCS package reported by NuGet was overridden with patched 10.0.14.

### Milestone 2 verification — 31 October 2026

| Check actually run | Observed result |
| --- | --- |
| Debug and Release solution builds | Seven projects; zero warnings/errors after an explicit null check corrected a Release compiler warning in the harness. |
| Restricted SQL connections | Development and test profiles passed trusted encrypted TCP, own-schema DML, no DDL/db_owner/sysadmin and denial of other service databases. |
| Migrations and seeds | Three development and three isolated test databases up to date; explicit roles/accounts/products preserved on rerun. Orders has audit persistence only. |
| Token and account checks | Staff/machine issuance; missing/expired/tampered/wrong issuer/audience/kind/algorithm/key rejected; RBAC, independently salted hashes, generic login errors, persistent lockout, single-use/expired recovery, password change, disabled new issuance and last-Admin race passed. |
| Catalog/concurrency checks | CRUD, normalized uniqueness, numeric validation, stale versions including unchanged payloads, literal search, pagination bounds, concurrent duplicate-key replay and competing adjustments, integer bound and reserved-counter fixture passed against SQL Server. This is not a reservation protocol test. |
| Images and API contracts | Actual JPEG/PNG/WebP content accepted and sanitized; SVG, oversize and excessive pixels rejected; authorized streaming, summary roles and OpenAPI bearer/idempotency declarations passed. |
| Installed Edge | 18 page/viewport combinations at 390/768/1366; local assets, page overflow, skip-link/mobile navigation, empty state, Razor encoding, role denials, cookie flags, absent browser token storage/HTML, logout replay and antiforgery passed. Screenshots are ignored under `.local/milestone2-browser`. Tables scroll within their containers at narrow widths. This is a scoped smoke/accessibility check, not full WCAG certification. |
| Login throttling | Real API requests reached 429. |
| MVC Release publish | Local CSS, framework/custom JS, fonts and vendored frontend licenses present and hash-matched. |
| Locked restore | Passed without warnings on the native retry with fresh HTTP metadata. Earlier sandbox/cached retries returned NU1900 because vulnerability metadata was unavailable; audit was not disabled. |
| Normal development profile | Startup reported Web/Identity/Inventory ready=200 and Orders ready=503 as designed. Real API login/catalog and MVC antiforgery sign-in/catalog passed. Stopping only the verified owned Inventory process left MVC available with a truthful outage message; image proxy returned 503. The remaining owned app processes were then stopped. |
| Preservation and tooling | All 203 legacy reference hashes unchanged. PowerShell scripts parse; VS Code tasks JSON parses. |

Failures retained: sandbox could not see the existing private signing certificate; initialization refused replacement and the approved native run reused it. First browser run failed skip-link focus because the sign-in input had autofocus; removing autofocus fixed the check. First Release compilation exposed a nullable certificate lookup warning, corrected before the clean build. A handoff hash-check command initially mishandled PowerShell 5 JSON arrays; its output was discarded and a strict 203-file check rerun successfully.

Local recovery uses a private `.eml` pickup sink while Docker/mail infrastructure is absent. It is not SMTP-delivery evidence. Test reset expiry is five seconds through the same provider; normal expiry is 15 minutes. SkiaSharp replaces the briefly evaluated ImageSharp dependency; its license/native third-party notices are retained in `docs/licenses`. Basic OpenTelemetry has no demonstrated collector/dashboard/alert path yet. `dotnet test` does not run the console harness: use `scripts/Test-Milestone2.ps1`.

The final regression passed after the image-proxy failure handling, wording and compiler fixes. Its test apps were stopped by the runner. The normal-profile check used a temporary ignored helper under `.local/Verify-Development.ps1`; it read credentials privately and validated PID/start-time/DLL ownership before stopping Inventory. No business data was changed by that read-only sign-in/catalog/outage check. Next implementation milestone: durable checkout and reservations. Do not start it until the owner chooses to continue.

## Milestone 3 — correct distributed checkout

Implementation completed after commit `018911f`. The final complete checkout suite passed with decimal-scale replay checks, followed by the accounts/catalog regression. Additive development migrations and persistent phone-key initialization succeeded; normal-profile startup, private sign-in/catalog/checkout shell and safe Inventory-outage checks passed. No real checkout was created by the read-only normal-profile smoke.

- [x] Decimal money rules, request normalization/fingerprints and persistent idempotency constraints.
- [x] AES-256-GCM phone envelopes, key versions/AAD, persistent external keys and safe masking.
- [x] Persist Pending intent before stock changes; atomic all-line reservations and terminal tombstones.
- [x] Persist Confirming before commit; transactional confirmation/initial payment; cancellation boundary and reservation races.
- [x] Durable reconciliation/expiry workers, leases, bounded retries and status polling with stable IDs.
- [x] Run C# real-SQL concurrency/restart/failure harness and record scoped AT-09–17/26 results. Receipt and later-payment portions (AT-09/16) and full disaster recovery (AT-26) remain explicitly pending.

### Milestone 3 result — 31 October 2026

Additive migrations `20261031122226_DurableReservations` and `20261031122238_DurableCheckout` applied successfully to isolated test and normal development databases. Existing roles/catalog/passwords were preserved; normal and test profiles have separate persistent DPAPI phone keys. Runtime SQL connections again passed strict TLS and service isolation. SQL holds per-reservation transaction locks, conditional product updates and captured item snapshots; Orders saves Reserve/Commit/Release intent without a SQL transaction across HTTP. See [decision 0003](decisions/0003-durable-checkout.md) and [security.md](security.md).

Observed passes: money/phone/cart normalization and crypto tamper/AAD/key tests; human/machine separation on real mutations; atomic unavailable carts; terminal/expiry/commit/release contention; existing snapshots after deactivation; correct zero/partial/full-discount order/payment cases; price/discount/overpayment rejection with stock release; ownership and encrypted SQL persistence. An actual Inventory outage returned a durable Pending response within two seconds, accepted the same key without duplication and reconciled after the API returned.

The 100-order/concurrency-50 run repeatedly produced exactly 10 Confirmed and 90 insufficient-stock Failed with OnHand=0/Reserved=0. Observed completion times varied (including 4.6, 5.2 and 22.3 seconds across runs), including reconciliation and local setup load; these are correctness runs, not the reference-dataset p95 benchmark. Equivalent duplicate-line/phone checkout requests produced one order/stock effect/initial payment, including replay after restart.

Abrupt Orders restarts after reservation, saved Confirming and remote commit each recovered within 30 seconds (observed roughly 8–24 seconds across runs), with exactly one physical stock effect and payment. Pending cancellation survived restart, released stock and prevented a delayed reserve from recreating it. The SQL COPY_ONLY/checksummed backup restored into a new disposable database and its phone decrypted using a separately preserved protected key file. Only the verified disposable copy was dropped. This proves phone-data recovery under the same Windows identity; complete signing/session-key or fresh-Windows disaster recovery is not claimed.

The browser's 18 page/viewport regression and actual cart/retry/pending/poll/confirmation flow passed after fixing mobile overflow. An actual Orders outage exercised the retry page's preserved key/cart/expected total; final totals are withheld while processing and full phone is absent from status pages. Pending layouts passed at 390/768/1366; confirmed at 390/1366; the desktop retry page also passed. Screenshots are ignored under `.local/milestone3-browser`. Receipts/history/additional payments/reports remain milestone 4, so AT-09 receipt and AT-16 are not claimed complete. Full AT-26 and exported tracing/monitoring/alerting remain later proof.

The final full run after the money-scale fix passed: 100 orders/concurrency 50 yielded exactly 10/90 with zero stock/reserved (5.1 seconds including reconciliation); three restart points recovered in 8.5/8.8/8.7 seconds. Concurrent physical adjustment versus reservation also passed. These timings are this test run's observations, not reference-load benchmark results. The refreshed milestone 2 regression passed accounts, SQL catalog/image/version races, OpenAPI, 18 browser layouts, sessions/roles/antiforgery and login 429. Its older printed checkout-pending footer was corrected for future runs.

Seven-project Debug/Release builds passed with zero warnings/errors; final locked restore passed without warnings. PowerShell parsing and VS Code tasks JSON checks passed. Release publish/asset verification includes checkout.js. All 203 legacy reference hashes still match; no legacy runtime was executed and no M3 Git commit was made. The temporary normal-profile helper read credentials privately, verified the authorized checkout shell and stopped only owned processes; no credential was printed. SQL remains running.

Failures/corrections retained: NuGet access initially blocked by the sandbox, then approved native restore passed; four C# params/target-typed-new errors were corrected; the first restart harness waited indefinitely for an inherited redirected pipe despite a healthy restarted API, fixed by waiting on the helper process without pipe EOF; first 390px checkout render overflowed because absolute screen-reader table labels were not anchored to their scroll container, fixed and retested. Review found decimal scale (`10` versus `10.00`) could change the hash of equal money; canonical fixed-two-decimal fingerprint fields and explicit replay checks were added. No successful result is inferred for an unrun check.

## Milestone 4 — business workflows

Owner resumed part 2, now complete. Sales/stock report APIs/pages, protected bounded CSV, owned Admin audit reads/views and live dashboard aggregates/recent sales passed the complete milestone 4 SQL/browser suite. No new schema, package or key was needed. Earlier pause text records the historical first-half boundary and is superseded by this result.

Owner requested only the first half, then an explicit pause until the token limit resets. Part 1 is complete: order history/detail, receipt printing and additional idempotent cash payments. Part 2 has not started. No new migration was needed: the existing payment schema supports additional append-only cash entries.

- [x] History/detail, receipt/payment and export ownership.
- [x] Part 1: append-only idempotent cash payments and atomic overpayment prevention.
- [x] Print receipts, Karachi date filters, separately dated sales/cash reports and protected bounded CSV exports.
- [x] Admin user/account workflows (earlier milestones), owned audit views and scoped empty/error/pending/permission states.
- [x] Live business API data, scoped AT-18–19 checks and keyboard/390/768/1366 review. Final operational failure/accessibility review remains milestone 5; no formal WCAG certification claimed.

### Milestone 4 part 2 result

The complete console suite passed part 1's SQL payment/ownership/receipt checks plus reports/export/audit checks. Fixtures on either side of Karachi midnight proved ConfirmedAtUtc sales grouping and OccurredAtUtc cash collection are separate: a cashier's selected day had sales 100 PKR, cash 120 PKR and current due 80 PKR; Admin's same day had sales 200, cash 150 and current due 150. Creator filters, ownership, invalid ranges and InventoryManager/Cashier report restrictions passed. Stock math, low-stock filtering and checked timestamps use real data. All three Admin audit endpoints returned persisted events and rejected Cashier access.

CSV byte checks passed formula-like ASCII/full-width/control prefixes, whitespace, commas, quotes, newlines, masked phones and ownership. Actual 5001-row sales and stock fixtures were rejected with 409 rather than truncated. Maximum export is 5000 rows; maximum report/audit date range 366 days, default last seven Karachi dates. Protection is for spreadsheet viewing, not a universal spreadsheet/re-save guarantee. Export-only invalid-AAD test envelopes were never decrypted and were removed with guarded test fixtures. See [decision 0004](decisions/0004-reports-and-exports.md).

Browser checks passed 36 page/viewport combinations: 18 baseline, 9 history/detail/receipt and 9 sales/stock/audit, with keyboard/mobile navigation and role denials. Tests verified actual populated audit rows from Orders, Identity and Inventory, real Cashier sales/cash figures, receipt masking/print CSS and an MVC payment. Screenshots are ignored under `.local/milestone4-browser`; selected desktop/mobile captures were visually reviewed. Debug/Release builds and publish/static-asset verification passed without warnings/errors. Normal-profile startup/private report/audit page smoke also passed; no new normal-profile checkout/payment was submitted. Full milestone 2/3 suites were not rerun here.

Corrections retained: generic minimal audit routing initially triggered SDK analyzer AD0001 warnings; native MVC controllers removed the warning. A report fixture initially polled another cashier's order using the wrong token and correctly received 404; the harness now uses its owner token. Stock export fixture expected a leading space removed by catalog normalization; corrected to assert stored content. Visual review found MVC's route `action=Index` binding into the audit action filter; renamed to EventAction and strengthened tests to require persisted rows and an empty default filter. The corrected complete run passed. Source changes are uncommitted. All 203 legacy hashes remain protected; SQL/server/keys were not reconfigured. Milestone 5 remains open.

### Milestone 4 part 1 result — paused

Debug/Release builds passed with zero warnings/errors. The first-half console suite passed real SQL checks: twelve same-key cash requests (equal decimal scales) produced one effect; four distinct 40-PKR requests against an 85-PKR remaining balance accepted exactly two and rejected two; final settlement/restart replay did not duplicate payment. Persisted ledger sum equals the paid cache. Zero/negative/rounded-to-zero payments failed. History/list/receipt ownership, phone masking, Admin access, InventoryManager denial, page-size bounds, processing/payment filters and Karachi midnight boundaries passed. Payment insert, paid amount and audit commit in one transaction under a per-order SQL lock. Existing successful payment keys retain their payload/recorder checks even after full settlement.

Browser checks passed the 18 baseline layouts plus history/detail/receipt at 390/768/1366 (27 page/viewport combinations total), keyboard/mobile focus, masked receipt HTML and print CSS hiding controls/navigation. A real MVC antiforgery payment updated paid/due and InventoryManager was denied history. Screenshots are ignored under `.local/milestone4-part1-browser`; selected desktop/mobile captures were visually reviewed. Physical printer output is not claimed tested. First attempt passed SQL but hit an Edge DevToolsActivePort sharing race; a bounded startup-file retry fixed it and the scoped suite rerun passed.

Publish verification includes `orders.js`. No new dependency/migration/key was introduced and development business data was not changed. Full milestone 2/3 suites were not rerun in this part; the scoped suite reuses their relevant browser/security coverage. Cashier is shown by stable staff ID on receipts; friendly-name resolution can be considered later without cross-database joins. Lists are paginated; detail shows latest 100 ledger entries with total count. Paid/balance on a receipt are values at the time opened; captured commercial terms remain immutable. All order API responses are no-store.

Next on resume: sales-versus-cash reports, stock reports, masked/formula-safe bounded CSV exports, Admin audit views, dashboard aggregates and final loading/error/pending/accessibility review. AT-18 and remaining AT-19 portions are still open. Pause here; do not continue automatically.

## Milestone 5 — operational proof and handover

- [ ] Pinned Compose profiles: Jaeger, Prometheus, Grafana, mail sink and local alert receiver.
- [ ] Actual MVC → Orders → Inventory → database traces; runtime/domain metrics with bounded labels.
- [ ] Versioned dashboards and alerts: unavailable/DB readiness 30s, 5xx and latency 2m; prove firing, delivery and resolution.
- [ ] Real load measurements, accepted/completed latency, outage recovery, backup/key restore, clean setup and CI.
- [ ] AT-20–27, API examples, screenshots, demo instructions and explicit failed/skipped results.
- [ ] OOAD use cases, class responsibilities, editable diagrams/exports and requirement traceability; AT-28.

## Open information

No missing answer blocks the next implementation milestone. Deadline, task allocation, P&DC cover roster and detailed OOAD rubric remain unspecified. The original database is confirmed missing; fresh synthetic data is the chosen baseline. Do not infer historical data or unspecified academic details. No public deployment is authorized.
