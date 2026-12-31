# Local operations demonstration

This demonstrates separately running Windows applications and Linux monitoring containers on one laptop. It does not claim multiple physical hosts or public deployment. See progress.md for completed acceptance evidence and remaining milestone 5 work.

## Start the demonstration

For short setup steps, see [Turn on Docker monitoring](monitoring-setup.md). During the demo, open **System health** as Admin first: it shows service status, speed, errors, alert conditions and recent checkout traces on one page.

UI walkthrough after the 6 November redesign: open **Inventory**, then **New order**. Find and add a product, enter synthetic customer details and set **Cash received · PKR** (zero or a partial amount leaves a balance due). Confirm once and let the status page follow the same order. In **Order history**, open its details, record any additional cash, then open **Receipt**; the receipt masks the mobile number and has a print action. **Reports → Sales & cash / Stock** uses real permitted figures. The full local workflow checks passed; print-media layout was reviewed, but a physical printer/paginated PDF was not tested.

Open Docker Desktop, then use the repository's Windows PowerShell terminal:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-Observability.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -WithObservability
```

The first command validates configuration and waits for real tool endpoints. The second starts the four HTTPS apps and opts into telemetry/local SMTP. Stop an existing app set before starting another. SQL stays native on Windows with its existing trusted TLS and separate restricted service logins.

Open the application at https://localhost:7100. App credentials are shown privately by `scripts/Show-DemoAccess.ps1`; they are different from Grafana's operator credentials.

Open Grafana at http://localhost:3000, username `czone-operator`. Its random password is in ignored `.local/observability/grafana-password`; read it only in your private terminal. The provisioned dashboard is **CZone / CZone local operations**, default **Data profile: development**. Use **test** when inspecting the isolated harness's historical traffic. Refresh is five seconds; graphs need more than one collection to calculate rates.

## Explain what the tools show

`scripts/Test-SustainedAlerts.ps1` repeats the error-rate/latency proof with a disposable loopback HTTP probe. It preserves the source thresholds and two-minute wait in isolated test rule copies, generates real slow 500 responses, verifies local Firing mail, then recovers with fast 409 responses and verifies Resolved mail. The final pass and exact measured scope are in progress.md. This is a rule-pipeline demonstration; the separate reference business-data benchmark also passed in its recorded profile (see reference-benchmark.md). The script removes its rules/folder and stops its probe/containers afterward, preserving volumes and captured mail.

The focused V1.2-M3 recovery proof can be repeated with `scripts/Test-RecoveryTracing.ps1` after starting Docker Desktop. It pauses an isolated accepted checkout, waits for its acceptance span to export, restarts the owned Orders test process and verifies the new background trace's exact link to the persisted acceptance span. It also checks one stock/payment effect and trace privacy. Its checked artifacts are ignored under `.local/operations-evidence/recovery-*.json`. The script stops its apps and CZone containers afterward; volumes remain. Sustained alerts and reference-load performance passed their separate suites; this command does not repeat those checks.

For the catalog demonstration, sign in as Admin or InventoryManager and open **Brands** or **Categories**. Use **Search by name** and **Status**, then try **Deactivate** on a synthetic entry: the confirmation explains that its products will be blocked from new orders. Cancel first to demonstrate no change, then confirm. Your filters remain selected; use **Inactive entries** to find it and **Reactivate** to restore availability for its active stocked products. The product keeps its own status/stock. Choose **Delete** on an unused synthetic entry to remove it permanently. Any active/inactive product reference blocks deletion, with direct links to Deactivate and all related products. To demonstrate a stale confirmation, open it in one tab, save an edit in another, then submit the earlier confirmation; reload and review before retrying. Cashier cannot use these catalog actions. No database migration is required. The catalog suite and ordinary app startup work with Docker/WSL stopped; only this operations demonstration needs them.

- **A trace** follows one checkout through MVC, Orders, Inventory and their SQL operations. Open Jaeger at http://localhost:16686. Search for a recent `CZone.Web` checkout or use the trace ID recorded by the operational harness. HTTP parent/child spans show actual service calls; background recovery starts a new linked trace rather than keeping a browser request open forever.
- **Metrics** summarize behavior over time: completed request rate/p50/p95, unexpected 5xx fraction, process memory, reservations, checkout outcomes and persisted unresolved work. These are operational observations, not financial sales totals. Stock-conflict 409 responses are separate from unexpected 5xx errors. Health probes do not inflate business request figures.
- **Readiness** checks each API's real database. MVC's readiness means its own host is available; it does not certify every dependency. The telemetry-freshness panel measures the process/export path, not an independent test of every HTTP network route. Prometheus's separate collector-scrape panel helps diagnose telemetry failures.
- **Alerts** are evaluated by Grafana every ten seconds. Missing/stale telemetry and database unready conditions wait thirty seconds before Firing; collection and delivery add time. Error/latency rules need adequate traffic and a two-minute sustained breach. No-data on a quiet traffic panel is not a measured success rate.
- **Notifications and reset mail** are captured at http://localhost:8025. Mailpit has no outgoing relay. `alerts@czone.example.invalid` is only a local receiver. Reset messages contain private single-use links; keep their bodies out of screenshots, chat and Git.

## Repeat the isolated operational test

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-LiveOperations.ps1
```

Run this sequentially with other integration suites. It owns the test lock, uses only dedicated TestDb databases/ports/keys and synthetic M3-prefixed fixtures, and stops its native apps afterward. It leaves the operations containers available for evidence inspection. It does not create development orders or take the shared SQL service offline.

The test warms the services, submits a real authenticated MVC form with antiforgery, retrieves the actual Jaeger v3 trace, checks HTTP parents/SQL spans and scans trace-correlated logs for private values. It generates forty real concurrent product reads, verifies metric changes and executes the dashboard's actual queries through Grafana. A separate test profile prevents these requests from becoming development business metrics.

For failure proof it creates temporary test-profile copies of the provisioned availability/database rules in a separate folder. It first stops the recorded Inventory test API, checks Firing and captured SMTP mail, restarts it and checks Resolved mail. It then verifies the Inventory test database's exact name/ownership marker, temporarily sets only `CZoneInventoryTestDb` offline, observes liveness 200/readiness 503 and database alert mail, brings it online and checks resolution. Recovery runs in `finally`, and temporary rules/folder are removed. The permanent development rules are preserved. Never interrupt this test while its controlled database outage is active; the runner needs to execute recovery.

The final result and private-value-checked trace are written only after the relevant assertions to ignored `.local/operations-evidence`. The summary contains trace and notification IDs, not credentials or mail bodies. Saved graphs remain historical after test apps stop; select **test** and a time range covering that run. Permanent development availability alerts are expected when the normal development apps are stopped.

This test does not establish the reference-dataset performance target, force two-minute 5xx/latency alerts, prove full fresh-Windows disaster recovery, run hosted GitHub CI or complete OOAD artifacts. Benchmark/sustained-alert suites and hosted CI now have separate recorded passes; full fresh-Windows recovery and friend IDE acceptance remain open, and OOAD is deferred. See progress.md and ci.md for the current evidence.

## Stop

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-Observability.ps1
```

The first command stops only recorded native CZone processes; the second stops only this Compose project's containers. Databases, keys, images, Grafana credentials, mail, traces and metrics volumes are preserved. Docker Desktop and unrelated containers are unaffected.
