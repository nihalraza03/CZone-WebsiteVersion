# Verified development environment

Milestone 4 complete: full report/export/audit SQL/browser checks, clean Debug/Release builds, publish/assets and normal authorized report/audit smoke passed. No new migration/package/key or server setting was required. The generic minimal-route analyzer warning was resolved through MVC controller routing. Existing SQL TLS/isolation passed again; all test mutations remained in dedicated TestDb fixtures.

Milestone 4 part 1: existing trusted SQL test connections/isolation and migrations were rechecked; no new migration/dependency/key was needed. Scoped SQL/browser, Debug/Release and publish checks passed. Work is paused with app sets stopped and SQL retained; see resume-milestone4.md. Development business data was not mutated by this verification.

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
| Archive | Extracted legacy project exists; original RAR is absent. DLL size/hash match the handoff. |

Recheck SQL without changing server settings:

```powershell
sqlcmd -S lpc:localhost -E -l 5 -b -W -Q "SET NOCOUNT ON; SELECT CAST(SERVERPROPERTY('ProductVersion') AS varchar(30)) AS Version;"
sqlcmd -S localhost -E -N -l 5 -b -Q "SELECT 1;"
```

The first is a local shared-memory diagnostic, not proof of a trusted encrypted SQL connection. Resolve a valid SQL Server certificate/trust chain before accepting application database connections. Do not disable validation, open public SQL ports, run legacy SQL or run future services as sysadmin.
