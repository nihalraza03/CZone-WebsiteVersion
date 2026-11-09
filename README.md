# CZone web migration

**Current handover:** the three M7 UI slices are implemented and locally checked. Refreshed **167-file Visual Studio RAR/ZIP archives** include the redesign and first-run/update instructions; see [the current package](docs/archive-scope.md). Exact extraction/build/VS MSBuild/SQL inspection and runtime page/asset checks passed. On 9 November the owner reported the updated archive working with the new UI. Exact recipient IDE details and cross-Windows recovery remain separate checks. Archive provenance records the working-tree state at creation; the older [hosted CI pass](docs/ci.md) for `c2dafee` does not establish a pass for the later UI commit `a7601c0`.

**OOAD proposal package complete:** open [the report](docs/ooad/report.html), [editable draw.io gallery](docs/ooad/diagrams.html) and [viva guide](docs/ooad/viva-and-demo.md). Seven requested model types cover 20 views, with detailed use cases, database/OOP explanation, interface evidence and test traceability. See [validation](docs/ooad/validation.md) for the scope of AT-28 completion. Academic files are separate from the minimal application archive and do not require resending it.

**API handover:** [API reference](docs/api-reference.md) documents routes, roles, concurrency headers, pending checkout and safe failures. [Read-CZoneApi.ps1](examples/api/Read-CZoneApi.ps1) provides a credential-prompted read example. Live contract/read/security checks and the actual example for all three staff roles passed on 4 November using the isolated SQL test environment. These developer files are outside the friend archive; the later UI package update is tracked above. Full handover gates remain in progress.md.

**Friend archive prepared:** minimal source RAR/ZIP packages now contain six required Visual Studio projects, setup dependencies/assets/licences and a self-contained guide. Both extracted contents matched; the exact ZIP passed Debug/Release and Visual Studio MSBuild builds, packaged SQL/configuration inspection and four-app MVC sign-in smoke on this machine. See [archive scope and artifact location](docs/archive-scope.md). The friend should extract either archive and follow its `START-HERE.md`; genuine fresh-PC/IDE acceptance remains pending. No Docker/WSL/Git is required for the minimal package.

**Version 1.2 improvement plan adopted.** [Read the active roadmap](docs/roadmap-v1.2.md): inventory/catalog comes first, including safe deletion of unreferenced brands/categories, followed by workflow polish, remaining operational proof, Visual Studio support and a tested source RAR/ZIP for friends. This is a release plan, not a completed release. Historical milestone results below remain valid within their recorded scope.

The planned owner/friend handover is **Visual Studio IDE first**: extract the archive, complete local setup, open `CZone.sln`, then build/run/debug the four apps through a shared startup profile. This exact recipient workflow must be tested before release. Existing VS Code/PowerShell instructions remain supported; initial database/certificate setup still needs its documented prerequisites.

**Next release work:** M7 UI redesign is active at the owner's request. Remaining M4/M5 recovery/IDE details stay on the checklist. Deferred **M6 hosting/deployment beyond localhost** includes a current student-benefit/domain/hosting assessment after the local release work; no public deployment has started.

**Setup preview:** [START-HERE.md](START-HERE.md) now provides the Visual Studio-first path. `scripts/Setup-CZone.ps1 -ForVisualStudio` inspects prerequisites/local keys/SQL without initializing; add `-Initialize` only for explicit setup. Simulated missing-state refusals and two repeat test-profile setups passed. The owner's existing setup needs no reinitialization for this slice. Fresh-Windows/portable recovery and exact friend archive acceptance remain pending.

**V1.2-M1 complete:** Brands and Categories offer **Delete**, **Deactivate** and **Reactivate** with confirmation, plus name/status filters retained across catalog actions. Product references protect deletion; version checks and retained audits protect concurrent/repeated requests. The actual MVC daily stock journey, 16 SQL create/reassignment races and 22 catalog browser layouts passed. See [inventory workflow](docs/inventory-workflow.md) and [progress](docs/progress.md). Next is V1.2-M2 usability refinement; the full release and Visual Studio handover remain pending.

