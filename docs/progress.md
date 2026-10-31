# CZone implementation checklist

Baseline: the two v1.2 documents in the repository root. P&DC is primary; OOAD (120751) describes the same implementation. Checkboxes mean completed work, not planned work.

## Resume checkpoint — 31 October 2026

Milestone 2 is complete within the secured-catalog scope below. The seven-project Debug and Release builds passed with zero warnings/errors. The final SQL/HTTP/browser regression passed, as did normal-profile startup, sign-in/catalog and an Inventory outage check. All owned apps are stopped; SQL is deliberately left running. See [resume-milestone2.md](resume-milestone2.md) for the next handoff and [security.md](security.md) for security limits.

SQL certificate validation is resolved. Development and isolated test databases were provisioned, migrated and seeded; encrypted connections and service database isolation were verified. The original database is confirmed missing, so the replacement uses fresh migrations and clearly synthetic data. The legacy project remains reference material.

Identity/JWT/RBAC, server-held MVC sessions, account recovery, catalog/stock/image workflows, basic instrumentation and a real-SQL/browser check harness are implemented. No checkout, phone encryption, full monitoring/alerting demonstration or completed OOAD deliverables are claimed.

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

- [ ] Decimal money rules, request normalization/fingerprints and persistent idempotency constraints.
- [ ] AES-256-GCM phone envelopes, key versions/AAD, persistent external keys and safe masking.
- [ ] Persist Pending intent before stock changes; atomic all-line reservations and terminal tombstones.
- [ ] Persist Confirming before commit; transactional confirmation/initial payment; cancellation races.
- [ ] Durable reconciliation/expiry workers, leases, bounded retries and status polling with stable IDs.
- [ ] C# real-SQL concurrency and restart/failure harness; AT-09–17 and AT-26.

## Milestone 4 — business workflows

- [ ] Orders/history/detail and ownership checks on every receipt/export/payment path.
- [ ] Append-only idempotent cash payments and atomic overpayment prevention.
- [ ] Print receipts, Karachi date filters, sales versus cash reports, safe bounded CSV exports.
- [ ] Admin users/audits, account pages and all loading/empty/error/pending/permission states.
- [ ] Replace every prototype with persisted API data; AT-18–19, keyboard and 390/768/1366 viewport review.

## Milestone 5 — operational proof and handover

- [ ] Pinned Compose profiles: Jaeger, Prometheus, Grafana, mail sink and local alert receiver.
- [ ] Actual MVC → Orders → Inventory → database traces; runtime/domain metrics with bounded labels.
- [ ] Versioned dashboards and alerts: unavailable/DB readiness 30s, 5xx and latency 2m; prove firing, delivery and resolution.
- [ ] Real load measurements, accepted/completed latency, outage recovery, backup/key restore, clean setup and CI.
- [ ] AT-20–27, API examples, screenshots, demo instructions and explicit failed/skipped results.
- [ ] OOAD use cases, class responsibilities, editable diagrams/exports and requirement traceability; AT-28.

## Open information

No missing answer blocks the next implementation milestone. Deadline, task allocation, P&DC cover roster and detailed OOAD rubric remain unspecified. The original database is confirmed missing; fresh synthetic data is the chosen baseline. Do not infer historical data or unspecified academic details. No public deployment is authorized.
