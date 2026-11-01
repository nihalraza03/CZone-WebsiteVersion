# CZone implementation checklist

Baseline: the two v1.2 documents in the repository root. P&DC is primary; OOAD (120751) describes the same implementation. Checkboxes mean completed work, not planned work.

## Active forward plan — CZone Web version 1.2

The owner requested a broader improvement/release plan and selected **inventory and catalog workflow first**. [roadmap-v1.2.md](roadmap-v1.2.md) is now the forward checklist/addendum. Original milestones 1–5 below retain their historical evidence; remaining work is mapped into V1.2-M1–M5 rather than reset or discarded. The existing SRS/context document version 1.2 is distinct from this application release plan.

Owner clarification: Visual Studio IDE is the intended application run/debug path for both the owner and friends receiving the RAR/ZIP. V1.2-M4/M5 now require a Visual Studio-first guide/shared startup profile and an actual clean-recipient archive test inside that IDE; CLI-only success does not complete handover. VS Code/PowerShell remain supported. This is a planning clarification, not verified IDE execution.

- [x] Record safe brand/category deletion requirements, usability review, Visual Studio support and clean-recipient RAR/ZIP handover requirements.
- [x] Define five revised milestones and explicit new acceptance cases; carry forward original security/concurrency/tracing/monitoring/OOAD obligations.
- [x] Inspect IDE metadata: Visual Studio Community 2026 18.11.12324.101 with ASP.NET workload found through a filtered vswhere query. Owner subsequently reported four-service shared-profile launch and sign-in; deliberate breakpoint/stop verification remains pending.
- [x] V1.2-M1: inventory/catalog completeness, safe Delete, explicit lifecycle/filter actions and actual MVC/race/permission/version tests.
- [x] V1.2-M1 first slice: safe brand/category Delete with confirmation, retained audit, version/role/reference protection and scoped MVC/API/SQL/browser regression.
- [x] V1.2-M2: end-to-end usability and interface refinement from recorded findings.
- [x] V1.2-M2 inventory slice: safe product return context, All-products filter fix, availability explanations and mobile long-name catalog rows.
- [x] V1.2-M3: remaining alert/recovery-link/performance evidence, within the recorded test profiles.
- [x] V1.2-M3 first slice: exported background-recovery trace links the persisted acceptance span after an actual owned Orders restart.
- [x] V1.2-M3 sustained alerts: unchanged two-minute error/latency rules fired, delivered local notifications and resolved under actual isolated HTTP traffic.
- [x] V1.2-M3 benchmark: warmed reference dataset and 20-client read/checkout measurements, correctness and cleanup verified; NFR-02/03 met for the measured API workload.
- [ ] V1.2-M4: fresh setup/full key recovery and verified Visual Studio plus existing CLI/VS Code workflow.
- [x] V1.2-M4 first recovery slice: quiescent three-TestDb backup/disposable restore, protected settings, signer, protection/phone rings and image verified under the same Windows identity.
- [x] V1.2-M4 IDE preparation: shared four-project launch profile and installed Visual Studio MSBuild locked restore/build; actual GUI run/debug/stop still pending.
- [x] V1.2-M4 owner-reported IDE smoke: CZone local launched four services in four terminals, sign-in worked and the original order became Confirmed after continuing a cancellation pause.
- [x] V1.2-M4 owner-reported MVC/API breakpoint hits: reached the second breakpoint; subsequent health-probe cancellation was attributed by the owner to a long pause. Final health/page recovery and IDE shutdown remain unverified.
- [ ] V1.2-M5: tested source RAR/ZIP, API/demo/CI and OOAD handover.

V1.2-M1, M2 and M3 are complete within their recorded scopes. M4 is in progress: expanded same-user recovery and IDE preparation passed; cross-Windows recovery, fresh setup and actual Visual Studio owner/friend execution remain. No archive, clean-recipient or IDE runtime success is claimed. Keep normal/test apps and monitoring stopped at handoff, preserve volumes/keys/data and leave SQL Server running. The newest checkpoint below supersedes earlier paused/pending/running-demo statements.

## V1.2-M4 owner breakpoint follow-up — 1 November 2026

The owner reported pressing Continue on the second MVC/API breakpoint, then `TaskCanceledException` at `DatabaseHealthCheck.CheckHealthAsync` line 17. The owner subsequently explained that the debugger pause was too long. Source inspection confirms the periodic readiness publisher has a three-second cancellation budget and five-second interval; this schema-read probe is separate from checkout. Its cancellation propagates to framework health-check handling rather than being treated as a successful database response. A long debugger pause is consistent with the report, but no live health response or precise cancellation trigger was independently inspected.

Recorded deliberate MVC/API breakpoint hits as **owner-reported evidence**. Do not infer successful final page rendering, healthy probes after resume, stock/payment checks, Ctrl+F5 or shutdown from this message. The owner's IDE session may still be running. Updated visual-studio.md with the separate probe timeout and readiness checks after resuming/removing breakpoints. No application code, debugger setting, SQL configuration, timeout, build or integration test changed/run; no processes were started/stopped by the agent. M4 remains open for the outstanding IDE and recovery/setup checks.

## V1.2-M4 owner IDE report and cancellation guidance — 1 November 2026

The owner selected **CZone local** in Visual Studio and reported all four services running in four terminals, successful sign-in, then `System.Threading.Tasks.TaskCanceledException` in Inventory `ReservationService.ReserveAsync` at its EF save. The owner had not performed the deliberate MVC/API breakpoint exercise. After being asked to continue with F5 and inspect the original order rather than submit again, the owner reported **it becomes Confirmed**.

Code inspection shows that Orders durably accepts the order before an 800ms immediate-workflow budget, propagates that cancellation through its Inventory HTTP call, and retains the database-backed reconciliation worker. This makes the reported exception consistent with an expected cancelled attempt observed by the debugger; the completed order supports that interpretation. The stack trace does not alone prove the precise cancellation trigger or the debugger's exception settings. No production code, timeout, retry, transaction, SQL/certificate setting or debugger setting was changed.

Recorded as **owner-reported shared-profile launch, four processes, sign-in and eventual order confirmation**. This is not an independent health/stock/payment check, an explicit IDE restore/build result, deliberate breakpoint-hit proof, Ctrl+F5 proof or shutdown verification. The owner's IDE processes may still be running; the agent did not launch, restart or stop them. Earlier agent-stopped checkpoints do not describe the current owner-run session.

Expanded [visual-studio.md](visual-studio.md) with exact executable lines, F9/red-dot creation, browser trigger, F5/yellow-arrow hits and removal/Shift+F5 steps. Added targeted cancellation/Exception Settings guidance linked to Microsoft documentation. Runtime success after Continue must be checked before treating a pause as expected; other exceptions are not blanket-disabled. M4 remains open for the remaining IDE and recovery/setup acceptance. Documentation-only change; no build/integration rerun or business mutation performed, and prior uncommitted work is preserved.

## V1.2-M4 first recovery and IDE slice — 1 November 2026

Added `scripts/Test-RecoverySnapshot.ps1`, `--recovery-snapshot` and `RecoverySnapshotChecks.cs`. This extends the previous Orders-only recovery proof without changing production cryptography or weakening the test-profile guards. The runnable method and remaining recovery boundaries are in [recovery.md](recovery.md).

