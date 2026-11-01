# CZone Web version 1.2 — improvement and release plan

Updated **1 November 2026**, following the owner's request to improve the migration, prioritize inventory/catalog, add sensible deletion, support Visual Studio and share the project with friends. This is the active forward plan. It reorganizes remaining work; it does not reset completed work or mean version 1.2 has been released.

The original SRS/context files already have document version 1.2. **This document's version 1.2 refers to the web application's release plan.** Read the original context, original SRS and this addendum together. The targeted additions below supplement the baseline; all other requirements remain. Historical milestones/results stay in progress.md.

## What success means

The migration should make everyday stock and sales work easier and more dependable. An MVC website alone does not guarantee that. Evaluate complete user journeys, clear actions and feedback, correct shared-data behavior, reproducible setup and useful operational evidence. Keep MVC/Bootstrap and the three owned APIs; improve the working system incrementally.

Owner priority: **inventory and catalog workflow first**, then wider usability and remaining operational/release work. No deadline or personal task allocation is invented. P&DC remains primary and OOAD (120751) models the same implemented system.

## Carry forward completed work

| Existing evidence | Treatment in the new plan |
| --- | --- |
| Milestones 1–4: foundation, secured catalog, durable checkout, histories/payments/receipts/reports/audits | Retain implementation and scoped verification. Regress affected behavior after changes. |
| Milestone 5: actual checkout trace/SQL/log privacy, live metrics/Grafana queries, API/database outage Firing/Resolved mail, reset SMTP | Retain the evidence. Finish the remaining operational assertions and benchmark. |
| MVC empty-Version creation bug fixed | Keep the real MVC create/edit regression; extend it to deletion and lifecycle actions. API-only tests do not establish that a user-facing form works. |
| Existing CLI/VS Code setup, migrations and synthetic seeds | Retain. Improve fresh-machine diagnostics and add a verified Visual Studio path. |
| Same-Windows-identity phone-data restore, CI configuration | Useful partial evidence; neither establishes full machine recovery or an actual hosted CI pass. |

## Added requirements and scope decisions

### V12-CAT — safe brand/category deletion

The original CAT-01 described create/edit/deactivate. Add **Delete** as a distinct operation for a brand/category that no product currently references. An inactive product still counts as a reference. This is a targeted extension of CAT-01, compatible with CAT-08 history preservation.

| Entry situation | Planned behavior |
| --- | --- |
| No product references the entry | Authorized Admin or InventoryManager can delete after an explicit confirmation naming the entry. |
| Any active or inactive product references it | Reject deletion, explain that products use it and offer Deactivate or navigation to those products. Never cascade-delete products. |
| Entry should be hidden from new business but retained | Explicit Deactivate action, plus a clear Reactivate action and active/inactive filter. These are different from Delete. |
| Another person edits/deletes/references the entry during confirmation | Server revalidates the current version and references; show a conflict/reload message. A dialog's earlier check is not authority. |

Implementation requirements for V12-CAT:

- [x] Add Inventory DELETE endpoints for brands/categories and antiforgery-protected MVC POST actions. GET must never delete. Enforce the existing catalog-editor API policy; Cashier remains forbidden.
- [x] Require the rowversion read by the user through a strong If-Match header. No global relaxation of version or form validation.
- [x] Persist delete and audit in the same owning database transaction. Retain audit/history records; no cascading removal of products, stock, reservations, order snapshots or payments.
- [x] Use existing restrictive foreign keys plus transactional concurrency checks to protect delete-versus-product-create/reassignment races. Return a safe in-use conflict instead of a SQL exception. No cross-service database join.
- [x] Distinguish unused/currently unreferenced from never used historically; do not invent brand/category history fields absent from the model. Any retained direct reference blocks deletion.
- [x] Handle repeated deletion safely: no second effect; an already-removed response prompts reload rather than deleting another record. No new generic workflow framework is required.
- [x] Test actual MVC creation, rename, deactivate/reactivate, unused deletion, in-use rejection, cancel-confirmation, stale/missing version and API permissions. Include concurrent reference creation versus deletion on real SQL.

