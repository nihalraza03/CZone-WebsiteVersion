# CZone v1.2 — run in Visual Studio

This source archive is ready for a friend's first-run check. It contains the MVC website, three APIs and required setup files. It generates your own synthetic demo data and credentials; it contains no original database or owner's private state. The clean-PC/IDE result must still be reported. Docker, WSL, Git and VS Code are not required for this package.

This revision includes the redesigned inventory, catalog, account, checkout, payment, receipt, report and administration screens. The UI update introduces no database migration.

## Updating an installation that already works

For the **same Windows user on the same PC**, stop all four CZone services and extract this archive into a **new folder**. Keep your existing databases, user-secrets and `%LOCALAPPDATA%\CZone` files. Do not reset credentials, replace keys or repeat SQL certificate setup just to update the UI.

Open ordinary Windows PowerShell in the new folder containing CZone.sln:

```powershell
dotnet restore .\CZone.sln --locked-mode
dotnet build .\CZone.sln --no-restore
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Setup-CZone.ps1 -ForVisualStudio
```

If inspection passes, continue at **step 4** below with the new solution and your existing credentials/data. If it reports partial/recovery state, preserve the installation and report the error; do not delete databases or regenerate keys. A fresh PC or different Windows user should follow the complete first-run instructions below instead.

## 1. Prerequisites