| Verification actually run | Result |
| --- | --- |
| Build and syntax | Corrected Debug solution build passed with zero warnings/errors. First build failed on an async span lifetime and platform/nullability diagnostics; fixed before execution. Recovery runner PowerShell parsed. |
| SQL/test setup | Existing three test logins passed trusted encrypted TCP, own-schema DML and denial of DDL/admin/cross-service access. No database initialization/reset. All four test apps live/ready 200. |
| Quiescent snapshot | Created a synthetic lookup/product/sanitized image and Confirmed/Done checkout, then stopped all four owned apps before backing up databases/files. |
| Three SQL restores | Identity, Inventory and Orders each passed COPY_ONLY/CHECKSUM backup, VERIFYONLY and restore into a new GUID-named database. Restricted service logins queried their respective restores. Password hash/Cashier role, stock/catalog/image reference, encrypted order/item/totals and one payment verified. All three generated restore databases were removed after exact physical-file ownership checks. Backups remain in SQL's default backup directory. |
| Configuration and keys | Four user-secrets configurations recovered from DPAPI-protected snapshots with exact byte checks; recovered connection settings used for restores. Password-encrypted signing PFX and DPAPI-protected random password reopened; ephemeral signer matched the copied public validator and verified an RS256-equivalent challenge. No certificate-store import/replacement. Copied Identity/Web rings decrypted prior canaries with actual application names and automatic generation disabled; empty ring failed without generating replacements. Copied phone ring decrypted the restored order. |
| Image | Actual uploaded PNG copied with matching SHA-256; restored product reference matched. Generated source image removed after fixture cleanup. |
| Visual Studio preparation | Added source-controlled `CZone.slnLaunch` → `CZone local`, four Start actions only, relative paths and no secrets. Existing https profiles retain ports 7100–7103 and explicitly set `CZONE_TEST_PROFILE=false`. Profile paths/actions/URLs parsed and checked. |
| Installed Visual Studio toolchain | Filtered vswhere found Community 2026 **18.11.12324.101** plus ASP.NET workload. Its actual **MSBuild 18.11.1.51303** completed locked restore and Debug solution build, exit 0, without warning/error output. This is CLI/toolchain proof, not GUI debugging. Log ignored at `.local/visual-studio-msbuild.log`. |
| Owner's existing SQL | All three development logins separately passed trusted TLS/isolation before inviting manual IDE verification. No development data reset or seeded business mutation. |
| Cleanup / preservation | Read-only verifier found zero M3 products/lookups/orders; 3 baseline products, zero orders/payments and the same 180 older reservation tombstones. All 203 legacy SHA-256 hashes unchanged. Final check found no app processes/ownership files, Docker/backend processes or running WSL distributions; SQL remains Running. |

The complete live recovery execution passed on its first run after the compiler fixes. Private evidence is ignored under `.local/recovery-proof/04c3e5088b3d483aae4438518257f371/result.json`; private protected configuration/key copies remain beside it and must stay outside friend/source archives. No key/secret was committed, no production data restored/overwritten and no server configuration changed. Prior uncommitted M3 work is preserved; no commit/push was made.

**Limits / next:** this is same-user/same-machine/same-SQL-instance recovery. Protection-ring canaries and signing challenges do not prove restored Identity reset tokens, MVC sessions, JWT issuance or an actual four-app startup against the restored databases. MVC's in-memory session cache still disappears on restart. Portable export/reprotection after losing Windows DPAPI credentials, replacement-instance login mapping, monitoring-state recovery and a real fresh-Windows setup remain open. M4 stays unchecked.

Windows computer-use initialization succeeded, but app discovery failed because its native pipe was unavailable. No UI actions were taken. [visual-studio.md](visual-studio.md) now supplies the concrete F5/breakpoint/Shift+F5 and Ctrl+F5 acceptance path. The owner has been asked to try the shared profile and report its result; until then IDE execution remains pending. Do not count MSBuild, installed workload or JSON parsing as an IDE run/debug/stop pass. Next continue that verification and the remaining recovery/setup work; M5 exact friend archives/CI/OOAD remain later.

## V1.2-M3 benchmark completion — 1 November 2026

The resumed benchmark passed its measured NFR-02/03 targets. The complete hardware, method, p50/p95/max/counts, limitations and reproduction instructions are in [reference-benchmark.md](reference-benchmark.md). Together with the existing exported recovery-link and sustained-alert proof, this closes **V1.2-M3**, not the full release.

| Verification actually run | Result |
| --- | --- |
| Test SQL / app readiness | All three restricted test logins passed trusted encrypted TCP, own-schema DML, denied DDL/admin and denied cross-service access. Four isolated apps returned live/ready 200. The interrupted run's fixtures were cleaned before new seeding. |
| Reference dataset | 1,000 generated products plus 3 baseline products; 10,000 valid historical orders with encrypted phones, snapshots, initial payments and committed reservations. Seeding took 12.14s, excluded from timings. Twenty warm-up checkouts made 10,020 orders at read start; 200 measured checkouts made 10,220 at checkout end. |
| Actual hardware/profile | Windows 11 Pro build 26100; i7-7820HQ, 4 cores/8 logical processors; 15.88 GiB usable physical RAM; SDK 10.0.403/runtime 10.0.14; local SQL 17.0.1000.7 Standard Developer Edition. Development/Debug native apps, trusted HTTPS, instrumentation on, OTLP export and Docker/WSL off. Same laptop runs the driver and development tools. |
| Read measurement | 20 logical clients, 60.31s including drain, 8,918 HTTP 200 responses, zero failures/timeouts, 147.87 requests/s. All seven endpoint p95 values <=1s; slowest was order page at 690.63ms, then sales aggregate 620.94ms. Maximums of 1,135.55/1,084.41ms show the target is p95 rather than every response. |
| Checkout measurement | 200 new real API checkouts, concurrency 20, 5.39s total, 37.09 orders/s. Acceptance p50/p95/max 192.51/496.77/871.20ms; observed completion 192.58/496.94/4,612.39ms. 198 HTTP 201 and 2 HTTP 202, zero failures, all Confirmed. The two completions >2s had durable 202 responses within 0.88s, meeting NFR-03's alternative; no acceptance exceeded 2s. |
| Stock/payment/replay | All 220 warm-up/measured orders Confirmed; affected stock fell exactly once per quantity with Reserved=0, one PKR 1 initial payment per order, same-key replay retained the ID/stock/payment effect. These are separate from timed samples. |
| Cleanup verification | Added a read-only `--verify-reference-cleanup` mode and automatic post-cleanup verification. Using the guarded restricted SqlClient settings, it found zero M3 products/lookups/orders, 3 baseline products, zero orders/payments, and zero active reservations/reservation items. 180 pre-existing terminal reservation tombstones remain, newest created 31 October 2026; they predate this run and were preserved. |
| Build / static / preservation | Debug solution and final cleanup-verifier builds passed with zero warnings/errors; PowerShell parser passed. All 203 legacy hashes unchanged. No production behavior, migration, dependency, SQL-server configuration or private key changed. |
| Final shutdown | Zero owned CZone app/benchmark processes, no normal/test process state files, Docker Desktop/backend count 0, no running WSL distributions; MSSQLSERVER remains Running. No commit/push or archive/public deployment. |

