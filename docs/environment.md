# Verified development environment

## M4 toolchain/recovery checkpoint — 1 November 2026

Visual Studio Community 2026 **18.11.12324.101**, ASP.NET workload, detected through product-filtered vswhere. Its **MSBuild 18.11.1.51303** passed locked NuGet restore and a Debug solution build. Shared `CZone local` launch-profile JSON/ports were checked; actual IDE open/F5/breakpoint/Ctrl+F5/stop remains unverified because computer-use app discovery could not connect to its native pipe. See visual-studio.md. Both development and test SQL connections passed strict TLS/isolation again; the expanded same-user three-database/key/image recovery check passed. This is configured-machine evidence, not fresh Windows or friend setup. Apps/Docker/WSL were stopped at the agent's checkpoint; SQL remains Running. Any later owner-started IDE session has separate ownership.

## Post-reboot operations check — 1 November 2026

Final complete live operations suite passed trace/privacy, actual Grafana metric queries, API and owned-test-database alert firing/resolution/delivery and reset SMTP capture. Dependencies and fixtures were recovered/cleaned; SQL TLS/isolation passed again. All native app sets and the five containers are stopped with data preserved; SQL remains running. Final native locked restore/publish passed without warnings after the sandboxed NU1900 retry.

Docker Desktop 4.97.0 / Engine 29.9.2 and Compose 5.6.1 are available with Linux containers. The owner supplied Client/Server output and the native tooling confirmed a responding Server. WSL reports 3.0.3.0, kernel 6.18.54.1-1. Sandboxed Docker could not read the user configuration/named pipe; native approved checks worked. SQL test connections again passed trusted encrypted TCP and service isolation; no SQL certificate/server settings were changed.

All five operations images were pulled and their actual repository digests pinned in Compose. Collector validation and Prometheus configuration checks passed. Jaeger v3 services, Prometheus readiness, Grafana health and Mailpit info returned 200. Grafana initially failed with a five-second minimum evaluation setting; ten seconds fixed startup. Windows-mounted dashboard changes required explicit polling/reload; the dashboard now offers development/test profiles. Grafana plugin preinstallation/update checks are disabled. Actual checkout tracing and metric/panel-query checks passed; see progress.md for final outage/notification results and test-reader corrections.

The earlier missing-Docker/pre-reboot statements below are historical. SDK/package/database/key versions remain as previously recorded. Full milestone 5 acceptance is not inferred from tool startup.

Historical pre-reboot owner update (superseded above): WSL and Docker had been installed according to the owner; a PC restart was required. Installation versions, Docker Client/Server and Compose readiness have not yet been verified after reboot. All owned CZone app sets are stopped; see progress.md.

Milestone 5 prerequisite recheck, 31 October 2026: SDK remains 10.0.403. Docker is absent from PATH and both standard install paths; `wsl --version` reports WSL not installed. The owner is installing them. Read-only native `CZone.DatabaseSetup verify-tests` passed all three existing test connections: trusted encrypted TCP, restricted own-schema DML, no DDL/db_owner/sysadmin, denied other service databases. No SQL/certificate/firewall reconfiguration was performed. Initial instrumentation Debug build passed with zero warnings/errors; Docker/container/SMTP acceptance is not claimed.

Milestone 4 complete: full report/export/audit SQL/browser checks, clean Debug/Release builds, publish/assets and normal authorized report/audit smoke passed. No new migration/package/key or server setting was required. The generic minimal-route analyzer warning was resolved through MVC controller routing. Existing SQL TLS/isolation passed again; all test mutations remained in dedicated TestDb fixtures.

Milestone 4 part 1: existing trusted SQL test connections/isolation and migrations were rechecked; no new migration/dependency/key was needed. Scoped SQL/browser, Debug/Release and publish checks passed. Work is paused with app sets stopped and SQL retained; see progress.md. Development business data was not mutated by this verification.

Milestone 3 update: test and development databases have additive reservation/checkout migrations. Orders loads a separate DPAPI-protected AES key ring and reports ready=200 with its initialized database. Final checkout, recovery, same-Windows-identity backup/restore, browser and accounts/catalog regressions passed; normal startup/private sign-in/catalog/checkout shell/outage checks passed. Debug/Release builds and locked restore passed without warnings. See progress.md for exact scope; Docker/WSL/full monitoring were not installed as part of this milestone.

Current update, 31 October 2026: SQL TLS is resolved with explicit loopback transport and validated localhost certificate name; see [sql-setup.md](sql-setup.md). Three development and three isolated test databases have migrations/seeds as appropriate and restricted connections verified. Seven-project Debug/Release builds, locked restore, SQL/HTTP/browser regression and normal-profile startup/outage checks passed. See [progress.md](progress.md) for details. The discovery table below is historical; its earlier SQL failure is superseded. SQL is left running; owned app sets were stopped.

Inspected 31 October 2026 (Asia/Karachi), before the new application was built.

| Item | Observed result |
| --- | --- |
| OS / shell | Windows x64, reported OS build 10.0.26100; Windows PowerShell. |
| SDK | .NET 10.0.403, the only installed SDK. |
| Shared frameworks | Microsoft.NETCore.App / Microsoft.AspNetCore.App 10.0.14. |
| Git | 2.56.0.windows.4. Workspace initially had no .git repository. |
| VS Code | 1.144.0 x64. C# Dev Kit, C# and .NET runtime extensions listed. Sandboxed `code` also reported inability to write its log directory; version/extension discovery still returned results. |
| HTTPS | Outside sandbox, `dotnet dev-certs https --check --trust` found a valid trusted localhost development certificate. Sandbox alone incorrectly reported none because it could not access the user's store. |
| SQL services | MSSQLSERVER running; SQLBrowser/SQLSERVERAGENT stopped. Registry identifies a default MSSQL17 instance; no SQLEXPRESS assumption. |
| SQL query | Windows-authenticated `lpc:localhost` connection succeeded, server version 17.0.1000.7, Standard Developer Edition (64-bit); transport Shared memory, encrypt_option FALSE. No schema/data changes. |
| Encrypted SQL | `sqlcmd -S localhost -E -N` failed with an untrusted certificate-chain error outside sandbox. Application SQL connectivity/TLS remains unverified. |
| SQL client | SQLCMD.EXE available, using Microsoft ODBC Driver 17. |
| Docker / WSL | Docker command unavailable. `wsl --version` reports WSL is not installed. |
| Decompiler | No ILSpy CLI found initially. Restored repository-local ilspycmd 9.1.0.7988, with runtime roll-forward, for static inspection. |
| Browser QA | Installed Edge available; used headless with a separate ignored local profile. No browser installation or TLS bypass. |
| Script policy | Saved policy blocks scripts. Explicit invocation with process-only RemoteSigned works; saved policy unchanged. |
| Archive | The legacy project was removed from this folder on 31 December 2026; nothing in CZone uses it. Before removal, its DLL size and hash matched the handoff. |

Recheck SQL without changing server settings:

```powershell
sqlcmd -S lpc:localhost -E -l 5 -b -W -Q "SET NOCOUNT ON; SELECT CAST(SERVERPROPERTY('ProductVersion') AS varchar(30)) AS Version;"
sqlcmd -S localhost -E -N -l 5 -b -Q "SELECT 1;"
```

The first is a local shared-memory diagnostic, not proof of a trusted encrypted SQL connection. Resolve a valid SQL Server certificate/trust chain before accepting application database connections. Do not disable validation, open public SQL ports, run legacy SQL or run future services as sysadmin.