Implemented API contract: `DELETE /api/v1/brands/{id}` and `/categories/{id}`, 204 success, 400 missing/malformed version, 403 wrong role, 404 absent entry, 409 `ENTRY_IN_USE` and 412 `VERSION_CONFLICT`. See [decision 0006](decisions/0006-catalog-deletion.md) and [progress.md](progress.md) for actual verification. V1.2-M1 now includes the complete MVC inventory journey and both creation/deletion and reassignment/deletion SQL race checks. Wrapped SQL deadlocks are reported as 409 `RETRY_REQUIRED`, preserving the existing retry contract.

Product deletion is not automatically added by this request. Existing product deactivation/history protection remains. Confirmed-order deletion/editing and refunds remain outside baseline; exposing unsafe legacy operations would be a regression.

### V12-UX — assess the complete inventory workflow

- [x] Create a small legacy-to-web workflow matrix: preserved, deliberately changed, missing or defective. Use reviewed source, not assumptions about the missing legacy database.
- [x] Walk through Admin/InventoryManager creating a brand, category and product, uploading an image, finding/filtering stock, editing, adjusting stock, deactivating/reactivating and deleting an unreferenced lookup.
- [x] Make the next action and the reason for a blocked action visible for catalog lifecycle/deletion. Ordinary actions use named controls, confirmation and recovery links.
- [x] Review catalog names, duplicate validation, field errors, confirmation feedback, cancel/reload, retained input, filtered empty states and double-submit effects using real MVC/API/SQL checks.
- [x] Add bounded catalog name/status filtering and retained catalog action return context. Preserve product-selector API contracts; existing product pagination remains. Lookup pagination is unnecessary for the current small lookup lists.
- [x] Reuse existing Bootstrap components/styles and review populated catalog pages at 390/768/1366 with keyboard/focus checks and selected screenshot inspection.

Scope/evidence: [inventory-workflow.md](inventory-workflow.md), [usability-review-v1.2.md](usability-review-v1.2.md) and progress.md. V1.2-M2 now includes inventory context/availability, checkout/cart/pending/cancel, payment/report/account feedback and keyboard/error-focus/contrast review. Evidence and accessibility limits are recorded; these scoped checks do not certify complete application accessibility.

Avoid adding features solely to make a checklist longer. Record concrete usability findings and finish them before moving to another module.

### V12-IDE — Visual Studio as the primary IDE handover path

The owner clarified that **both the owner and friends receiving the archive should run the project in Visual Studio IDE**. Visual Studio is therefore the primary IDE handover path. Existing VS Code/PowerShell workflows remain supported for development, setup and troubleshooting. The same `CZone.sln`, source, databases and APIs must work in both; the user does not need to switch editors during current implementation.

- [ ] Verify opening/restoring/building with compatible **Visual Studio 2026**, ASP.NET and web development workload, and the SDK selected by global.json (currently 10.0.403 with roll-forward disabled).
- [x] Provide a shareable multi-project launch profile for Web, Identity, Inventory and Orders. `CZone.slnLaunch` → `CZone local` contains four Start actions; setup/test executables are excluded. Ports/https profiles remain consistent and explicitly select development data. No secrets in the profile. Owner reported profile recognition, four-service launch and sign-in; deliberate breakpoint/no-debug/stop acceptance remains pending.
- [ ] Verify F5/debugger attachment, breakpoints across MVC/API calls, Start Without Debugging and stopping all IDE-launched apps. Document that IDE processes and script-owned processes have different owners; do not run both on the same ports.

Owner progress (1 November): shared-profile four-service launch, sign-in, eventual checkout confirmation and reaching the second MVC/API breakpoint are now reported. A health-probe cancellation after Continue was attributed to a long pause; source shows its separate three-second budget. Final page/readiness recovery, explicit health responses, Ctrl+F5 and stopping all services remain open, so the combined IDE acceptance checkbox stays unchecked.
- [ ] Keep migration/seeding/monitoring setup in the same documented scripts; starting an IDE must not silently migrate/reset data. Docker tools start separately unless a later explicit launch integration is verified.
- [ ] Document a tested IDE/version/workload/SDK matrix. Do not downgrade the framework to make an older IDE appear supported.