Safe detailed results remain ignored under `.local/benchmark-evidence`; the checked-in report preserves aggregate evidence. After measurement, a separate ODBC `sqlcmd` cleanup probe to `localhost` timed out; the verified application IPv4/TLS SqlClient path succeeded for the read-only cleanup checks. No certificate bypass/server change was used. The first metadata-query failure and deliberate pre-limit warm-up interruption below remain recorded and are not counted as successful runs.

Scope: one local Development/Debug workload, fixed detail IDs and a balanced route mix with one-item historical orders. No MVC-rendering, image/export, random-browsing, full-monitoring-profile benchmark or CPU parallel-speedup claim. SQL CPU sampling was unavailable to the Windows user and recorded as null. Broad business/UI suites were not rerun because this slice changes only the test harness/documentation.

**Next: V1.2-M4.** Implement/verify full data plus signing/session/phone-key recovery and fresh setup, then the shared Visual Studio startup/debug/stop path. The installed IDE and existing same-user phone restore are partial evidence only. Source RAR/ZIP, exact friend-machine IDE verification, hosted CI and OOAD release artifacts remain M5. This checkpoint supersedes the pause below; no interrupted benchmark fixtures remain.

## V1.2-M3 benchmark pause — 1 November 2026

Paused immediately at the owner's token-limit request. **M3 remains incomplete; no valid reference-benchmark result is claimed.** Resume this slice before M4. Existing M1/M2, recovery-trace and sustained-alert evidence remains unchanged.

- Added `scripts/Test-ReferenceBenchmark.ps1`, integration mode `--reference-benchmark` and `ReferenceBenchmark.cs`. These are uncommitted work. The runner verifies the existing restricted test connections rather than resetting databases, records actual hardware, starts only test apps and stops them in `finally`. It uses the normal Development/Debug profile with instrumentation enabled, OTLP export disabled and Docker/WSL off.
- The workload seeds 1,000 synthetic products and 10,000 historical orders with per-order encrypted phones, item snapshots, initial-payment records and committed inventory reservations. Planned timing is 20 seconds of mixed-read warm-up, 20 warm-up checkouts, 60 seconds of mixed reads with 20 logical clients, then 200 real API checkouts with 20 clients. Read p50/p95, throughput/statuses and checkout acceptance versus completion are recorded separately. Stock/payment/replay checks run outside measurement. Images/exports and MVC rendering are outside this benchmark's scope.
- Debug builds passed with zero warnings/errors; the PowerShell runner parsed successfully. All three restricted test SQL logins passed trusted encrypted TCP, own-schema DML, denied DDL/admin and denied cross-service access. All four test apps returned live/ready 200.
- First run seeded successfully and reached correctness checks, then failed at the SQL Server metadata query because `SERVERPROPERTY` returns `sql_variant`. Corrected with explicit conversion. Also corrected the benchmark's product-filter query names to `brand`/`category`, added a fixture-selection assertion, failure-evidence handling and preservation of previous evidence files. The corrected build passed. **The failed first run has no saved timing result and is not a performance pass.** Its cleanup completed and its apps stopped.
- The corrected second run seeded all 1,000 products/10,000 historical orders in **11.5 seconds**, outside timing, and entered read warm-up. It was deliberately stopped at the owner's pause request before timed measurement finished. Its runner then stopped all four test apps. Its nonzero exit is an intentional interruption, not evidence of a missed performance target. No `result.json` exists yet.
- **Synthetic fixtures from the interrupted second run remain only in the isolated test databases**, because terminating the driver bypassed its C# cleanup. Do not reset databases or touch normal data. On resume, the existing runner starts test apps and the harness calls `CleanupAsync()` before creating new fixtures; that routine settles unfinished M3 work before deletion. If cleanup cannot settle an order, retain it for diagnosis as designed.
- Hardware metadata is ignored under `.local/benchmark-evidence/environment.json`: Windows 11 Pro build 26100, i7-7820HQ (4 cores/8 logical processors), approximately 15.88 GiB usable physical RAM, SDK 10.0.403, Samsung 1 TB drive; Docker process count 0 and no running WSL distributions. SQL version/runtime/resource observations and valid request timings still need the completed run.
- Final native pause verification: **zero owned CZone app/benchmark processes**, no normal/test process state files, zero Docker Desktop/backend processes, no running WSL distributions; **MSSQLSERVER left Running**. No production behavior, migration, dependency, SQL-server configuration, legacy reference file, secret, commit or public deployment changed in this slice. Legacy hash verification and final diff review should accompany the completed slice.

Resume with `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-ReferenceBenchmark.ps1 -NoBuild` from the repository root (current corrected Debug build already exists). Review the harness and complete the run; fix any genuine issues, record actual NFR-02/03 results including misses in a checked-in benchmark report, verify fixture cleanup/preservation/shutdown, then update this checklist. Do not mark M3 complete based on seeding or the interrupted warm-up.

## V1.2-M3 sustained-alert slice — 1 November 2026

Added `scripts/Test-SustainedAlerts.ps1`, integration mode `--sustained-alerts` and a disposable, dynamically bound loopback HTTP host using the shared CZone instrumentation. No production fault route, database access or business data mutation was introduced. The host has its own unique test-profile service name. Temporary Grafana copies retain the source >5% 5xx / >2-second p95 expressions, >=20 completed requests per rolling minute and unchanged two-minute pending period; only test selection/identifiers change. Permanent development rules remain unmodified.

| Verification actually run | Result |
| --- | --- |
| Debug solution build, script parse, whitespace | Final build passed with zero warnings/errors; PowerShell parsing and `git diff --check` passed. An initial progress-log method-group compile error was corrected before the live run. |
| `scripts/Test-SustainedAlerts.ps1 -NoBuild` | First full live run passed after the compile fix. Existing pinned Collector/Prometheus config checks and all operations health endpoints passed. No SQL connectivity claim is needed for this standalone probe. |
| Real traffic / unchanged wait | Eight clients established healthy 200 traffic, then actual HTTP 500 responses delayed by 2.5 seconds. Both genuine service-labelled rules reached Firing 147.69 seconds after starting the fault phase, exceeding the configured 120-second pending period. |
| Firing metric evidence | Prometheus rolling-minute increase estimate 161.47 completed requests (minimum 20), 5xx fraction 1.00, histogram p95 estimate 4.85 seconds. Client-observed mean 500 response time was 2508.03 ms; the histogram estimate is not that client timing. |
| Delivery and resolution | Both Firing notifications reached the local Mailpit sink. Switching to fast actual 409 responses resolved both rules and delivered both Resolved notifications. Recovery rolling-minute estimate 951.32 requests, all in 4xx, 5xx fraction 0 and histogram p95 estimate 0.00475 seconds. Expected conflicts did not enter the 5xx numerator. |
| HTTP counts at proof snapshot | 184 healthy 200, 400 slow 500 and 1110 fast 409 responses. These are controlled rule-pipeline samples, not the NFR reference load. |
| Cleanup/preservation | Probe stopped, both owned temporary rules and folder deleted successfully; all five CZone containers stopped with volumes/private password/mail preserved. Source permanent rules matched Git; all 203 legacy hashes unchanged. Final native check: zero CZone app/probe processes, no normal/test app state files, zero Docker Desktop/backend processes, no running WSL distributions and MSSQLSERVER Running. No business app set or database was started/reset/modified. |

