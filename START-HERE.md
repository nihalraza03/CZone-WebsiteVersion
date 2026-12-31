# Start here

Follow this once on each computer. Afterwards, go straight to [Run CZone](#5-run-czone).

If CZone already works on this computer, do not repeat the setup. Keep your databases and the `%LOCALAPPDATA%\CZone` folder: they hold your data and encryption keys.

## 1. Install the tools

| Tool | Notes |
| --- | --- |
| Windows 11 (64-bit) | |
| [.NET SDK 10.0.403](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) | This exact version. CZone does not build with another one. |
| [Visual Studio 2026](https://visualstudio.microsoft.com/downloads/) | Select the **ASP.NET and web development** workload. Tested with Community 18.11. |
| [SQL Server 2025 Standard Developer](https://learn.microsoft.com/en-us/sql/database-engine/install-windows/install-sql-server-from-the-installation-wizard-setup?view=sql-server-ver17) | Install Database Engine Services as the **default instance** (`MSSQLSERVER`) and choose **Add Current User** as an administrator. SSMS alone is not enough. |

You also need internet access the first time. Docker is only needed for the [monitoring demo](#6-turn-on-monitoring-optional).

## 2. Prepare the folder

1. If you have a ZIP, extract all of it to a normal local folder, not OneDrive.
2. Open **PowerShell** in the folder that contains `CZone.sln`. Every command below runs from there.
3. Check the SDK. This must print `10.0.403`:

   ```powershell
   dotnet --version
   ```

4. Trust the local HTTPS certificate, and accept the Windows prompt:

   ```powershell
   dotnet dev-certs https --trust
   ```

5. If you downloaded the ZIP and trust where it came from, allow its scripts to run:

   ```powershell
   Get-ChildItem .\scripts -Filter *.ps1 | Unblock-File
   ```

6. Build CZone:

   ```powershell
   dotnet restore CZone.sln --locked-mode
   dotnet build CZone.sln --no-restore
   ```

## 3. Prepare SQL Server

Run the check. It changes nothing:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Setup-CZone.ps1 -ForVisualStudio
```

If **SQL TLS** passes, go to step 4. On a new SQL Server it usually fails, so:

1. Close anything using SQL Server, because the next step restarts it.
2. Open **PowerShell as Administrator** in the same folder.
3. Run the first command to preview the changes, then the second to apply them:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Configure-LocalSql.ps1 -EnableSqlLogins
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Configure-LocalSql.ps1 -Apply -EnableSqlLogins
   ```

It worked if it prints `TCP / TRUE`. [SQL setup](docs/sql-setup.md) explains what this changes.

## 4. Create the databases and demo accounts

In a normal PowerShell window:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Setup-CZone.ps1 -Initialize -ForVisualStudio
```

This creates three databases, this computer's own passwords and keys, and sample products. Running it again keeps existing data.

## 5. Run CZone

1. Open `CZone.sln` in Visual Studio.
2. Choose **CZone local** next to the green ▶ button, then press **F5**. Four black windows open, one for each app.
3. Open https://localhost:7100. The browser does not open by itself.
4. Sign in as `admin`, `inventory` or `cashier`. To see the starting passwords, run this privately:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Show-DemoAccess.ps1
   ```

5. As `admin`, open **System health**. It should show **4 of 4** services running.

**To stop:** press **Shift+F5** in Visual Studio. If you started with Ctrl+F5, press **Ctrl+C** in each black window instead. Closing the browser does not stop CZone.

To run without Visual Studio:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
```

Use Visual Studio or the scripts, not both at once. They use the same ports.

## 6. Turn on monitoring (optional)

Traces, speed and error numbers, and alert emails need Docker Desktop. Follow [Turn on Docker monitoring](docs/monitoring-setup.md). Starting from Visual Studio does not turn them on.

## If something is wrong

| Problem | Fix |
| --- | --- |
| SDK not found, or `NETSDK1045` | Install .NET SDK 10.0.403 and open a new PowerShell window. Do not edit `global.json`. |
| SQL timeout or untrusted certificate | Check that the `MSSQLSERVER` service is running, then repeat step 3. |
| SQL permission denied during setup | Use the Windows account you added as SQL administrator. |
| "Recovery required" or "Refusing initialization" | Some keys or settings are missing. Do not delete databases or keys. See [backup and recovery](docs/recovery.md). |
| "Stop the four app instances" or a port is in use | Stop CZone in Visual Studio, or run `Stop-CZone.ps1`, then try again. |
| **CZone local** is missing | See the [Visual Studio guide](docs/visual-studio.md#if-czone-local-is-missing). |
| Packages cannot be restored | Check your internet connection and try again. |

## More guides

- [Visual Studio guide](docs/visual-studio.md): debugging, breakpoints and stopping
- [Demonstration guide](docs/demo-operations.md): what to show and say
- [Milestones and current status](docs/progress.md)
