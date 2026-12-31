# CZone Web version 1.2 — improvement and release plan

> Historical plan, no longer updated. Remaining work is tracked in [progress.md](../progress.md).

Updated **9 November 2026**. The owner reports the refreshed UI archive working. The proposal-scoped OOAD package is complete: seven draw.io model types, 20 views, detailed use cases, database/OOP explanation, interface/test evidence and viva notes. Open [the report](../ooad/report.html), [OOAD checklist](../ooad/README.md) and [validation](../ooad/validation.md). Remaining recovery/precise IDE and future hosting work retains its separate scope; full release acceptance is not inferred.

The original SRS/context files already have document version 1.2. **This document's version 1.2 refers to the web application's release plan.** Read the original context, original SRS and this addendum together. The targeted additions below supplement the baseline; all other requirements remain. Historical milestones/results stay in progress.md.

## What success means

The migration should make everyday stock and sales work easier and more dependable. An MVC website alone does not guarantee that. Evaluate complete user journeys, clear actions and feedback, correct shared-data behavior, reproducible setup and useful operational evidence. Keep MVC/Bootstrap and the three owned APIs; improve the working system incrementally.

Owner priority: **inventory and catalog workflow first**, then wider usability and remaining operational/release work. No deadline or personal task allocation is invented. P&DC remains primary and OOAD (120751) models the same implemented system.

Later direction, clarified 1 November 2026: **first finish the source archive and prove friends can set up/run/debug/stop it in Visual Studio; then plan a hosted public application beyond localhost.** The owner has a student email which may help establish eligibility for education benefits. Add deployment as deferred M6 and UI redesign/polish as optional M7, activated only when the owner requests it. Current M4/M5 work remains the priority.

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

Implemented API contract: `DELETE /api/v1/brands/{id}` and `/categories/{id}`, 204 success, 400 missing/malformed version, 403 wrong role, 404 absent entry, 409 `ENTRY_IN_USE` and 412 `VERSION_CONFLICT`. See [decision 0006](../decisions/0006-catalog-deletion.md) and [progress.md](progress-log.md) for actual verification. V1.2-M1 now includes the complete MVC inventory journey and both creation/deletion and reassignment/deletion SQL race checks. Wrapped SQL deadlocks are reported as 409 `RETRY_REQUIRED`, preserving the existing retry contract.

Product deletion is not automatically added by this request. Existing product deactivation/history protection remains. Confirmed-order deletion/editing and refunds remain outside baseline; exposing unsafe legacy operations would be a regression.

### V12-UX — assess the complete inventory workflow

- [x] Create a small legacy-to-web workflow matrix: preserved, deliberately changed, missing or defective. Use reviewed source, not assumptions about the missing legacy database.
- [x] Walk through Admin/InventoryManager creating a brand, category and product, uploading an image, finding/filtering stock, editing, adjusting stock, deactivating/reactivating and deleting an unreferenced lookup.
- [x] Make the next action and the reason for a blocked action visible for catalog lifecycle/deletion. Ordinary actions use named controls, confirmation and recovery links.
- [x] Review catalog names, duplicate validation, field errors, confirmation feedback, cancel/reload, retained input, filtered empty states and double-submit effects using real MVC/API/SQL checks.
- [x] Add bounded catalog name/status filtering and retained catalog action return context. Preserve product-selector API contracts; existing product pagination remains. Lookup pagination is unnecessary for the current small lookup lists.
- [x] Reuse existing Bootstrap components/styles and review populated catalog pages at 390/768/1366 with keyboard/focus checks and selected screenshot inspection.

Scope/evidence: [inventory-workflow.md](../inventory-workflow.md), [usability-review-v1.2.md](../usability-review-v1.2.md) and progress.md. V1.2-M2 now includes inventory context/availability, checkout/cart/pending/cancel, payment/report/account feedback and keyboard/error-focus/contrast review. Evidence and accessibility limits are recorded; these scoped checks do not certify complete application accessibility.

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