**V1.2-M2 complete within its reviewed scope:** Inventory context/availability, cart search/focus/validation, checkout/payment retry safety, report selectors, account feedback and sampled contrast are verified. The final usability suite passed 57 browser screen/state/viewport cases plus real SQL/payment/report checks; the inventory/catalog regression and Release assets passed too. See [the usability review](docs/usability-review-v1.2.md) for evidence and accessibility limits. Next is V1.2-M3 operational evidence; Visual Studio/archive handover remains later work.

**V1.2-M3 complete within its tested profiles:** Recovery-trace linkage, sustained error/latency alert firing/delivery/resolution and the reference-load API benchmark passed. With 1,000 generated products, 10,000 historical orders and 20 clients, the slowest read p95 was 691ms and checkout acceptance p95 was 497ms. Two slower completions returned timely persisted 202 responses. See [the benchmark report](docs/reference-benchmark.md) and [operations.md](docs/operations.md) for measurements, scope and commands. Next is M4 recovery/setup and actual Visual Studio run/debug/stop; friend archives remain later work.

**V1.2-M4 in progress:** Expanded [same-user database/key/image recovery](docs/recovery.md) passed. `CZone.slnLaunch` now supplies the four-project **CZone local** Visual Studio profile, and the installed VS MSBuild toolchain passed locked restore/Debug build. Follow [the Visual Studio guide](docs/visual-studio.md) for the pending actual IDE run/debug/stop check. Fresh-Windows recovery/setup and exact friend-machine handover remain open.

**Original milestone 5 operational slice verified; remaining work follows the v1.2 roadmap.** Actual MVC/API/SQL checkout tracing, live Grafana queries, API/database outage alerts with firing/resolved mail and local reset SMTP delivery passed. Exported recovery links, sustained alerts and the benchmark were subsequently completed in V1.2-M3 above. See [the demonstration guide](docs/demo-operations.md). Hosted CI for the recorded base commit and proposal-scoped OOAD review are complete; remaining recovery/precise IDE acceptance is tracked separately. Existing application startup works without Docker.

**Milestone 4 complete.** History, receipts and cash payments are under **Order history**. **Reports** provides role-filtered sales/cash or stock data and bounded CSV exports; Admin also has **Audit records** for each service. The complete SQL/browser suite, Debug/Release builds and publish checks passed. No new migration/package/key is required. See [resume-milestone4.md](docs/resume-milestone4.md). Operational proof remains milestone 5.

ASP.NET Core MVC with separate Identity, Inventory and Orders APIs. P&DC is the primary brief; OOAD (120751) models the same system. The original Windows Forms project is preserved as reference and is never a runtime dependency.

**Milestone 3 complete: durable checkout.** Atomic stock reservations, encrypted phones, persisted recovery intent and the MVC cart/status flow are implemented. SQL concurrency, restart recovery, disposable backup/restore, browser checkout and accounts/catalog regression checks passed; development databases are upgraded. See [progress.md](docs/progress.md) and [the handoff](docs/resume-milestone3.md). History, receipts and additional payments are implemented in milestone 4 part 1; reports are now implemented in milestone 4; full operational proof remains pending.

Milestone 1's `Test-Milestone1.ps1` is historical. `Test-Milestone2.ps1` checks accounts/catalog; `Test-Milestone3.ps1` checks checkout, SQL races, recovery and browser flows. Both run the console harness against separate databases and ports and shut down their own app set. Run them sequentially.

## Run in VS Code on Windows

Open this folder in VS Code, use its Windows PowerShell terminal, and accept the recommended Microsoft C# Dev Kit extension. No Visual Studio IDE, IIS, Node.js or npm is required. The installed SDK must match `global.json` (10.0.403). The supplied context and SRS remain in the repository root.

```powershell
dotnet --version
dotnet restore CZone.sln --locked-mode
dotnet build CZone.sln --no-restore
dotnet tool restore
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Initialize-Databases.ps1 -NoBuild
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Show-DemoAccess.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -NoBuild
```