Microsoft documents net10.0 targeting support in Visual Studio 18.0+; SDK 10.0.4xx ships with the 18.9 band. Prefer a current compatible 2026 version and verify the exact pairing at release. Visual Studio 2022 is not the promised .NET 10 IDE target. The `.sln` format's version header is not proof of framework compatibility. [Microsoft SDK/IDE matrix](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs), [multi-project launch profiles](https://learn.microsoft.com/en-us/visualstudio/ide/how-to-set-multiple-startup-projects?view=visualstudio).

Local discovery on 1 November: vswhere identifies **Visual Studio Community 2026, 18.11.12324.101**, with the ASP.NET workload. Its **MSBuild 18.11.1.51303** passed locked restore and Debug solution build. Windows UI automation could not connect to its native pipe; the owner subsequently reported selecting the profile, four-service launch, sign-in and eventual Confirmed status after continuing a checkout cancellation pause. Deliberate MVC/API breakpoint hits, Ctrl+F5, explicit health checks and shutdown remain unverified. See [visual-studio.md](visual-studio.md). Filter actual Visual Studio products when detecting it: SSMS is also listed by vswhere and must not be mistaken for the application IDE.

### V12-SHARE — a project archive friends can actually run

Default handover target is a friend's Windows 11 x64 computer. The current signing/data-protection/phone-key setup uses Windows DPAPI; copying this laptop's private files is not a portable setup. A fresh friend installation generates its own keys, credentials and synthetic databases. Moving existing encrypted business data is a separate secure backup/key-recovery procedure.

The recipient journey is: **extract the archive → install/verify prerequisites → run documented local setup → open CZone.sln in Visual Studio → select the shared four-project startup profile → build/run/debug in the IDE → stop all four IDE-launched apps**. Initial certificate/database/seed/monitoring preparation may use the documented PowerShell helpers; routine application launch must be verified inside Visual Studio. A successful CLI-only run does not satisfy friend handover acceptance.

Required release artifact: **CZone-Web-v1.2-source.rar**, plus a ZIP equivalent for convenience. This is a source/developer package, not a promise of a prerequisite-free executable or an offline installer.

- [ ] Package from an explicit reviewed allowlist with source, solution, global.json, locks/local tool manifest, migrations, vendored frontend assets/licenses, scripts, infrastructure config and documentation.
- [ ] Exclude `.git`, `.local`, bin/obj, `.vs`, build outputs, real databases/backups, mail, credentials, private certificates, phone/session keys and machine-specific IDE files. The legacy extraction remains preserved here as reference and excluded from the public/friend package.
- [ ] Ensure runtime-created local state is not needed to build the package. Generate new local Grafana credentials when the recipient runs setup; preserve them across their ordinary restarts.
- [ ] Provide one guided bootstrap/doctor path: inspect versions/ports, verify SQL connectivity/TLS, initialize only intended databases/restricted logins, generate local keys, migrate/seed and health-check. Require elevation only for identified Windows/SQL setup actions; never silently install software or disable trust/firewalls.
- [ ] Accept a detected/configured local SQL instance without editing source. The existing default-instance helper is insufficient evidence for a friend using a named instance; either support it or state the tested default-instance prerequisite clearly.
- [ ] Supply a Visual Studio-first START-HERE guide covering workload/SDK selection, initial setup, opening CZone.sln, shared startup-profile selection, F5/Ctrl+F5, breakpoints, IDE shutdown and local demo-account retrieval. Include VS Code/CLI instructions as alternatives and distinguish ordinary app mode from the full Docker monitoring demonstration.
- [ ] Check extraction to a different directory (including a path with spaces), first run under another Windows user/machine, repeat startup without lost data/changed passwords, and setup without this owner's user-secrets/certificate store/files.
- [ ] Test archive contents and hash the final artifacts. Extract the exact deliverable on the clean recipient environment and verify Visual Studio restore/build/run/debug/stop, not just this working tree or CLI startup. Record IDE/workload/SDK/test-machine versions and failures; a same-machine re-extraction is only a preliminary check.