Safe metrics/state/mail-ID evidence is ignored under `.local/operations-evidence/sustained-alert-result.json`. The Grafana credential is used only in memory; no mail body, reset link or credential is exported. The run uses the actual instrumentation, Collector, Prometheus, Grafana evaluation and SMTP path with controlled HTTP faults. It does not measure a business endpoint's real slow/error behavior or replace AT-24. Earlier actual API/database availability-alert evidence and the exported recovery-link proof remain carried forward.

**Next / why M3 remains unchecked:** run the warmed 1,000-product/10,000-order/20-client benchmark. Record hardware, actual p50/p95, throughput/failures and separate checkout acceptance/completion timing against NFR-02/03; report unmet targets rather than relabeling these probe numbers as performance results. M4/M5 recovery/Visual Studio/archive/CI/OOAD work is unchanged. No commit was made; prior uncommitted work was preserved.

## V1.2-M3 recovery-trace slice — 1 November 2026

Added `scripts/Test-RecoveryTracing.ps1` / integration mode `--recovery-tracing` and `RecoveryTraceChecks`. This is focused acceptance coverage: production tracing/business code was already emitting the persisted-context link and was not changed in this slice. The harness reuses the existing isolated fault barrier, ownership-checked restart and cleanup helpers. It does not read the Grafana password, generate reset mail or change permanent alert rules.

| Verification actually run | Result |
| --- | --- |
| Debug solution build / script parse / diff whitespace | Passed; zero build warnings/errors, PowerShell parse passed and `git diff --check` clean. |
| Docker / operations stack | Installed Engine 29.9.2 and Compose 5.6.1 responded. Collector/Prometheus configuration checks and all four tool health endpoints passed using existing pinned images/volumes. |
| Trusted SQL connectivity/isolation | Identity, Inventory and Orders test logins passed trusted encrypted TCP, own-schema DML, denied DDL/admin and denied cross-service databases before the test. |
| `scripts/Test-RecoveryTracing.ps1 -NoBuild` | Passed on the first full run. Accepted a traced authenticated checkout; Pending was held at the test-only reserve barrier. The actual persisted acceptance context matched the incoming trace. |
| Actual Orders restart/exported link | Waited for the exact acceptance span in Jaeger, restarted the owned Orders test process, recovered confirmation and read the confirmation audit's trace ID. A separate 21-span background trace linked the exact persisted acceptance trace/span and preserved Orders-to-Inventory HTTP ancestry plus both owned SQL paths. |
| Persistence invariants/privacy | Stock 3 to 2, reserved 0, Paid 1.00 and exactly one payment row. Both trace bodies excluded checked customer/phone/token/password/client-secret values and prohibited SQL statement/query/parameter fields. Checked trace bodies and safe summary are ignored under `.local/operations-evidence/recovery-*.json`. |
| Preservation and cleanup | Synthetic fixtures cleaned up, durable work settled, audit retained and all 203 legacy hashes unchanged. Harness stopped all four owned test apps and all five CZone containers with volumes/password preserved. Final native check found zero CZone app processes, zero Docker Desktop/backend processes, no running WSL distributions and MSSQLSERVER Running. SQL Server was not reconfigured. |

Coverage limit: acceptance export is awaited before terminating Orders so its in-memory span buffer is not intentionally lost. This proves durable origin context and actual exported recovery linkage; it does not promise lossless telemetry for a process killed before export. This slice used direct authenticated Orders acceptance; the earlier actual MVC-to-Orders-to-Inventory checkout/log proof remains carried forward separately. No broad UI/business rerun, sustained error/latency alert result or reference-load benchmark is claimed.

**Resume next in M3:** sustained 5xx >5% and p95 >2 seconds for two minutes with adequate samples, actual alert delivery/resolution, then the warmed 1,000-product/10,000-order/20-client benchmark. Record hardware, p50/p95, throughput/failures, read target p95 <=1 second and separate checkout acceptance/completion timing against NFR-02/03. M3 remains unchecked until those exit checks have evidence. Full recovery, Visual Studio and exact friend archives remain M4/M5. No commit was made; earlier uncommitted M2 changes were preserved.

## V1.2-M2 completion — 1 November 2026

The main M2 checkbox stayed open after the inventory slice because checkout, payment, reports/accounts and the broader keyboard/error/contrast review were still pending. Those review cases now pass; the checkbox is checked on evidence, not merely because work moved forward. The current findings/register is [usability-review-v1.2.md](usability-review-v1.2.md).

Changes in this completion slice:

- Cart Add/Remove now moves focus to the next useful control and announces changes. Validation identifies the actual quantity/discount/payment/unavailable-line problem. Searches cancel superseded requests and reject older responses; outages retain cart/results.
- Missing/empty checkout and payment references are rejected rather than silently replaced with model-generated keys. Error pages disable unsafe retries and direct users to history/cash entries. Valid uncertain-response retries retain the original amount/cart/reference.
- Server errors focus the validation summary and mark invalid inputs. Payments show the current due and a normal-entry maximum; uncertain retries keep the original readonly amount/reference. Cancellation guidance uses ordinary Pending/confirmation language. The API still enforces authoritative financial/stock rules.
- Stock reports use named brand/category selectors, with existing API/export contracts unchanged. Report/payment header actions wrap on small screens. Account recovery feedback stays generic and directs staff to email/administrator help.
- The review measured secondary text at 4.37:1 on the page background. Shared secondary/link/outline colors were darkened and the sampled rendered main-content text checks passed across the reviewed viewports.