- **Windows 11 x64**, **Visual Studio 2026** with the **ASP.NET and web development** workload, and **.NET SDK 10.0.403**. Install that exact SDK even if Visual Studio includes another SDK; `global.json` selects it. Visual Studio 2022 is not supported for this .NET 10 project. The owner tested Community 2026 18.11; the SDK/IDE compatibility reference is [Microsoft's version matrix](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs).
- **SQL Server 2025 Standard Developer**, Database Engine Services, installed natively as the **default instance MSSQLSERVER**. During Database Engine Configuration, add your current Windows user as a SQL administrator. SSMS alone is not the database engine. See [Microsoft's installation instructions](https://learn.microsoft.com/en-us/sql/database-engine/install-windows/install-sql-server-from-the-installation-wizard-setup?view=sql-server-ver17). These helpers support local TCP **127.0.0.1:1433**, certificate name **localhost**, and separate restricted SQL logins; named instances/other ports are not supported.
- Internet access for NuGet/tool restore. The CSS, JavaScript, icons and fonts are included locally. SDK downloads: [Microsoft .NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). IDE download: [Visual Studio](https://visualstudio.microsoft.com/downloads/).

Extract the whole archive into a local folder, for example `C:\Projects\CZone-Web-v1.2`. Work in the folder containing `CZone.sln`; never run inside the compressed archive. Open **Windows PowerShell** there. Keep the folder outside OneDrive/network shares. All commands below use this folder; no source edits are needed.

```powershell
dotnet --version
dotnet dev-certs https --trust
```

The first command must report `10.0.403`. Accept the HTTPS trust prompt. If Windows blocked downloaded scripts, verify that you trust this archive, then unblock just its scripts:

```powershell
Get-ChildItem .\scripts -Filter *.ps1 | Unblock-File
```

## 2. Prepare local SQL once

First build the connection checker; this does not connect to or change a database:

```powershell
dotnet restore .\tools\CZone.DatabaseSetup\CZone.DatabaseSetup.csproj --locked-mode
dotnet build .\tools\CZone.DatabaseSetup\CZone.DatabaseSetup.csproj --no-restore
```

Inspect the environment:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Setup-CZone.ps1 -ForVisualStudio
```

On a new SQL installation, the SQL TLS/authentication check may fail until the next preparation step. If it already passes, skip the administrator step. A missing/partial CZone configuration beside existing databases is a recovery problem: preserve it and contact the sender; do not delete databases or regenerate keys.

For a new local development SQL instance, review [Configure-LocalSql.ps1](scripts/Configure-LocalSql.ps1), close other work using that SQL instance, then open **PowerShell as Administrator** and change to this extracted folder. Preview and then apply:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Configure-LocalSql.ps1 -EnableSqlLogins
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Configure-LocalSql.ps1 -Apply -EnableSqlLogins
```

This binds/trusts a local development TLS certificate, grants SQL access to its private key, requires encryption, enables TCP 1433 only on loopback and enables mixed authentication. It **restarts MSSQLSERVER**, disconnecting its clients. It does not enable/use `sa`, open a firewall port or create app databases. It records a registry rollback backup under `%ProgramData%\CZone\sql-setup` and attempts rollback on failure. A successful encrypted query prints `TCP / TRUE`. Stop on errors and report the message without passwords; do not disable certificate validation or broaden SQL network access.

## 3. Initialize your own application data

Return to ordinary PowerShell in the extracted folder, using the same Windows user added as a SQL administrator. Stop all CZone instances first.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Setup-CZone.ps1 -ForVisualStudio
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Setup-CZone.ps1 -Initialize -ForVisualStudio
```

The first command inspects only (building the inspector if needed). The second restores/builds all six projects, generates your local keys/passwords, provisions three owned databases and restricted logins, applies migrations and seeds missing demo records. It preserves existing configuration/data on repeat runs, refuses unsafe partial/existing state and starts no application processes. Runtime accounts have access only to their own service schema; administrator SQL access is for setup/migrations.

Private settings are in your Windows user-secrets store; keys/images/mail are under `%LOCALAPPDATA%\CZone`. Keep these across restarts. Database names are `CZoneIdentityDb`, `CZoneInventoryDb`, `CZoneOrdersDb`. Never copy the sender's secrets/keys or move existing encrypted data using this fresh-install procedure.

## 4. Run and sign in

1. Open **CZone.sln** in Visual Studio. Choose **Debug / Any CPU** and the **CZone local** startup profile.
2. Press **F5**. Four service terminals should start. Open **https://localhost:7100** after startup.
3. Open `/health/ready` on ports **7100, 7101, 7102 and 7103**; each should show Healthy while the debugger is freely running.
4. Retrieve your initial credentials privately:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Show-DemoAccess.ps1
```

Usernames are **admin**, **inventory**, **cashier**. Passwords are generated per installation, not bundled or shared. The helper shows initial seed passwords; changed passwords require account recovery. Recovery mail is delivered only to `%LOCALAPPDATA%\CZone\mail-sink`; reset links expire after 15 minutes and work once. Do not share that mail or printed credentials.

If the startup profile is absent, enable **Multi-Project Launch Profiles** in Visual Studio Options → Preview Features, or right-click the solution → Configure Startup Projects → Multiple startup projects. Set Identity, Inventory, Orders and Web to **Start**, Contracts/DatabaseSetup to **None**. Use the apps' `https` profiles. [Microsoft's multi-project guide](https://learn.microsoft.com/en-us/visualstudio/ide/how-to-set-multiple-startup-projects?view=visualstudio) covers both methods. DatabaseSetup is a setup tool, not a fifth running service.

Try Admin sign-in, add a brand/category, browse a stocked product, create one order as Admin/Cashier and check that it becomes Confirmed in Order history. Inventory users manage stock/catalog but cannot place orders. There is no live payment gateway: payments record cash.

## 5. Debug, stop and restart

For a read-only debugger check, open `src/CZone.Web/Controllers/OrdersController.cs` and put the cursor on an executable line in `Index`; press **F9** for a red breakpoint. Do the same in `src/CZone.Orders.Api/Controllers/OrdersController.cs` → `List`. While signed in as Admin/Cashier, open **Order history**, then press **F5** at each hit to continue. HTTP crosses processes; F11 does not follow the network into another API. Remove both breakpoints with F9 afterward.

Long debugger pauses can cancel health probes or HTTP calls. Continue all services, refresh and check readiness again. If checkout was accepted, inspect the original order rather than submitting it again; Pending/Confirming are intermediate states. Report failures that persist after resuming instead of assuming every exception is harmless.

**Stop a debugging run with Shift+F5.** Closing the browser does not stop the apps. Verify the four ports no longer have listeners:

```powershell
Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue |
    Where-Object { $_.LocalPort -in 7100..7103 } |
    Select-Object LocalPort,OwningProcess
```

No rows means those ports are stopped. If a CZone terminal remains, focus that terminal and press **Ctrl+C**, then recheck. Do not end every .NET Host process in Task Manager; other programs also use .NET.

**Ctrl+F5** starts without debugging. Stop each of its four CZone terminals with Ctrl+C and repeat the port check; Shift+F5 may not own a non-debugging run. Initially use F5 for the main acceptance check. Start again with F5 and confirm the same credentials and saved order still work. SQL Server can remain running; Docker/WSL are unnecessary here.

## 6. Troubleshooting and what to report

| Symptom | Action |
| --- | --- |
| SDK missing / NETSDK1045 | Install SDK 10.0.403 and the VS 2026 web workload; reopen the terminal/IDE. Do not edit global.json to hide the mismatch. |
| SQL timeout / untrusted certificate | Confirm MSSQLSERVER is Running and complete step 2. Connection uses 127.0.0.1 with certificate name localhost; keep encryption/name validation enabled. |
| SQL permission denied during setup | Use the Windows identity added as a SQL administrator during installation. App logins must remain restricted. |
| Setup reports recovery/partial state | Preserve databases, user-secrets and `%LOCALAPPDATA%\CZone`; share only the error/status, not those files. |
| Port in use / duplicate terminals | Stop your previous CZone run and check the four ports. Do not start duplicate IDE sessions. |
| Wrong startup project | Select CZone local or configure the four Start actions above. Do not start DatabaseSetup in the IDE. |
| Restore cannot reach NuGet | Restore requires Internet/package-source access; retry after fixing connectivity. This is not an offline installer. |

Send the owner this short result, without secrets:

```text
Windows / Visual Studio version:
dotnet --version:
SQL Server version / default instance:
Inspection and Initialize: passed / exact failing step
F5: four services / all four health pages / sign-in:
Brand/category and Confirmed order:
Breakpoints in MVC and Orders API:
Shift+F5: four ports stopped:
Second F5: same credentials and saved order:
Ctrl+F5 and stopping all four terminals (if tried):
```

Share the original source archive, not a re-compressed working folder containing generated bin/obj, .vs/.local, mail, backups or private material. Full monitoring/course documentation and owner recovery tools are intentionally outside this minimal Visual Studio package.