RAR creation requires an available RAR-capable writer, normally WinRAR/rar.exe. No such command was discovered on PATH or at the checked standard WinRAR path during planning. Use an approved installed tool when producing the requested RAR; do not rename a ZIP to `.rar` or claim 7-Zip creates RAR. 7-Zip documents RAR as extraction-only. A standard ZIP can be generated without requiring friends to own a RAR writer. Do not buy/install an archiver as part of a planning update. [7-Zip format support](https://www.7-zip.org/), [WinRAR features](https://www.win-rar.com/features.html?L=0).

## Revised milestones

V1.2-M1, M2 and M3 are complete within their recorded scopes; M4–M5 remain. Work in runnable slices and update progress/evidence after each slice. No release tag or package version is changed until the release gate passes.

| ID | Focus and deliverable | Exit check |
| --- | --- | --- |
| **V1.2-M1 — complete** | Inventory/catalog completeness: workflow matrix, safe brand/category Delete, clear lifecycle actions and MVC regression coverage. | Passed scoped MVC/API/SQL daily stock journey, permissions/versions/references/audit, 16 creation/reassignment races and 22 catalog browser layouts. See progress.md. |
| **V1.2-M2 — complete** | Inventory context/mobile rows; checkout/cart/pending/cancel; payment/report/account feedback; measured contrast and keyboard/error-focus review. | Final usability suite passed 57 browser screen/state/viewport cases and payment/report SQL checks; inventory/catalog regression passed separately. Exact scope/limits are recorded in progress.md and usability-review-v1.2.md. |
| **V1.2-M3 — complete** | Exported recovery link, sustained error/latency Firing/delivery/Resolved proof and measured reference-data API benchmark verified. Existing dependency-outage/recovery evidence retained. | 1,000 generated products/10,000 historical orders/20 clients: slowest read p95 690.63ms; checkout acceptance/completion p95 496.77/496.94ms; both slower completions returned timely persisted 202. Exact profile, counts, tails, resources and limits in reference-benchmark.md. |
| **V1.2-M4 — in progress** | Same-user three-database/key/image recovery passed; shared VS launch profile and installed MSBuild restore/build prepared/verified. Fresh setup, cross-Windows recovery and actual IDE execution remain. | Full backup/key restoration, clean Windows setup, IDE multi-project run/debug/stop and existing VS Code/CLI path verified without copying this owner's private state. |
| **V1.2-M5** | Release handover and course artifacts: source RAR/ZIP, Visual Studio-first start guide, API examples, accurate README/demo, executed CI, OOAD models/traceability. | Exact archives restore/build/run/debug/stop in Visual Studio on a clean recipient environment; secret/file-manifest checks and course evidence matrix are complete; limitations listed honestly. |

Old milestones 1–4 map to carried-forward foundation/business work. Old milestone 5's remaining operational tasks map to V1.2-M3, setup/recovery to M4 and packaging/course handover to M5. This mapping does not mark any pending old acceptance test as passed.

## New acceptance cases and release gate

| ID | Acceptance addition | Baseline relationship |
| --- | --- | --- |
| V12-AT-01 | Authorized unused brand/category delete succeeds; in-use entries are preserved, including inactive-product references; audit is retained. | CAT-01 extension, CAT-08, AUD-01/03 |
| V12-AT-02 | Create-reference versus delete race cannot leave a dangling product; stale/missing version and Cashier deletion fail safely; cancel/duplicate submission does not produce unintended effects. | CAT-06, CON-02/03, SEC-05/09 |
| V12-AT-03 | Complete inventory lifecycle works through actual MVC forms, with keyboard and viewport checks and clear blocked-action feedback. | UI-01–10, AT-07/19; extends Test-CatalogForms |
| V12-AT-04 | Supported Visual Studio opens/builds/debugs/runs/stops the four apps; CLI/VS Code still work; no migration/reset/secret-copy side effect. | OPS-03/08, AT-27 extension |
| V12-AT-05 | Exact source RAR/ZIP extracts on a clean friend's Windows environment, provisions fresh local configuration/data, then opens/restores/builds/runs/debugs/stops in Visual Studio using the included shared startup profile. Restart preserves that friend's data/keys/passwords. CLI-only success is insufficient. | NFR-07, OPS-01–06, AT-01/26/27 |
| V12-AT-06 | Release archive manifest excludes private/local/legacy state, includes required assets/licenses and has verified checksums; CI and remaining original AT statuses are accurate. | SEC-07/11, OPS-04/05 |

Version 1.2 is complete only when original baseline requirements, these targeted additions and all five milestone exit checks have appropriate evidence. Current same-user recovery, prepared CI, installed IDE or working-tree startup alone do not satisfy the release gate. Public deployment, paid infrastructure, a Linux/macOS port, refunds and speculative new services are not included.

## Current planning checkpoint

- [x] Record the owner's inventory-first priority and revised milestones.
- [x] Define deletion/history/concurrency behavior and portability/IDE requirements.
- [x] Map completed and remaining work without resetting historical evidence.
- [x] Implement the first V1.2-M1 slice: safe brand/category Delete, confirmation UI, version/permission/reference/audit checks and focused regression.
- [x] Finish V1.2-M1: workflow matrix, explicit lifecycle actions/filtering, complete stock journey and reassignment-race coverage.
- [x] V1.2-M2 inventory first slice: retain product navigation/filter context, fix All products, explain availability and improve mobile catalog names/status.
- [x] Complete V1.2-M2 checkout/payment/report/account workflows and the recorded keyboard/error/contrast review in usability-review-v1.2.md.
- [x] V1.2-M3 first slice: verify an actual restarted Orders recovery trace in Jaeger, its exact persisted acceptance-span link, downstream SQL/HTTP chain and one stock/payment effect.
- [x] V1.2-M3: prove sustained 5xx and p95 alert Firing/delivered/Resolved cycles with adequate actual HTTP samples and unchanged two-minute pending periods; expected 409 recovery stays outside 5xx.
- [x] V1.2-M3: benchmark warmed services with 1,000 synthetic products, 10,000 orders and 20 clients; report actual p50/p95, throughput/errors and checkout acceptance versus completion latency against NFR-02/03.
- [x] V1.2-M4 recovery first slice: quiescent three-TestDb backups/restores plus protected configuration, signing/phone/protection keys and image, under the same Windows identity. See recovery.md for remaining disaster-recovery limits.
- [x] V1.2-M4 IDE preparation: shared launch profile, explicit development profiles, installed Visual Studio MSBuild locked restore/build and manual acceptance guide.
- [ ] Verify IDE execution, clean-recipient setup and create the release archives.

Benchmark completion (1 November 2026) supersedes the earlier pause: the corrected resumed run passed the measured NFR-02/03 targets; actual hardware/method/tails and limitations are recorded in [reference-benchmark.md](reference-benchmark.md). The initial metadata failure and deliberate warm-up interruption are retained in progress.md. Guarded fixture cleanup and legacy preservation were verified. Apps/Docker/WSL are stopped and SQL remains running. Continue with M4 recovery/setup/Visual Studio verification; M5 archive/CI/OOAD gates remain open.

V1.2-M1 changes catalog deletion/lifecycle behavior; it does not create an archive or complete the release. Test apps are started only for scoped verification and stopped afterward. Keep the owner's normal apps and monitoring containers stopped at handoff; preserve data/volumes, leave SQL Server running and leave Docker Desktop/WSL stopped until needed for operational work. Exact results and stop verification are in progress.md.