SQL TLS setup has already succeeded on this machine; a fresh machine must first follow [sql-setup.md](docs/sql-setup.md). Database initialization uses your Windows SQL administrator identity for provisioning/migrations, then seeds through restricted app connections. It preserves existing seed accounts/passwords. The demo-access command prints local initial passwords; keep its output private.

Open **https://localhost:7100** and sign in as `admin`, `inventory` or `cashier` using those local passwords. Admin manages staff/catalog and can sell; InventoryManager manages catalog; Cashier browses the active catalog and creates orders through **New order**. Search/add products, review the PKR total and enter a Pakistani mobile number. Pending checkout polls the same saved order; an uncertain response offers a retry with the original key/payload. Open Order history to view saved sales, print receipts and record additional cash payments. Each app is a separate process. Logs go to ignored `.local/CZone.*.log` and `.error.log`. Restore requires internet; frontend assets need no CDN.

The command-level RemoteSigned setting is needed because this machine currently disables scripts; it does not change the saved user/machine policy. If the HTTPS certificate is missing on another machine, run `dotnet dev-certs https --trust` and accept the local Windows trust prompt. Never disable certificate validation. The startup script checks trust and fails if ports 7100–7103 are occupied; do not kill unrelated dotnet processes to free them.

Stop only the recorded CZone processes:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
```

VS Code: **Terminal → Run Task → CZone: initialize databases** prepares local configuration/data. **CZone: start all** starts the set (including build); **CZone: milestone 2 checks**, **CZone: milestone 3 checks**, **CZone: verify published assets** and **CZone: stop all** run the corresponding scripts. Ctrl+Shift+B builds the solution. To debug, start the set, choose “CZone: attach to running app” in Run and Debug, press F5 and select the process whose command names the desired CZone DLL. PID/name mappings are in `.local/processes.json`. Interactive debugger attachment has not been automated or claimed as tested.

Alternatively run one app in a terminal:

```powershell
dotnet run --project src/CZone.Web --launch-profile https
# In three other terminals, use CZone.Identity.Api, CZone.Inventory.Api and CZone.Orders.Api.
```

Ctrl+C stops a manually launched app. Stop the scripted set before launching the same ports manually.

Stop the running app set before rebuilding changed source on Windows; running DLLs can be locked. Then build and start again. The startup script refuses to overwrite an existing process state file.

## Verify this milestone

Stop the development apps before rebuilding or publishing. The integration command owns its separate test app set and shuts it down afterward:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone2.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone3.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone4Part1.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone4.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-PublishAssets.ps1
dotnet test CZone.sln --no-restore
```

The console harness checks real SQL isolation/concurrency and live API/browser security behavior using installed Edge. It uses dedicated `CZone*TestDb` databases, separate keys/data/mail and ports 7110–7113. Publish verification checks local assets, including custom JavaScript, in `artifacts/web`. `dotnet test` does not execute the console harness; do not count its zero tests as a business-test pass. Check [progress.md](docs/progress.md) for observed results and failures.

| App | Port | `/health/live` | `/health/ready` |
| --- | --- | --- | --- |
| MVC | 7100 | 200 | 200 (host can serve UI; does not certify every dependency) |
| Identity | 7101 | 200 | 200 when owned database is available |
| Inventory | 7102 | 200 | 200 when owned database is available |
| Orders | 7103 | 200 | 200 with initialized phone key and available owned database |

## Local monitoring