| Verification actually run | Result |
| --- | --- |
| Debug solution build | Final build passed, zero warnings/errors. No package or database migration was added. |
| `scripts/Test-Usability.ps1 -NoBuild` | Final complete run passed. It first verified trusted encrypted SQL/service isolation, reused the real payment/history/report correctness fixtures, then ran the browser review. No Docker was needed. |
| Checkout/cart | Real delayed search responses could not overwrite newer results; search outage retained cart/results. Add/Remove focus and live announcements, specific discount/payment feedback, missing-key rejection and retained cart/customer/total/reference passed. Actual Orders outage produced the same-request retry page; pending polling outage/recovery and Pending cancellation passed. |
| Live reserved/compound availability | An actual checkout reserved the fixture's only unit: on hand 1, reserved 1, available 0. Reserved-stock UI passed at three widths. Temporarily inactive product/brand plus the reservation displayed all three causes; original fixture states were restored before worker recovery. |
| History/payment/receipt | Actual masked receipt/print and role checks passed; browser/native balance limit and server overpayment rejection retained amount/key and focused errors. Missing payment key was rejected. An actual Orders outage preserved the original payment; retry after recovery recorded the intended 12.50 cash effect and displayed 87.50 remaining, without an extra payment. Existing concurrent duplicate/overpayment/ledger tests passed. |
| Reports/accounts | Named stock selectors, filtered empty state/export context, retained invalid dates/error focus, actual masked MVC CSV, Inventory outage/recovery and role restrictions passed. Existing Karachi sales/cash semantics, ownership, protected CSV and real 5001-row rejection passed. Failed sign-in/staff validation preserved useful input, cleared secrets and focused errors; recovery remained generic. |
| Browser scope | 57 actual screen/state/viewport captures in `.local/usability-browser`: 18 baseline, 9 checkout/reserved, 9 history/detail/receipt, 9 report/audit and 12 account/staff. Reviewed at 390/768/1366 as appropriate; confirmed page additionally checked at 390/1366. Keyboard/skip/mobile navigation, local assets, no page overflow and sampled main-text contrast passed. Selected screenshots reviewed visually. |
| Prior inventory/catalog regression | Final `scripts/Test-CatalogForms.ps1 -NoBuild` passed the prior MVC inventory journey, 12 product and 22 catalog layout cases, role/antiforgery/version/audit cases, eight create/delete plus eight reassignment/delete SQL races and deterministic wrapped-SQL retry regression with the shared styles/focus changes. |
| Release frontend publish/assets | `scripts/Test-PublishAssets.ps1` passed; required local CSS/JS/fonts/licenses matched source in the Release publish. No public deployment, full operations benchmark or Visual Studio run was claimed. |
| Preservation/cleanup/shutdown | All 203 legacy hashes unchanged. Dedicated test fixtures were cleaned up, audit retained and temporarily stopped services restored. Final native check: zero CZone app processes, no normal/test process state files, zero Docker Desktop/backend processes, no running WSL distributions; MSSQLSERVER Running. |

Intermediate failures were preserved honestly: the first run exposed the real 4.37:1 contrast defect. Later test assertions needed to wait for complete error-page loading and account for the newly intentional error-summary focus. The new cancellation scenario also needed its own sign-in after the previous scenario signed out. These test-setup issues were corrected; the final complete usability run and inventory regression both passed. No intermediate partial run is presented as a full pass.

Accessibility scope is explicit in the review: rendered main-content text is sampled against resolved solid backgrounds (up to 200 matching elements/page), with keyboard, focus, labels and live-region wiring checked. This is not a manual screen-reader audit, every-hover/image contrast proof or WCAG certification. Preserve that distinction for final handover. No agent commit was made; the preceding owner checkpoint remains `b4759c7`, and these changes include the earlier uncommitted inventory slice.

**Next: V1.2-M3.** Resume remaining sustained 5xx/latency alert proof, exported background-recovery links and reference-data/load measurements. Existing tracing/outage-alert evidence remains valid within its recorded scope. Visual Studio/fresh setup/full key recovery and exact friend archives remain M4/M5.

## V1.2-M2 inventory usability slice — 1 November 2026

Product list/detail/create/edit/stock/image journeys now carry a validated inventory return URL, preserving search, brand, category, status, sort/direction and page. Cancel/reload, validation errors and successful redirects keep that context. Only local inventory-list destinations up to 2048 characters are accepted; other destinations fall back to `/Products`. Rejected attempted model-state values are cleared so Razor does not echo an unsafe navigation field.

Unavailable products now explain inactive product/brand/category and stock causes; editors can review the inactive lookup. Edit pages explain the effect of choosing an inactive lookup. Inventory returns two additive lookup-status fields used by these messages; the owning API still decides `CanOrder` and enforces Cashier visibility. No database migration or package was added. Mobile brand/category tables put status below the name and allocate more room to long names while keeping actions visible.

Browser verification also uncovered a pre-existing **All products** bug: empty `active` input was replaced by the optional parameter's true default. MVC and the Inventory API now explicitly preserve the empty query value as all products. Omitting it retains the active-only default. A real inactive fixture was verified in both MVC/API All products; editor/role guards remain unchanged.

| Verification actually run | Result |
| --- | --- |
| Debug solution build | Passed, zero warnings/errors. |
| Final `scripts/Test-CatalogForms.ps1 -NoBuild` | Complete focused suite passed after the corrections below. All three service logins first verified trusted encrypted SQL and database isolation. |
| Real MVC product return context | Passed create/edit/detail, validation errors, save, image upload and stock adjustments/retries; unsafe external/protocol-relative/backslash/unrelated-local/traversal-shaped destinations rejected. Actual return links retained all filter values. |
| Availability and status | Real inactive product/brand/category fixtures showed the correct reasons and recovery links; zero-stock product showed Out of stock. Actual inactive product appeared under MVC/API All products. Cashier exclusion checks remained green. The fully reserved message is implemented but its dedicated live UI case is still pending. |
| Headless Edge product workflow | Twelve new list/detail/edit/stock page-and-viewport cases passed at 390/768/1366. Followed real View/Edit/Cancel/Adjust/Back links, restored the filter form, checked availability/lookup guidance, keyboard/mobile navigation, local assets and no page overflow. |
| Existing catalog browser/race regression | Twenty-two catalog layout cases passed using long synthetic lookup names, including a computed mobile name-cell width/status check. Prior lifecycle/antiforgery/version/role/audit checks, eight create/delete and eight reassignment/delete SQL races, and nested SQL retry-error regression passed. |
| Release frontend publish/assets | `scripts/Test-PublishAssets.ps1` passed; required local CSS/JS/fonts/licenses were published and matched source hashes. This is not a full Release business suite or IDE run. |
| Preservation/cleanup | All 203 legacy reference hashes unchanged; synthetic SQL/image fixtures removed and audit retained. Native verification found zero CZone app processes, no normal/test process state files, zero Docker Desktop/backend processes, no running WSL distributions, and MSSQLSERVER Running. |

Intermediate failures: first the unsafe-URL check caught Razor preferring original attempted input over the sanitized model field; removing that navigation field's model-state value fixed the rendered form. The browser then found the All-products value becoming True. Safe query-field diagnostics isolated that default-binding problem; explicit empty-status handling in both controllers fixed it. Earlier attempts stopped their test apps and are not reported as full passes. The final complete suite and asset publish passed. Selected screenshots were reviewed under ignored `.local/inventory-usability-browser` and `.local/catalog-delete-browser`.

**Next:** continue V1.2-M2 using [usability-review-v1.2.md](usability-review-v1.2.md): checkout/cart/pending/error/cancel, payment/history, reports/accounts and broader accessibility/error-state review. The fully reserved stock UI case and compound blockers remain recorded follow-ups. Full M2, operations/recovery, Visual Studio and archive handover are not complete. No agent commit was created; the owner's previous checkpoint is `b4759c7`.

## V1.2-M1 completion — 1 November 2026

Added explicit **Deactivate/Reactivate** confirmations for brands/categories, case-insensitive bounded name search, All/Active/Inactive filters, matching/total counts and filtered empty states. Catalog edit/save, status/delete, cancel/reload and return links carry the selected filters. A removed edit selection now produces an explanation. Blocked deletion links directly to Deactivate and to products using the entry, including inactive products.

Status changes reuse Inventory's existing version-checked PUT and audit transaction. The server supplies the current name and the user's reviewed version; a status POST cannot rename from a submitted Name field or overwrite a concurrent edit. Missing target status is rejected. No new migration, package, service or selector API contract was introduced. [inventory-workflow.md](inventory-workflow.md) records the reviewed legacy-to-web task matrix, intentional changes and remaining UX findings.

