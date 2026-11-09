# Requirements to models and tests

This matrix connects the proposal's selected workflows to root SRS requirements, OOAD models, real implementation locations and existing automated checks. Business results below are inherited from the recorded repository evidence; the OOAD documentation session did not rerun the applications. The new modeling review is recorded separately in [validation.md](validation.md).

Diagram prefixes identify files in `diagrams/`: 01 use cases; 02 classes; 03 activities; 04 sequences; 05 states; 06 components; 07 deployment.

| Proposal goal / use case | SRS requirements | Models | Code responsibility | Existing test location and recorded scope |
| --- | --- | --- | --- | --- |
| Sign in/out UC-01 | IAM-01/02/03/07/08; SEC-01/04/05 | 01 common; 02d; 06a | AccountService, TokenIssuer, ServerTicketStore, MVC AccountController | Milestone2Checks.HealthAndTokens / Throttling; BrowserChecks. Recorded token/lockout/session/antiforgery checks passed within their scope. |
| Password UC-02 | IAM-05/06; SEC-07 | 01 common; 02d | AccountService, DevelopmentResetMail | Milestone2Checks.PasswordResets; LiveOperationsChecks and restored-runtime checks. Single-use/expiry/local mail evidence recorded; no external mail claim. |
| Browse/catalog UC-03/04/05 | CAT-01/02/03/06/07/08 | 01 inventory; 02b | CatalogService, ProductImages, InventoryDbContext | CatalogChecks, CatalogFormChecks, CatalogDeletionChecks. Real SQL/forms/images/version/lifecycle tests and 16 lookup races recorded. |
| Physical stock UC-06 | CAT-05; CON-03/04; AUD-01 | 01 inventory; 02b; 03b | CatalogService.AdjustAsync | CatalogChecks and ReservationChecks; recorded duplicate/racing changes preserve stock bounds. |
| Checkout UC-07 | ORD-01/02/03/04/06/07/08/13; CON-03/04/05/06 | 01 sales; 02a/02b/02c; 03a; 04a/04b; 05a/05b | CheckoutRules, CheckoutService, OrderWorkflow, ReservationService | CheckoutChecks.CheckoutRulesAsync / LoadAndReplayAsync; RecoveryChecks.RestartRecoveryAsync. Recorded snapshots, money, replay, shortages and restart recovery passed. |
| Cancel UC-08 | ORD-05/09; CON-04/05 | 01 sales; 04c; 05a/05b | CheckoutService.CancelAsync, OrderWorkflow, ReservationService | ReservationChecks, RecoveryChecks and BrowserChecks. Recorded cancellation/tombstone/terminal races; not exhaustive interleaving proof. |
| History/detail UC-09 | ORD-10; SEC-06; AUD-02 | 01 sales; 02c | CheckoutService, OrderHistoryService, PhoneCipher | OrderHistoryChecks, Milestone3Checks phone tests; recorded ownership, encrypted envelope, masking and detail retrieval. |
| Additional cash UC-10 | ORD-11; CON-04; NFR-01 | 01 sales; 02c; 04d; 05c | OrderHistoryService.PayAsync | OrderHistoryChecks.RunPart4Async; recorded concurrent duplicate/overpayment/restart and ledger aggregate checks. |
| Receipt UC-11 | ORD-12; UI-08 | 01 sales; 02c | OrderHistoryService.ReceiptAsync, Razor receipt | OrderHistoryChecks and BrowserChecks; masked DTO/UI and print-media layout recorded, not a physical printer test. |
| Reports/exports UC-12 | REP-01 through REP-05 | 01 inventory/sales; 06a | SalesReports, StockReportsController, ReportWindow, ReportCsv | ReportChecks.ReportChecksAsync / ExportLimitAsync; recorded Karachi boundaries, ownership, masking, CSV edge cases and >5000-row rejection. |
| Staff UC-13 | IAM-04; SEC-09 | 01 administration; 02d | AccountService, UserManager, StaffController | Milestone2Checks.AuthorizationAndAccounts / LastAdminRace; recorded role/last-Admin/concurrent protections. |
| Audit UC-14 | AUD-01/02/03 | 01 administration; 06a | Per-service AuditEvent and AuditControllerBase | ReportChecks / BrowserChecks; safe metadata and Admin-only access recorded. Ordinary audits are not tamper-proof. |
| Service ownership and setup | ARCH-01 through ARCH-07; OPS-01/03/08 | 06a; 07a | Four apps; own DbContexts/configuration | ApiReferenceChecks, SetupChecks, archive checks; four hosts/TLS/restricted DB evidence plus owner-reported fresh-PC run. Remaining precise IDE/cross-user recovery limits are retained. |
| Observability | OBS-01 through OBS-09 | 06b; 07a | Shared instrumentation; collector/Jaeger/Prometheus/Grafana | LiveOperationsChecks, RecoveryTraceChecks, SustainedAlertChecks; recorded local trace/metrics/Firing/delivery/Resolved evidence. |
| Usability | UI-01 through UI-10; NFR-05 | Use-case feedback paths; interface evidence | Razor views, Bootstrap, CSS, small JS | Recorded M7 66 focused page/viewport cases, full business/usability checks and final receipt/report reruns on 6 November. Not full accessibility certification. |