Local discovery on 1 November: vswhere identifies **Visual Studio Community 2026, 18.11.12324.101**, with the ASP.NET workload. Its **MSBuild 18.11.1.51303** passed locked restore and Debug solution build. Windows UI automation could not connect to its native pipe; the owner subsequently reported selecting the profile, four-service launch, sign-in and eventual Confirmed status after continuing a checkout cancellation pause. Deliberate MVC/API breakpoint hits, Ctrl+F5, explicit health checks and shutdown remain unverified. See [visual-studio.md](../visual-studio.md). Filter actual Visual Studio products when detecting it: SSMS is also listed by vswhere and must not be mistaken for the application IDE.

### V12-SHARE — a project archive friends can actually run

Default handover target is a friend's Windows 11 x64 computer. The current signing/data-protection/phone-key setup uses Windows DPAPI; copying this laptop's private files is not a portable setup. A fresh friend installation generates its own keys, credentials and synthetic databases. Moving existing encrypted business data is a separate secure backup/key-recovery procedure.

The recipient journey is: **extract the archive → install/verify prerequisites → run documented local setup → open CZone.sln in Visual Studio → select the shared four-project startup profile → build/run/debug in the IDE → stop all four IDE-launched apps**. Initial certificate/database/seed/monitoring preparation may use the documented PowerShell helpers; routine application launch must be verified inside Visual Studio. A successful CLI-only run does not satisfy friend handover acceptance.

Required release artifact: **CZone-Web-v1.2-source.rar**, plus a ZIP equivalent for convenience. This is a source/developer package, not a promise of a prerequisite-free executable or an offline installer.

Owner clarification, 1 November: **the friend archive must contain only necessary Visual Studio project/setup/runtime files, required licenses and clear instructions—nothing else.** It is a minimal recipient package, not the development repository. Follow [archive-scope.md](../archive-scope.md) for the allowlist, smaller solution/tool manifest and self-contained recipient guide. Keep tests, course/development material, VS Code/CI files and optional monitoring infrastructure in the repository or a separately requested deliverable.

- [x] Package the reviewed Visual Studio dependency closure: 168 necessary source/setup/asset/license files, six-project solution (excluding tests and KeyRecovery), four-app launch profile, EF-only tool manifest and a self-contained recipient guide. Development solution/manifest preserved; optional infrastructure and unrelated documentation excluded.
- [x] Exclude `.git`, `.local`, bin/obj, `.vs`, build outputs, real databases/backups, mail, credentials, private certificates, phone/session keys and machine-specific IDE files. Exact RAR/ZIP extracted file sets/hashes and forbidden-entry checks passed. Legacy reference remains preserved and excluded.
- [x] Build the extracted package without prepacked runtime/local state: locked restore, Debug/Release and installed Visual Studio MSBuild builds passed. No Docker/Git is required by the recipient workflow; its first initialization/repeat startup still need the friend's evidence below.
- [x] Provide a guided bootstrap/doctor entry point and configuration/SQL preflight: `Setup-CZone.ps1` inspects by default and uses explicit `-Initialize` for existing provisioning/migrations/seeding. Refuses missing/mismatched private state beside existing SQL; no implicit software/system configuration, reset or app startup. Running-app health checks remain a separate guide step; fresh-machine end-to-end acceptance is still open.
- [x] State the supported SQL prerequisite without requiring source edits: tested native default SQL Server 2025 at 127.0.0.1:1433 with localhost certificate validation. Named instances/alternate ports remain unsupported by these helpers.
- [x] Supply a Visual Studio-first START-HERE guide covering prerequisites, guarded setup, shared launch profile, debugger/stop guidance and private account retrieval, with CLI/VS Code alternatives and separate monitoring instructions. Marked setup preview until genuine fresh-recipient/archive acceptance passes.
- [ ] Check extraction to a different directory (including a path with spaces), first run under another Windows user/machine, repeat startup without lost data/changed passwords, and setup without this owner's user-secrets/certificate store/files.
- [ ] Test archive contents and hash the final artifacts. Extract the exact deliverable on the clean recipient environment and verify Visual Studio restore/build/run/debug/stop, not just this working tree or CLI startup. Record IDE/workload/SDK/test-machine versions and failures; a same-machine re-extraction is only a preliminary check.