The expanded SQL races found a real error-handler defect: EF can wrap deadlock error 1205 inside InvalidOperationException and DbUpdateException. The shared API filter previously inspected only one inner level, so that conflict became 500. It now traverses the exception chain and preserves the intended safe **409 RETRY_REQUIRED** response. No automatic retry or in-memory lock was added.

| Verification actually run | Result |
| --- | --- |
| Debug solution build, `dotnet build CZone.sln --no-restore` | Final build passed with zero warnings/errors; all apps compile the updated shared filter. |
| `scripts/Test-CatalogForms.ps1 -NoBuild` | Final complete run passed; three separate service logins first verified trusted encrypted SQL connectivity and own-database restrictions. |
| Actual InventoryManager MVC daily workflow | Passed lookup/product creation, lookup rename and required/duplicate names, search/status/empty/invalid filter cases, explicit deactivate/reactivate, GET safety, antiforgery and missing/stale version/target checks; hidden name tampering did not rename. |
| Actual MVC product/stock workflow | Passed image upload and clean PNG read, product/brand/category search, metadata edits, idempotent stock receipt (2 + 5 = 7 after duplicate submit), invalid subtraction rejection, product deactivate/reactivate and lookup-driven availability. Cashier could not select products under inactive lookups. Unused inactive lookup deletion retained return filters. |
| SQL deletion/concurrency regression | Passed prior unused/in-use/roles/versions/repeat/audit cases, eight product-create/delete and eight product-reassignment/delete rounds on real isolated SQL. No dangling references; retained/deleted data and success audits agreed. This is scoped contention evidence, not proof of every schedule. |
| Deterministic SQL-wrapper regression | A real SQL 51001 retry error, wrapped in the same two EF-style exception layers as the observed deadlock, returned safe 409 RETRY_REQUIRED ProblemDetails through the shared filter. |
| Headless Edge | Passed 22 catalog layout cases: filtered list, Delete and Deactivate at 390/768/1366 for both lookup types, plus each inactive list/Reactivate page at desktop. Also checked actual lifecycle form submissions, retained filters, keyboard Cancel/skip/mobile navigation, named controls, no page overflow/local assets and Cashier denial of both confirmations. Three existing sign-in layouts also ran. Selected screenshots reviewed under ignored `.local/catalog-delete-browser`. |
| Preservation/cleanup | All 203 legacy reference hashes unchanged. Synthetic test catalog/product/stock rows and their uploaded image files cleaned up; audit retained. The final harness stopped all four test apps; no normal app set was started. |
| Final shutdown | Native verification found zero workspace app processes and no normal/test process state files; MSSQLSERVER remained Running. WSL reported no running distributions. Docker still had Windows background processes despite its stopped engine; its installed `DockerCli.exe -Shutdown` command closed them, and the final count was zero. Containers/volumes were not deleted. |

Two intermediate full-suite attempts failed honestly: the browser initially expected a query-string-only Status path rather than the ID path generated by MVC; the test now follows the observed link/form URL. The next attempt passed the browser/daily workflow but exposed the wrapped SQL deadlock above. After fixing that handler and adding deterministic coverage, the final complete suite passed. The earlier partial passes are not reported as full passes. No Release publish, broad checkout/payment/operations rerun or Visual Studio execution is claimed for this slice.

**Next:** V1.2-M2 starts from recorded findings: retain inventory product filters across detail/edit, improve availability/lookup guidance and mobile long-name rows, then review checkout/payment/report/account journeys. Current mobile tables avoid page overflow, but long synthetic lookup names wrap heavily; broader responsiveness/accessibility/contrast review remains M2. Remaining old milestone 5 operational evidence, Visual Studio verification, recovery and friend archives remain V1.2-M3–M5. No commit was made by the agent; the owner's prior checkpoint is `9d66f61`.

## V1.2-M1 first slice — 1 November 2026

Brands and Categories now offer **Delete** with a separate named confirmation, Cancel and Reload. Admin/InventoryManager may delete only currently unreferenced entries. Any active or inactive product reference blocks deletion with `409 ENTRY_IN_USE` and guidance to edit/clear Active instead. Cashier remains forbidden. Missing/malformed strong If-Match returns 400, a stale version 412 and an absent/already-deleted entry 404. MVC uses an antiforgery-protected POST, retains the submitted version on conflict and returns duplicate deletions to the refreshed list.

The existing restrictive SQL foreign keys and EF rowversion deletion predicate protect concurrency. Delete and its success audit commit in one Inventory transaction; a failure rolls both back. Audit events remain after deletion. No migration, dependency, product cascade or cross-service database query was added. API/OpenAPI and rationale: [decision 0006](decisions/0006-catalog-deletion.md).

| Verification actually run | Result |
| --- | --- |
| Debug solution build, `dotnet build CZone.sln --no-restore` | Passed; zero warnings/errors. |
| `scripts/Test-CatalogForms.ps1 -NoBuild` | Final complete run passed with actual MVC authentication/antiforgery, prior brand/category/product create/edit checks, empty/missing create versions, stale/missing edit versions and required-name validation. |
| New deletion API/MVC/SQL checks | Passed for both lookup types: named confirmation/GET safety/cancel, unused active/inactive entries, missing/malformed/stale delete versions, Admin/InventoryManager success, Cashier API denial, active/inactive product references, repeat submission and retained success audit consistency. Rejected attempts created no success audit. |
| Concurrent product creation versus lookup deletion | Eight rounds passed on real isolated SQL, four per lookup type. Outcomes preserved valid references and deletion/audit consistency; no dangling product. This is scoped race evidence, not an exhaustive scheduler proof or reassignment-race test. |
| Headless Edge | Twelve catalog list/confirmation page-and-viewport combinations passed at 390/768/1366 px; local assets, no horizontal page overflow, named controls, skip/mobile navigation focus, keyboard Cancel and Cashier confirmation denial. Three existing sign-in viewport checks also ran. Selected desktop/mobile screenshots reviewed visually; files are ignored under `.local/catalog-delete-browser`. |
| Database connectivity/isolation | All three test service logins passed trusted encrypted TCP, own-schema DML, denied DDL/admin and denied other-service database access before the suite. |
| Cleanup | Synthetic catalog/product fixtures removed from dedicated test databases; audit retained. The final harness stopped all four owned test apps. Final native read-only verification found zero workspace app processes, all five CZone containers exited and MSSQLSERVER Running. No normal/test process state files remain. |

An intermediate browser assertion failed because it selected the navigation's first `h2`, not the confirmation heading. It was scoped to `main h2`; the subsequent complete suite passed. The earlier API/MVC/SQL-only pass was retained as scoped evidence, not misreported as a browser pass. No broad checkout/payment/operations suite, Release publish or Visual Studio run was repeated for this slice.

**Resume next:** finish the inventory workflow matrix, explicit Deactivate/Reactivate actions and active/inactive filtering, actual MVC lifecycle/daily stock journey and reassignment-versus-delete race coverage. V1.2-M1 remains open. Remaining old milestone 5 proof stays scheduled under V1.2-M3–M5. No Git commit was created and the legacy reference project was not edited.

