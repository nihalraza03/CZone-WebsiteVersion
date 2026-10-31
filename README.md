# CZone web migration

ASP.NET Core MVC with separate Identity, Inventory and Orders APIs. P&DC is the primary brief; OOAD (120751) models the same system. The original Windows Forms project is preserved as reference and is never a runtime dependency.

**Current milestone complete: secured catalog.** SQL TLS, restricted databases, migrations, synthetic seeds, authentication, sessions and catalog checks have been verified. Debug/Release builds, the real-SQL/HTTP/Edge harness and normal development startup/outage checks passed. Checkout, phone encryption and full operational proof remain future work. See [the current checkpoint](docs/resume-milestone2.md) and [the phased checklist](docs/progress.md).

Milestone 1's `Test-Milestone1.ps1` is retained as historical evidence. Current verification uses `Test-Milestone2.ps1`, which runs a console integration harness against separate databases and ports.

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

Open **https://localhost:7100** and sign in as `admin`, `inventory` or `cashier` using those local passwords. Admin manages staff and catalog; InventoryManager manages catalog; Cashier can browse the active catalog and see the disabled order preview. Checkout remains future work. Each app runs in its own process. Logs go to ignored `.local/CZone.*.log` and `.error.log`. Restore requires internet; frontend assets need no CDN. ILSpy is a review tool, not an app dependency.

The command-level RemoteSigned setting is needed because this machine currently disables scripts; it does not change the saved user/machine policy. If the HTTPS certificate is missing on another machine, run `dotnet dev-certs https --trust` and accept the local Windows trust prompt. Never disable certificate validation. The startup script checks trust and fails if ports 7100–7103 are occupied; do not kill unrelated dotnet processes to free them.

Stop only the recorded CZone processes:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
```

VS Code: **Terminal → Run Task → CZone: initialize databases** prepares local configuration/data. **CZone: start all** starts the set (including build); **CZone: milestone 2 checks**, **CZone: verify published assets** and **CZone: stop all** run the corresponding scripts. Ctrl+Shift+B builds the solution. To debug, start the set, choose “CZone: attach to running app” in Run and Debug, press F5 and select the process whose command names the desired CZone DLL. PID/name mappings are in `.local/processes.json`. Interactive debugger attachment has not been automated or claimed as tested.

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
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-PublishAssets.ps1
dotnet test CZone.sln --no-restore
```

The console harness checks real SQL isolation/concurrency and live API/browser security behavior using installed Edge. It uses dedicated `CZone*TestDb` databases, separate keys/data/mail and ports 7110–7113. Publish verification checks local assets, including custom JavaScript, in `artifacts/web`. `dotnet test` does not execute the console harness; do not count its zero tests as a business-test pass. Check [progress.md](docs/progress.md) for observed results and failures.

| App | Port | `/health/live` | `/health/ready` |
| --- | --- | --- | --- |
| MVC | 7100 | 200 | 200 (host can serve UI; does not certify every dependency) |
| Identity | 7101 | 200 | 200 when owned database is available |
| Inventory | 7102 | 200 | 200 when owned database is available |
| Orders | 7103 | 200 | 503 (business persistence pending) |

## Database and configuration status

SQL Server 2025 Standard Developer, default `MSSQLSERVER`, version 17.0.1000.7 uses a trusted local development SQL certificate. The verified connection uses explicit `127.0.0.1` transport with `HostNameInCertificate=localhost`, encryption enabled and certificate validation enforced. SQL listens only on loopback. ASP.NET HTTPS uses a separate certificate. Do not add trust bypasses.

Three development databases and three isolated test databases have been created. Each service owns its migrations/schema and restricted login. The missing original database is replaced with new migrations and synthetic fixtures; no historical data is recovered. Do not run the incomplete legacy SQL. Use `Initialize-Databases.ps1` for the checked setup sequence; ordinary app startup never migrates or seeds automatically.

Each process has its own appsettings and HTTPS launch profile. Runtime SQL credentials and machine-client secrets are in per-project .NET user-secrets. Identity's RSA signing certificate stays in the CurrentUser certificate store; other APIs receive its public certificate. DPAPI-protected data-protection keys, images and private reset `.eml` files persist under `%LocalAppData%\CZone`; tests use `CZoneTests`. Missing configured signing keys fail startup. See [security notes](docs/security.md) for expiry, restart and backup limitations.

Docker Desktop is absent and WSL is not installed. They are not required for the UI shell; Jaeger/Prometheus/Grafana/mail/alert-receiver setup remains mandatory before final acceptance. No public deployment is authorized or performed.

## Source map and dependency choices

- `src/CZone.Web`: MVC controllers, server-held sessions, API clients, Razor views and local assets.
- `src/CZone.Identity.Api`: accounts, roles, recovery, JWT issuance and owned EF persistence.
- `src/CZone.Inventory.Api`: catalog, images, adjustments and owned EF persistence.
- `src/CZone.Orders.Api`: host/audit foundation; checkout is not implemented.
- `src/CZone.Contracts`: transport DTOs and role names; no shared business DbContext.
- `tools/CZone.DatabaseSetup`: allowlisted database/login provisioning and TLS/isolation checks.
- `tests/CZone.IntegrationChecks`: executable SQL/HTTP/Edge checks.
- `src/Shared`: small hosting configuration shared as source, with no business persistence.
- `scripts`: startup, owned-process shutdown, smoke/publish checks and pinned asset restoration.
- `docs`: [architecture/viva notes](docs/architecture.md), [legacy findings](docs/migration-notes.md), [version/scope decision](docs/decisions/0001-foundation.md) and progress/evidence.

Pinned versions include SDK 10.0.403; .NET/ASP.NET/EF Core/local EF tool 10.0.14; Microsoft.Data.SqlClient 6.1.7; OpenTelemetry 1.20.1; SkiaSharp 4.154.0; Bootstrap 5.3.8; Icons 1.13.1; ILSpy CLI 9.1.0.7988. Exact dependency graphs are in packages.lock.json. PKCS is explicitly pinned to patched 10.0.14.

Bootstrap, Icons and bundled Popper 2.11.8 licences are vendored beside assets. [Frontend asset manifest](docs/frontend-assets.json) records exact download URLs and SHA-256 hashes. Restore them, if needed, with `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Restore-Assets.ps1`. Downloads are verified before replacing files. Framework CSS and bundle are referenced once in `_Layout.cshtml`; custom CSS follows Bootstrap. No jQuery is needed for this shell.

Missing nonblocking details: deadline, division of work, P&DC cover roster and detailed OOAD marking rubric. Finish secured-catalog verification before moving to distributed checkout. No public deployment is authorized or performed.