## Representative test-case catalogue

| ID | Setup and action | Expected result | Recorded result / limitation |
| --- | --- | --- | --- |
| TC-01 | Sign in with valid staff account, then invalid/unknown account | Authorized session only for valid credentials; generic failures | Scoped authentication suite passed previously. |
| TC-02 | Cashier attempts product mutation, staff access and another Cashier's order/payment/receipt/export | Forbidden or nonvisible resource; no mutation/disclosure | Scoped RBAC/ownership checks passed previously. |
| TC-03 | Submit a product edit with an old version | Conflict; no silent overwrite | Real catalog/API/form checks passed previously. |
| TC-04 | Race lookup deletion with product creation/reassignment | No orphan reference; only legal winner commits | Sixteen SQL races recorded passed. |
| TC-05 | Adjust stock below reserved quantity and race competing changes | Reject invalid change; maintain bounds | Recorded real-SQL checks passed. |
| TC-06 | Stock 10; 100 one-unit orders, concurrency 50 | 10 Confirmed, 90 stock failures, final OnHand/Reserved 0/0 | Exact outcome recorded in AT-10. This is correctness evidence, not a latency benchmark. |
| TC-07 | One unavailable line in a multi-line cart | No partial allocation/deduction | AT-11 recorded passed. |
| TC-08 | Retry equivalent checkout key/payload concurrently and after restart | One order, stock effect and initial payment | AT-12 recorded passed; changed payload conflicts. |
| TC-09 | Catalog price differs from expected checkout total | PRICE_CHANGED; no silent sale; durable release | AT-13 recorded passed. |
| TC-10 | Interrupt after reserve, after Confirming, after remote commit | Reconcile original intent with one final effect | Scoped AT-14 restart checks recorded passed within 30 seconds. |
| TC-11 | Cancel Pending, then delayed reserve; attempt cancellation after Confirming | Tombstone blocks allocation; late cancellation refused | Scoped AT-15 recorded passed. |
| TC-12 | Competing payments consume the same remaining balance; replay a successful payment | No overpayment; matching replay returns original | AT-16 scoped SQL/restart suite recorded passed. |
| TC-13 | Generate receipt for own Confirmed order and another user's order | Masked authorized receipt; ownership denial | Recorded receipt/browser checks passed; physical print untested. |
| TC-14 | Fixtures around Karachi midnight and CSV formula/quotes/newline/row-limit cases | Correct distinct sales/cash dates; safe bounded exports | AT-18 recorded passed within stated CSV limits. |
| TC-15 | Try to disable/demote last active Admin concurrently | At least one active Admin remains | Recorded account race check passed. |
| TC-16 | Reset using expired/used token; inspect password storage | No plaintext recovery; rejected invalid tokens | Scoped local recovery/hash checks recorded passed. |
| TC-17 | Review role mappings, multiplicities, state transitions and implementation collaborators in all diagrams | Models agree with source and include proposal deliverables | New OOAD review; see validation.md for exact checks and remaining instructor review. |

## Evidence sources and reproduction

Authoritative recorded status is in [rubric-evidence.md](../rubric-evidence.md), [progress.md](../progress.md), [ui-redesign.md](../ui-redesign.md), [operations.md](../operations.md) and [reference-benchmark.md](../reference-benchmark.md). Some older paragraphs are historical; the newest checkpoints supersede them.

The console integration runner is not executed merely by `dotnet test`. Repository scripts select its real scenarios. Inspect script headers and use isolated test databases before rerunning: `Test-Milestone2.ps1`, `Test-Milestone3.ps1`, `Test-Milestone4.ps1`, `Test-Usability.ps1`, `Test-UiRedesign.ps1` and `Test-ApiReference.ps1`. Do not run these concurrently against shared test fixtures or use normal business data as disposable fixtures. No new application test result is asserted by the diagram generation checks.

## OOAD coverage

OOA-01 is covered by actor/role analysis and UC-01 through UC-14. OOA-02 is covered by conceptual/design class views and the database/responsibility explanation. OOA-03 is covered by activities, sequences, state machines, components and local deployment. OOA-04 is covered by concrete OOP examples and this requirement/model/code/test mapping. The proposal is the selected scope; instructor-specific formatting/marking requirements have not been supplied and cannot be certified by this package.