## Resume checkpoint — 1 November 2026

**Post-demo catalog fix:** brand/category creation rejected the empty hidden Version field. The same model issue also affected product creation. Both MVC version properties are now nullable; Inventory's required If-Match/rowversion checks on updates are preserved. Real MVC sign-in/antiforgery/create/edit/stale/missing-token and required-name checks passed using isolated SQL fixtures. See the post-demo result below.

**Milestone 5 operational tracing/metrics and availability/database alert proof now pass.** The final live suite verified an actual MVC → Orders → Inventory trace with SQL spans, privacy-checked correlated logs, real Grafana queries, both outage alert cycles and reset SMTP delivery. The broader milestone is still open. Milestones 1/2, 3 and 4 are committed in `018911f`, `5d80e53` and `476d721`; milestone 5 changes remain uncommitted. Current handoff: [resume-milestone5.md](resume-milestone5.md). See [demo-operations.md](demo-operations.md) for the demonstration.

First slice implemented: opt-in localhost OTLP export at five-second metric intervals; asynchronous owned-readiness publishing; bounded HTTP latency/status, reservation/outcome and unresolved-work metrics; pinned Compose configuration, provisioned Grafana dashboard/rules, local mail/alert sink, start/stop scripts, VS Code tasks and a scoped Windows CI workflow. Debug/Release instrumentation checks, corrected full checkout regression, locked restore, publish and real opt-in startup/restart checks passed. Full operational acceptance remains pending; exact results and failures are recorded below. Current handoff: [resume-milestone5.md](resume-milestone5.md).

Post-reboot native checks confirmed Docker Desktop 4.97.0, Engine 29.9.2, Compose 5.6.1 and WSL 3.0.3.0. The five images are now pinned by verified repository digests. Tool endpoints and Collector/Prometheus configuration passed. All test dependencies were recovered, temporary Grafana rules/folder removed, SQL isolation reverified, native apps stopped and this Compose project's five containers stopped with their volumes preserved. No SQL server/certificate/firewall reconfiguration or development business mutation occurred. Earlier missing-Docker/boundary statements below are historical.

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

- [x] Re-read the baseline and inspect prerequisites; add the first instrumentation/configuration slice (runtime acceptance remains below).
- [x] Instrumentation-only local-host check: real HTTP spans, redaction, bounded request labels, failure/recovery readiness and backlog collection. This does not complete AT-20/21.
- [x] Corrected full checkout regression; opt-in startup/readiness/restart smoke; Debug/Release builds, locked restore and published assets.
- [x] Prepare Windows CI build/instrumentation/publish workflow with explicit integration skips; hosted execution remains unverified.
- [x] Validate/run `infra/compose.yaml`, Collector, provisioned dashboard/rules and SMTP transports on the installed Docker.
- [x] Digest-pinned Compose profiles: Jaeger, Prometheus, Grafana, mail sink and local alert receiver.
- [x] Actual MVC → Orders → Inventory → database trace; runtime/domain metrics with bounded labels. Exported background-recovery link assertions remain pending.
- [x] Availability and owned-database alerts: real Firing, local SMTP delivery, dependency recovery and Resolved delivery.
- [ ] Versioned dashboards and alerts: unavailable/DB readiness 30s, 5xx and latency 2m; prove firing, delivery and resolution.
- [ ] Real load measurements, accepted/completed latency, outage recovery, backup/key restore, clean setup and CI.
- [ ] AT-20–27, API examples, screenshots, demo instructions and explicit failed/skipped results.
- [ ] OOAD use cases, class responsibilities, editable diagrams/exports and requirement traceability; AT-28.

### Milestone 5 live operations result — 1 November 2026

The corrected complete `--operations-live` suite passed against native Windows apps, real isolated SQL databases and the running Docker stack. The versioned runner is `scripts/Test-LiveOperations.ps1`; it initializes test databases, starts the instrumented app set and stops its apps in `finally`. Ignored `.local/Run-LiveOperations.ps1` reran the same suite against already initialized databases during corrections. Operations containers were subsequently stopped separately.

| Check actually run | Observed result |
| --- | --- |
| Post-reboot tools and infrastructure | Docker Server/Compose/WSL verified; all five images pulled and actual digests pinned. Compose, Collector and Prometheus configuration validated. Jaeger v3 services, Grafana health, Prometheus readiness and Mailpit info returned 200. |
| Actual authenticated MVC checkout trace | One synthetic warm-up precedes the traced form submission. The final recorded trace has **33 spans**, actual Web → Orders → Inventory HTTP parent links, SQL spans in both owning APIs and **4 correlated log events**. The trace/log scan rejected fixture customer/phone values, actual test passwords/tokens/machine secret, SQL text/parameters and URL queries. Checked raw trace remains only in ignored `.local/operations-evidence/checkout-trace.json`. This is a scoped privacy check, not a universal information-flow proof. |
| Live metrics and dashboard | All four readiness series reached 1. Confirmed checkout counter observed; forty real product reads at concurrency eight changed request counts. All **13 actual queries for 12 panels** executed through Grafana without query errors; rate/p95/process/managed-memory panels returned data. The dashboard defaults to development and exposes an explicit test selector; permanent rules remain development-only. This is not the reference-load benchmark or a visual accessibility audit of Grafana. |
| API outage alert | Stopped only the recorded Inventory test API. A temporary copy of the real provisioned availability rule reached Firing for Inventory and its SMTP message arrived at Mailpit. Owned restart restored telemetry; Resolved state and a separate resolved email were verified. |
| Database outage alert | Verified the exact `CZoneInventoryTestDb` name and Inventory ownership marker, then temporarily took only that test database offline. API liveness remained 200, readiness returned 503, the copied database rule fired and mail arrived. `finally` brought the database online; resolution and mail were verified. The shared SQL service and development databases were not stopped. |
| Identity SMTP | Created a unique synthetic test cashier, requested recovery, observed the existing generic **202 Accepted** acknowledgement with no reset link, and found exactly one addressed reset message in Mailpit. User fixture cleanup passed. Token expiry/reuse are covered by the earlier account suite; they were not rerun over SMTP here. |
| Recovery and cleanup | Temporary test-profile alert copies and their folder were removed; only four permanent rules remained. Synthetic SQL fixtures were cleaned. All three restricted SQL connections again passed strict TLS/isolation after recovery. Native app state files were removed and all five owned containers stopped; volumes and local password preserved. |
| Build/static preservation | Debug/Release builds and updated instrumentation checks passed without compiler warnings/errors. MVC host readiness now has a real registered host check so its publisher runs; the automatic-publisher regression passed. All 203 legacy hashes matched. No migration/package/signing/phone-key change, private-secret commit or public deployment. |
| Final locked restore / publish | Native fresh-metadata locked restore and publish/static-asset verification passed without warnings. The preceding sandboxed publish included all assets but emitted NU1900 for inaccessible vulnerability metadata; audit was not disabled. |

The ignored final summary `.local/operations-evidence/last-result.json` records trace ID, span/log/query counts and the four firing/resolved message IDs, with no mail body or credential. A snapshot during synthetic traffic measured roughly 406 MiB across the five containers; this is one resource observation, not peak/benchmark evidence.