For local monitoring, start Docker Desktop, then run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-Observability.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -WithObservability
```

Grafana is at http://localhost:3000 (`czone-operator`, private password in `.local/observability/grafana-password`), Jaeger at http://localhost:16686 and the local mail/alert receiver at http://localhost:8025. Grafana's **Data profile** selects development or isolated test traffic. [Operations demonstration](docs/demo-operations.md) explains the signals and controlled tests in plain English. Stop the tools separately with `scripts/Stop-Observability.ps1`; the normal app shutdown command still stops native apps only. Volumes and credentials survive shutdown.

## Database and configuration status

SQL Server 2025 Standard Developer, default `MSSQLSERVER`, version 17.0.1000.7 uses a trusted local development SQL certificate. The verified connection uses explicit `127.0.0.1` transport with `HostNameInCertificate=localhost`, encryption enabled and certificate validation enforced. SQL listens only on loopback. ASP.NET HTTPS uses a separate certificate. Do not add trust bypasses.

Three development databases and three isolated test databases have been created. Each service owns its migrations/schema and restricted login. The missing original database is replaced with new migrations and synthetic fixtures; no historical data is recovered. Do not run the incomplete legacy SQL. Use `Initialize-Databases.ps1` for the checked setup sequence; ordinary app startup never migrates or seeds automatically.

Each process has its own appsettings and HTTPS launch profile. Runtime SQL credentials and machine-client secrets are in per-project .NET user-secrets. Identity's RSA signing certificate stays in the CurrentUser certificate store; other APIs receive its public certificate. DPAPI-protected data-protection keys, images and private reset `.eml` files persist under `%LocalAppData%\CZone`; tests use `CZoneTests`. Missing configured signing keys fail startup. See [security notes](docs/security.md) for expiry, restart and backup limitations.

The new phone key ring is a DPAPI-protected file under `%LocalAppData%\CZone\Orders\keys`, outside SQL and Git. Run initialization when upgrading from milestone 2; a missing configured key is an error and is not regenerated. The test suite performs a COPY_ONLY/checksummed backup of the Orders test database, restores into a new disposable database and drops only that verified copy. Backups remain in SQL's default backup directory; ignored `.local/backup-proof/last-result.json` identifies the latest proof and protected key copy. Recovery is proven under the same Windows DPAPI identity; full Windows-profile disaster recovery remains pending.

Docker/WSL were verified after installation/reboot. The local trace/metrics and API/database alert/mail acceptance slice passed; remaining operational scope is tracked in [progress.md](docs/progress.md). Normal application startup still works without Docker. No public deployment is authorized or performed.

## Source map and dependency choices

- `src/CZone.Web`: MVC controllers, server-held sessions, API clients, Razor views and local assets.
- `src/CZone.Identity.Api`: accounts, roles, recovery, JWT issuance and owned EF persistence.
- `src/CZone.Inventory.Api`: catalog, images, adjustments, reservation/commit/release/expiry and owned EF persistence.
- `src/CZone.Orders.Api`: checkout normalization, encrypted phones, snapshots, initial payment, status/cancellation and leased reconciliation.
- `src/CZone.Contracts`: transport DTOs and role names; no shared business DbContext.
- `tools/CZone.DatabaseSetup`: allowlisted database/login provisioning and TLS/isolation checks.
- `tests/CZone.IntegrationChecks`: executable SQL/HTTP/Edge checks.
- `src/Shared`: small hosting configuration shared as source, with no business persistence.
- `scripts`: startup, owned-process shutdown, smoke/publish checks and pinned asset restoration.
- `docs`: [architecture/viva notes](docs/architecture.md), [legacy findings](docs/migration-notes.md), [version/scope decision](docs/decisions/0001-foundation.md) and progress/evidence.

Pinned versions include SDK 10.0.403; .NET/ASP.NET/EF Core/local EF tool 10.0.14; Microsoft.Data.SqlClient 6.1.7; OpenTelemetry 1.20.1; SkiaSharp 4.154.0; Bootstrap 5.3.8; Icons 1.13.1; ILSpy CLI 9.1.0.7988. Exact dependency graphs are in packages.lock.json. PKCS is explicitly pinned to patched 10.0.14.

Bootstrap, Icons and bundled Popper 2.11.8 licences are vendored beside assets. [Frontend asset manifest](docs/frontend-assets.json) records exact download URLs and SHA-256 hashes. Restore them, if needed, with `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Restore-Assets.ps1`. Downloads are verified before replacing files. Framework CSS and bundle are referenced once in `_Layout.cshtml`; custom CSS follows Bootstrap. No jQuery is needed for this shell.

Missing nonblocking details: deadline, division of work, P&DC cover roster and detailed OOAD marking rubric. Milestone 4 is complete; milestone 5 operational proof is in progress. No public deployment is authorized or performed.
