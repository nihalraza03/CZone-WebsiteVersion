# Milestone 4 hand-off — complete

Current update: milestone 4 was committed by the owner as `476d721`. The owner has now authorized milestone 5; its work and current prerequisite status are in [progress.md](progress.md) and [operations.md](operations.md). The earlier uncommitted/boundary statements in this handoff are historical.

Owner resumed part 2 and milestone 4 is now complete. The corrected full SQL/browser suite passed: payments/ownership/receipts, separate sales/cash date semantics, Karachi grouping, current due, stock filters, masked/formula-protected CSV and actual 5001-row rejection, plus all three Admin audit services. Browser tests cover 36 page/viewport combinations and require populated audit rows. Debug/Release/publish and normal authorized sales/stock/audit smoke passed. Source remains uncommitted on `5d80e53`; no new migration/package/key is required. All owned apps are stopped; SQL remains running. The first-half pause below is historical and revoked by the resume.

## Current implementation and reproduction

Reports default to the last seven Karachi dates, maximum 366 days from 1900 onward. Sales use ConfirmedAtUtc, cash uses OccurredAtUtc; due is the current balance of the selected sales. Cashier ownership also applies to cash and CSV; Admin has store-wide/filterable access, InventoryManager has stock only. Exports read at most 5001 rows and reject above 5000. Masking never calls phone decryption. Formula-like cells are protected for spreadsheet viewing, with quotes/newlines escaped; no universal spreadsheet/re-save safety is claimed. Decision 0004 records these choices.

New files include ReportContracts, shared API ReportSupport, SalesReports/service/controller, StockReportsController, owned AuditController wrappers, MVC report/audit controllers/models/views, report navigation and ReportChecks. Dashboard metrics/recent orders now come from APIs. The audit view uses EventAction to avoid MVC route-action binding; paging maps it to the API action filter. CSV byte downloads retain server-side bearer tokens.

```powershell
dotnet build CZone.sln --no-restore
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone4.ps1 -NoBuild
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-PublishAssets.ps1
```

Run test scripts sequentially after stopping development apps. `Test-Milestone4Part1.ps1` remains a labelled subset; full milestone 2/3 suites were not rerun in this milestone. The temporary `.local/Run-M4Full.ps1` uses already initialized test databases. Test limit fixtures intentionally contain copied invalid-AAD export-only envelopes and are never decrypted; guarded cleanup removes all M3-prefixed synthetic rows, including the 5001-row cases. Never target development data with these helpers.

Corrected failures: generic minimal routing triggered analyzer AD0001, fixed with native MVC controllers; another-owner fixture was polled with the wrong token and correctly returned 404; stock CSV expectation incorrectly retained whitespace trimmed by catalog normalization; visual review found route action Index binding into the audit action filter. The strengthened final run passed. Physical printer execution, spreadsheet execution and full WCAG certification are not claimed.

Next milestone 5: operational containers, full exported checkout traces and privacy checks, dashboards/metrics, fired/delivered/resolved alerts, real reference-load measurements, SQL outage recovery, full key/backup disaster recovery, clean setup/CI and OOAD models/evidence. Stop at this boundary until the owner asks to continue.

## Historical first-half checkpoint

The owner authorized only the first half of milestone 4, then a pause until the token limit resets. Do not start the second half until the owner explicitly resumes. Baseline commit is `5d80e53` (milestone 3); current changes are uncommitted.

Part 1 scope: owner-constrained order history with number/processing/payment/date/creator filters and bounded pagination; authorized detail with full phone, immutable item snapshots and latest 100 cash entries; masked confirmed-sale receipt with print CSS; append-only idempotent additional cash payments, atomic balance checks and audit insertion. Cashier identity is shown as its stable staff GUID, avoiding invented names or cross-database joins. Receipts retain captured commercial terms and show paid/balance at the time opened. All order API responses are no-store.

Payments reuse the existing schema; no new migration or key is required. A transaction-owned SQL application lock serializes payments for one order. It checks ownership before replay, compares stored amount/recorder/kind for a reused order/payment key, and commits ledger row, PaidAmount and audit together. Replaying a settled payment remains valid after restart/full settlement; a changed payload conflicts. The UI preserves amount/key after an uncertain response, even if order details cannot be loaded. History filters use CreatedAtUtc converted at inclusive Karachi date boundaries; sales-report date rules remain part 2.

Part 1 is complete and work is paused. Debug/Release builds and publish/assets checks passed without warnings/errors. SQL checks passed for twelve same-key cash requests, distinct-key overpayment contention, restart replay, positive rounded amount validation, ledger/balance consistency, receipt/list masking, other-cashier 404, Admin access, InventoryManager denial and Karachi midnight. The first browser run hit an Edge startup-file sharing race; a bounded retry fixed it. The rerun passed SQL and 27 browser page/viewport cases, print CSS, receipt masking and actual MVC cash payment. Physical printer output and full prior milestone suites are not claimed tested/rerun. Test app sets were stopped; SQL remains running.

Important files: `OrderHistoryService.cs`, Orders API controller/DTO additions; MVC `OrdersController.cs`, `OrderForms.cs`, Orders views, shared `_OrderLines`, `orders.js`; `OrderHistoryChecks.cs`, updated BrowserChecks and `scripts/Test-Milestone4Part1.ps1`.

To verify after stopping development apps:

```powershell
dotnet build CZone.sln --no-restore
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone4Part1.ps1 -NoBuild
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-PublishAssets.ps1
```

The versioned runner initializes isolated test configuration/databases and owns startup/shutdown. A temporary `.local/Run-M4Part1.ps1` reruns only the same suite against already initialized test databases. Fixture cleanup is restricted to named TestDb databases and M3-prefixed synthetic fixtures; never use development data for this harness. No real credentials or keys are in source. Full milestone 2/3 suites are historical baselines unless explicitly rerun here.

The earlier part 2 plan listed reports, CSV, audits and dashboard work; it is now completed as described above. Monitoring/alerts, full disaster recovery and OOAD remain milestone 5.