Corrections retained: Grafana 13.3 rejected a five-second minimum evaluation interval; ten seconds fixed startup while metric collection/refresh stay five seconds. The Collector's deprecated exporter alias became `otlp_grpc`. Jaeger's older internal route returned 404; the harness uses documented v3 JSON. Optional empty span attributes/Grafana alert arrays caused reader failures; they are handled explicitly. Live log reading initially conflicted with Windows file sharing, fixed with read/write sharing. A cold checkout sometimes advanced through background recovery instead of the initial trace; acceptance now warms one real fixture and verifies an actual initial HTTP chain. Live proof exposed MVC readiness stuck at -1 because no check was registered; the added host check matches its existing readiness meaning and is regression-tested. Grafana's rule state is `firing` while its instance state is `Alerting`; the reader now checks both correctly. The SMTP assertion initially expected 200 although the existing API contract is 202; corrected to match the controller and prior account tests. Failed runs were not counted as passes; controlled dependencies/rules were restored/removed in their cleanup paths. The final complete run passed all selected checks.

Remaining: force and prove the sustained 5xx/latency rules, exported background recovery links, reference-dataset p50/p95/acceptance-versus-completion measurements, complete backup/all-key/fresh-Windows recovery, clean setup/hosted CI evidence, remaining API/screenshots/handover and editable OOAD models. Full milestone 2/3/4 business suites were not rerun in this post-reboot slice; their earlier results remain scoped historical evidence.

### Milestone 5 first-slice verification — 31 October 2026

| Check actually run | Result |
| --- | --- |
| Debug and final Release solution builds | Passed, zero warnings/errors; no package, migration or database-server setting change. |
| Local HTTP instrumentation command | Passed in Debug and Release: actual ASP.NET spans, SQL text/parameter/query redaction, status-group histograms, 409 distinct from 500, health-probe exclusion, exception-handler re-execution counted once, readiness failure/recovery, heartbeat and backlog collection. Custom in-process exporters test instrumentation, not OTLP network delivery. |
| Existing test SQL verification | All three service connections passed trusted encrypted TCP, own-schema DML, no DDL/db_owner/sysadmin and denial of other service databases. |
| Corrected full milestone 3 regression | Passed rules/crypto, reservation/RBAC/multi-line/terminal races, authoritative totals/ownership, actual Inventory outage, duplicate/restart replay, cancellation, disposable backup/key restore and browser checkout. Final 100-order/concurrency-50 run: exactly 10 Confirmed/90 stock Failed, OnHand=0/Reserved=0 in 4.3 seconds including reconciliation. Restart points recovered in 7.0/7.9/7.9 seconds. Correctness observations, not the reference-dataset benchmark. |
| Browser regression | 18 baseline page/viewport cases plus retry, pending at 390/768/1366 and confirmed at 390/1366 passed; actual MVC cart/antiforgery submit, masked phone, polling and paid/due checked. Existing test fixtures were cleaned; owned app processes stopped by the runner. No visual redesign occurred. |
| Opt-in telemetry startup/restart | Passed with existing test databases: all four apps ready=200 after export intervals; recorded mode preserved and owned Inventory restart ready=200. No successful export or SMTP delivery is inferred. Temporary ignored helper `.local/Verify-M5Mode.ps1` then stopped its app set. |
| Locked restore and publish | Final native `--locked-mode --force --no-http-cache` restore passed without warnings. Publish/static-asset verification passed, including JS/fonts/licenses. |
| Preservation/static checks | All 203 legacy SHA-256 hashes unchanged. PowerShell scripts/VS Code tasks/infrastructure JSON parse; JSON saved without UTF-8 BOM for Go-based readers. Git diff whitespace check passed. No private key, mail or password file added to versioned source. |
| Docker/Compose/dashboard/SMTP/alerts | Not run. Startup validation stopped correctly at the initial missing-Docker check. The owner now reports installing WSL/Docker and will reboot; post-reboot readiness is unverified. Image pulls, Collector/Jaeger/Grafana schema compatibility, PromQL behavior and firing/delivery/resolution are still pending. |
| CI / broader suites | Workflow prepared, not run on GitHub. Full milestone 2 and milestone 4 suites were not rerun in this slice. SMTP reset delivery, reference-load benchmark, full disaster recovery, clean-machine setup and OOAD acceptance remain pending. |

Failures retained: the first checkout run passed SQL/restarts but a browser crash-test barrier left a worker waiting; cleanup retained unresolved synthetic fixtures and the run failed. Deleting its marker does not resume an already waiting worker. Browser cleanup now invokes the owned restart/clear helper in `finally`. A second run passed SQL/restarts but its five-second outage ended before browser submission; the test now uses a test-only owned `-StopOnly` operation and restarts after inspecting the retry page, also in `finally`. The corrected third full run passed and cleaned those fixtures. Production checkout state rules were not changed by these harness fixes. An initial local dashboard-generation command found its output directory missing; created that directory and regenerated. A sandboxed restore emitted NU1900 when it could not fetch vulnerability metadata; native fresh-metadata retry passed without disabling audit.

All recorded normal/test app sets are stopped at handoff; SQL is left running. No commit/push, public deployment, Windows feature installation, firewall opening, certificate replacement or development business mutation was performed. Resume with Docker verification and operational acceptance using the current handoff, not the older milestone 4 pause.

## Post-demo catalog creation fix — 1 November 2026

Final state: Debug and Release builds passed with zero warnings/errors. The normal development app set was restarted successfully with its original WithObservability mode; all four live/ready probes returned 200. Dedicated test apps are stopped. Monitoring tools were not stopped or reconfigured by this fix. This supersedes the earlier stopped-app checkpoint.

The owner reported "The Version field is required" when creating a brand/category. MVC implicitly validated the non-nullable Version strings even though a new record has no database rowversion. Changed only ProductForm.Version and LookupForm.Version to nullable strings; global validation and API concurrency checks are unchanged. [ASP.NET validation documentation](https://learn.microsoft.com/en-us/aspnet/core/mvc/models/validation?view=aspnetcore-10.0) describes the implicit non-nullable requirement.

`scripts/Test-CatalogForms.ps1 -NoBuild` passed real MVC sign-in and antiforgery-protected POSTs: brand/category/product creation with empty or omitted Version, successful versioned edits, stale and missing edit-token rejection, required lookup-name validation, and persisted API results. Fixture cleanup targets only a unique generated prefix in CZoneInventoryTestDb. Test apps were stopped by the runner. All three test SQL connections passed strict TLS/isolation first. Debug build passed without warnings/errors. No migration, API schema, legacy file, normal business record or credential was changed.

Earlier catalog mutation checks used the APIs and browser layout review; they did not catch this actual MVC create-form binding path. The new executable `--catalog-forms` regression closes that gap. The owner's recorded development app set was stopped for rebuilding; restart uses its original WithObservability mode. A Web restart invalidates the old in-memory login session; sign in again.

## Open information (unchanged)

No missing answer blocks the next implementation milestone. Deadline, task allocation, P&DC cover roster and detailed OOAD rubric remain unspecified. The original database is confirmed missing; fresh synthetic data is the chosen baseline. Do not infer historical data or unspecified academic details. No public deployment is authorized.
