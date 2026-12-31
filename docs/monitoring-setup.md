# Turn on Docker monitoring

Docker is only needed for tracing, charts and alert emails. CZone itself runs without it.

## One-time setup

1. **Install WSL.** Open PowerShell as Administrator, run this, then restart Windows if asked:

   ```powershell
   wsl --install --no-distribution
   ```

2. **Install [Docker Desktop](https://docs.docker.com/desktop/setup/install/windows-install/)** and keep the WSL 2 option selected.
3. **Install both parts of .NET 10.0.16 (Windows x64):** [.NET Runtime](https://builds.dotnet.microsoft.com/dotnet/Runtime/10.0.16/dotnet-runtime-10.0.16-win-x64.exe) and [ASP.NET Core Runtime](https://builds.dotnet.microsoft.com/dotnet/aspnetcore/Runtime/10.0.16/aspnetcore-runtime-10.0.16-win-x64.exe). They fix security flaws in 10.0.14. With only the second one, CZone does not start.
4. **Set up CZone** by following [START-HERE.md](../START-HERE.md), if you have not already.

## Every time

Open PowerShell in the project folder.

1. **Start Docker Desktop** and wait until it says *Engine running*.

2. **Stop CZone** if it is already running. In Visual Studio, press Shift+F5. If you started it with the script, run:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
   ```

3. **Start the monitoring tools.** The first time downloads them, so it takes longer.

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-Observability.ps1
   ```

4. **Start CZone with monitoring on.**

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -WithObservability
   ```

5. **Open https://localhost:7100**, sign in as `admin` and choose **System health**. Create an order; its trace appears within a few seconds.

## Where to look

| Page | Address | Shows |
| --- | --- | --- |
| System health | https://localhost:7100/SystemHealth | Everything important on one page (Admin only) |
| Jaeger | http://localhost:16686 | Every step of one request across the services |
| Grafana | http://localhost:3000 | Charts over time and alert rules |
| Mailpit | http://localhost:8025 | Alert and password-reset emails |

Grafana's username is `czone-operator`. To see its password:

```powershell
Get-Content .\.local\observability\grafana-password
```

## Show an alert (about 2 minutes)

1. Stop one service:

   ```powershell
   Get-NetTCPConnection -LocalPort 7102 -State Listen | Select-Object -First 1 | ForEach-Object { Stop-Process -Id $_.OwningProcess }
   ```

2. **System health** shows *Inventory API: Unreachable* within 10 seconds. The alert email follows in about a minute.
3. Bring it back. A "resolved" email follows, which can take a few minutes:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Restart-CZoneService.ps1 -Service Inventory.Api
   ```

## Turn it off

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-Observability.ps1
```

Your data, charts and emails are kept. You can then quit Docker Desktop.

## If something is wrong

| Problem | Fix |
| --- | --- |
| "Start Docker Desktop…" | Docker is not ready. Wait for *Engine running*, then repeat step 3. |
| System health says the tools are not running | Do step 3. |
| System health says CZone is not sending data | Do steps 2 and 4. Starting from Visual Studio does not turn monitoring on. |
| "Telemetry unavailable" emails right after starting | Normal if the tools started before CZone. They resolve by themselves once CZone is sending data. |
| "An app-set state file exists" | Do step 2, then step 4. |
| A port is already in use | Close the other program using 7100–7103, 3000, 4317, 8025, 9090 or 16686. |
| Build output is missing | Run `dotnet build CZone.sln`, then repeat step 4. |

For how it works, see the [operations guide](operations.md). For a presentation walkthrough, see the [demonstration guide](demo-operations.md).