WinRAR/rar.exe **7.23** was found during packaging after the earlier missing-writer planning check. It created a real RAR; .NET created the ZIP equivalent. Both passed extraction/hash/integrity checks. Use the current artifacts recorded in [archive-scope.md](../archive-scope.md); do not rename ZIP to RAR or re-compress a working folder with generated/private state. Recipient extraction does not require a RAR writer. [7-Zip format support](https://www.7-zip.org/), [WinRAR features](https://www.win-rar.com/features.html?L=0).

## Revised milestones

V1.2-M1, M2 and M3 are complete within their recorded scopes; M4–M5 remain. Work in runnable slices and update progress/evidence after each slice. No release tag or package version is changed until the release gate passes.

| ID | Focus and deliverable | Exit check |
| --- | --- | --- |
| **V1.2-M1 — complete** | Inventory/catalog completeness: workflow matrix, safe brand/category Delete, clear lifecycle actions and MVC regression coverage. | Passed scoped MVC/API/SQL daily stock journey, permissions/versions/references/audit, 16 creation/reassignment races and 22 catalog browser layouts. See progress.md. |
| **V1.2-M2 — complete** | Inventory context/mobile rows; checkout/cart/pending/cancel; payment/report/account feedback; measured contrast and keyboard/error-focus review. | Final usability suite passed 57 browser screen/state/viewport cases and payment/report SQL checks; inventory/catalog regression passed separately. Exact scope/limits are recorded in progress.md and usability-review-v1.2.md. |
| **V1.2-M3 — complete** | Exported recovery link, sustained error/latency Firing/delivery/Resolved proof and measured reference-data API benchmark verified. Existing dependency-outage/recovery evidence retained. | 1,000 generated products/10,000 historical orders/20 clients: slowest read p95 690.63ms; checkout acceptance/completion p95 496.77/496.94ms; both slower completions returned timely persisted 202. Exact profile, counts, tails, resources and limits in reference-benchmark.md. |
| **V1.2-M4 — in progress** | Same-user snapshot and V2-staged four-app runtime passed, including reset/restart, fresh MVC sign-in and checkout. Setup doctor/repeat preservation/shared VS profile prepared; owner reports launch/sign-in/breakpoints. Fresh-user setup/full recovery and remaining IDE/health/stop checks remain. | Full backup/key restoration, clean Windows setup, IDE multi-project run/debug/stop and existing VS Code/CLI path verified without copying this owner's private state. |
| **V1.2-M5 — in progress** | Minimal Visual Studio RAR/ZIP and self-contained guide prepared; local extracted content/build/doctor/four-app smoke passed. Friend's fresh IDE acceptance pending. API/CI/OOAD/course artifacts remain separate work. | Exact minimal archives restore/build/run/debug/stop in Visual Studio on a clean recipient environment; dependency closure, necessary-file/private-file checks and course evidence matrix complete; limitations listed honestly. |
| **V1.2-M6 — deferred until M5 passes** | Hosting/domain/student-benefit assessment, production configuration and deployment of the real MVC + three APIs + persistent databases. | Chosen environment/budget and go-live plan agreed; HTTPS public app, roles/checkout, persistence, recovery, monitoring and rollback verified. Source/friend IDE workflow remains usable. No host/domain selected yet. |
| **V1.2-M7 — activated 4 November** | Targeted UI redesign/polish: shared shell, Inventory/Overview first, then the remaining workflows. | Owner reviews the first slice; affected workflow/keyboard/contrast/viewport checks and published assets pass. Regenerate/reverify any release archive or hosted build containing the changes. |

Old milestones 1–4 map to carried-forward foundation/business work. Old milestone 5's remaining operational tasks map to V1.2-M3, setup/recovery to M4 and packaging/course handover to M5. This mapping does not mark any pending old acceptance test as passed.

## After successful friend handover

### M6 — hosted application beyond localhost

Activation depends on completing M4/M5 and successfully testing the **exact shared archive** in a friend's clean Visual Studio environment. This milestone records the future goal; provider selection, budget/domain choices and the concrete go-live plan come after that gate. No cloud resource, purchase, account application or public deployment is initiated by this planning update.

- [ ] Recheck current education eligibility and available hosting/domain benefits. The owner's student email may help verification, but approval and specific offers are not assumed. Record credit expiry, renewal charges, card requirements, regional restrictions and realistic ongoing cost before choosing a plan. Do not put an academic email, student ID proof or credentials into the repository.
- [ ] Compare suitable ASP.NET Core hosting and SQL persistence against the four-app architecture and monitoring needs. Select the provider/region and separately decide whether to use its supplied hostname or a custom domain, potentially `.dev`. A domain name supplies an address; the application still needs backend hosting.
- [ ] Keep source hosting and application hosting distinct. GitHub can hold source and CI; **GitHub Pages is static hosting and cannot execute this MVC application, APIs or SQL backend**. Pages can optionally host project documentation or a landing page. Deployment automation through GitHub may target the actual application host later.
- [ ] Resolve the Windows DPAPI dependency for the selected environment: either a compatible Windows deployment with planned key ownership/recovery, or a deliberately implemented/tested portable key-protection provider before targeting Linux/container hosting. Preserve existing encrypted data and required old keys. Local Windows user-secrets/HTTPS certificates are not the production configuration system.
- [ ] Prepare production secrets, database migrations/backups, persistent image/key storage, service URLs, domain/DNS/HTTPS, proxy/host settings, private API/database access and operational notification destinations. Public demo accounts/data and any external email delivery need their own concrete configuration choice.
- [ ] Verify roles, browser-session protections, end-to-end checkout/payment/idempotency, restart persistence, restore, traces/metrics/alerts and rollback on the chosen staging environment. Record actual capacity/cost limits rather than carrying local performance numbers over as hosted results.
- [ ] Publish the agreed build, verify the real public URL and document deployment/update/rollback plus maintenance costs. Repeat the deployment checks after material hosting changes. Preserve the independently working Visual Studio archive path.

Sources checked for planning: [GitHub Pages is static hosting](https://docs.github.com/en/pages/getting-started-with-github-pages/what-is-github-pages), [GitHub Education eligibility and academic-email verification](https://docs.github.com/en/education/about-github-education/github-education-for-students/apply-to-github-education-as-a-student). Specific benefits/provider pricing must be checked again when M6 starts; no free domain, hosting credit or indefinite free operation is promised now.

### M7 — UI redesign activated; initial cleanup retained

**4 November priority change:** the owner activated the broader redesign for the P&DC demonstration. Start with the shared navigation, Inventory and Overview, then review the actual result before extending it to the other workflows. [ui-redesign.md](../ui-redesign.md) tracks the slices and verification. Remaining M4 recovery/IDE details stay open; OOAD remains deferred. M6 hosting follows later.

On 4 November the owner first requested removal of the footer/sidebar course labels and default logo as an M7 slice. That limited cleanup is complete and included in the existing checked friend archives. The owner subsequently activated broader redesign, now tracked above. The numbering does not require M6 to happen first. OOAD documentation is deferred at the owner's request and has not been removed from the academic requirements.

- [x] Remove the lower-sidebar course/milestone placeholder note, default cube mark and template favicon; retain text CZone branding and ordinary business footer. Remove unused styles and adapt the existing icon-font browser selector. Desktop/mobile shared-shell and mobile-menu checks, fresh publish and updated exact archives passed.
- [x] First broader redesign slice: shared shell, Inventory and Overview implemented; 24 focused viewport cases and existing catalog/stock/form/lifecycle/SQL-race regression passed. Fresh Release publish/assets and legacy preservation verified. Review this running slice before extending the rest; existing archives remain the pre-redesign version.
- [x] Second slice, 6 November: catalog/product/stock/image and focused sign-in/recovery/account screens. Expanded 51-case browser run, existing real catalog/stock regression and 16 SQL races, fresh Release publish/assets and legacy preservation passed. The owner authorized continuation; explicit visual feedback remains welcome. Checkout/order/payment/report/staff/audit refinement remains next. See ui-redesign.md for scope and evidence.
- [x] Third slice, 6 November: checkout/history/details/payment/pending/retry/receipt, reports, staff and audit aligned. Expanded 66-case checks and full business/usability/browser checks passed; final receipt/business/report checks, fresh publish/assets and print-media geometry passed. See ui-redesign.md for limitations; owner feedback and updated archives remain open.

- [x] Review concrete screens and agree the first redesign slice: practical store workspace, shared navigation, Inventory and Overview. The owner authorized implementation after the proposed direction; review the running slice before applying it across the application.
- [x] Refine the agreed typography, color, spacing, navigation, forms, tables, dashboards and scoped empty/loading/error/success states across the three implemented slices. MVC/Bootstrap and business/security behavior are preserved. Owner visual feedback/final adjustments remain tracked in ui-redesign.md.
- [x] Verify affected inventory/catalog, checkout/payment/report and account/staff flows with the recorded real SQL/browser checks, keyboard/focus, sampled contrast, 390/768/1366 layouts and fresh published assets. New evidence is recorded; no full accessibility or physical-printer certification is claimed.
- [x] Regenerate and locally verify the redesigned source archives: 6 November revision `20261106-155921-5eef06e8`, 167 files/six projects, exact ZIP/RAR hashes/extraction, builds/VS MSBuild, packaged SQL inspection and real UI page/asset smoke. This contains uncommitted working-tree changes; older hosted CI is separate.
- [x] Collect owner feedback: on 9 November the owner reports the new archive working as intended/as the previous archive with the new UI and requests moving to OOAD. No further UI adjustment was requested.
- [ ] Record any remaining exact-recipient IDE/debug/stop acceptance details separately; regenerate/recheck only after delivered-file changes. Hosting follows the M6 plan.

## New acceptance cases and release gate

| ID | Acceptance addition | Baseline relationship |
| --- | --- | --- |
| V12-AT-01 | Authorized unused brand/category delete succeeds; in-use entries are preserved, including inactive-product references; audit is retained. | CAT-01 extension, CAT-08, AUD-01/03 |
| V12-AT-02 | Create-reference versus delete race cannot leave a dangling product; stale/missing version and Cashier deletion fail safely; cancel/duplicate submission does not produce unintended effects. | CAT-06, CON-02/03, SEC-05/09 |
| V12-AT-03 | Complete inventory lifecycle works through actual MVC forms, with keyboard and viewport checks and clear blocked-action feedback. | UI-01–10, AT-07/19; extends Test-CatalogForms |
| V12-AT-04 | Supported Visual Studio opens/builds/debugs/runs/stops the four apps; CLI/VS Code still work; no migration/reset/secret-copy side effect. | OPS-03/08, AT-27 extension |
| V12-AT-05 | Exact source RAR/ZIP extracts on a clean friend's Windows environment, provisions fresh local configuration/data, then opens/restores/builds/runs/debugs/stops in Visual Studio using the included shared startup profile. Restart preserves that friend's data/keys/passwords. CLI-only success is insufficient. | NFR-07, OPS-01–06, AT-01/26/27 |
| V12-AT-06 | Release archive manifest excludes private/local/legacy state, includes required assets/licenses and has verified checksums; CI and remaining original AT statuses are accurate. | SEC-07/11, OPS-04/05 |

The core version 1.2 handover is complete only when original baseline requirements, the required targeted additions and **M1–M5** exit checks have appropriate evidence. Current same-user recovery, prepared CI, installed IDE or working-tree startup alone do not satisfy that gate. **M6 is a later hosted-release gate; M7 is optional and does not block the core handover unless its changes are explicitly added to that release.** Hosting expenditure and external release actions wait for an agreed concrete deployment plan. Desktop Linux/macOS support, refunds and speculative new services remain outside the baseline.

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
- [x] V1.2-M4 setup preparation: doctor/guarded initialization and START-HERE preview; simulated missing/partial-state refusals, two existing-profile repeat setups and cold inspector build in a path with spaces passed. Actual fresh Windows setup remains unverified.
- [x] V1.2-M4 portable phone/signing-key preview: password-encrypted/authenticated format, old-key preservation, new-directory reprotection/staging and synthetic tamper/overwrite/compatibility checks.
- [x] V1.2-M4 portable V2 settings/rings: four encrypted user-secret snapshots and Identity/Web master-key portability with receiving-user DPAPI staging; actual framework canaries and unsafe-input checks passed. Genuine recovered-user/machine execution and active installation remain open.
- [x] V1.2-M4 same-user restored runtime: four apps against three disposable restored databases, V2-staged settings/phone/rings, order/image/MVC access, reset continuity/reuse, lost-session rejection/fresh sign-in and new checkout/stock verified. Original signing certificate store retained; full cross-user/key installation is not complete.
- [ ] Genuine cross-user/machine recovery of existing encrypted material; separate from a friend's fresh installation. Not yet exercised.
- [x] Create/check the minimal RAR/ZIP and recipient instructions locally, at the owner's request so a friend can perform fresh setup next. Keep M4/M5's full acceptance gates open.
- [ ] Receive the friend's exact-archive Visual Studio setup/run/debug/stop/repeat-start results; fix genuine failures and record the tested machine/tool versions. Do not mark the release complete on same-machine extraction/smoke evidence.
- [x] Owner reports earlier ZIP `20261101-184009-59c212d0` passed START-HERE fresh-PC setup, sign-in, Confirmed order, stopping all four services and restart with preserved credentials/data. Collect tool versions and remaining debug/no-debug details; the current archive differs only in generated solution metadata and UI cleanup, and retains a distinct recipient launch check.
- [x] V1.2-M5 API handover preparation: source-based route/role/DTO/concurrency/error reference, credential-prompted PowerShell read example and focused live-contract runner. Developer-only files remain outside the minimal friend package.
- [x] Run the API handover suite against all three live test APIs and actual PowerShell examples for Admin/Cashier/InventoryManager. Passed 4 November after the owner started SQL: 45 OpenAPI operations, selected policies/headers/reads/ETags/error traces/token-kind boundaries and all three example role scopes. Owned apps stopped. The earlier 3 November SQL-preflight failure remains historical, not a pass.
- [x] Record post-handover M6 deployment/student-benefit assessment and optional M7 UI polish. M6 remains deferred; the owner-authorized small M7 branding cleanup passed 4 November.
- [ ] After M5 passes, begin M6 provider/domain/budget selection and deployment preparation.
- [x] Limited M7 cleanup requested 4 November: remove course labels/default logo and regenerate/recheck the affected source archives.
- [x] Broader M7 UI redesign/polish activated and implemented in three slices; locally checked refreshed archives and owner working-UI feedback recorded. Separate release acceptance details remain open.
- [x] M5 local CI equivalent: locked restore, Release build, actual instrumentation checks, fresh publish/assets and public action-pin existence verified. See ci.md for scope.
- [x] Verify actual hosted GitHub Actions for implementation commit `c2dafee8aebec299155d7747804a005f1cf773eb`: run **41714863901**, attempt 1, windows-2025, all reported job steps successful. Read through existing non-interactive Git authentication; no agent push/dispatch. Earlier unauthenticated 404 did not describe the job result. See ci.md for scope/provenance.
- [x] OOAD models/traceability/course documentation — completed 9 November within the selected proposal scope. Seven editable draw.io files/20 views, 14 detailed use cases, database/OOP design, interface evidence, test traceability and report/viva notes reviewed. AT-28 model/source review complete; instructor approval/additional format is not claimed. Academic files remain outside the minimal app archive. See [the OOAD checklist](../ooad/README.md).

Benchmark completion (1 November 2026) supersedes the earlier pause: the corrected resumed run passed the measured NFR-02/03 targets; actual hardware/method/tails and limitations are recorded in [reference-benchmark.md](../reference-benchmark.md). The initial metadata failure and deliberate warm-up interruption are retained in progress.md. Guarded fixture cleanup and legacy preservation were verified. Apps/Docker/WSL are stopped and SQL remains running. Continue with M4 recovery/setup/Visual Studio verification; M5 archive/CI/OOAD gates remain open.

V1.2-M1 changes catalog deletion/lifecycle behavior; it does not create an archive or complete the release. Test apps are started only for scoped verification and stopped afterward. Keep the owner's normal apps and monitoring containers stopped at handoff; preserve data/volumes, leave SQL Server running and leave Docker Desktop/WSL stopped until needed for operational work. Exact results and stop verification are in progress.md.
