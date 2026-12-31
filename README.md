# CZone

CZone is a computer shop management system: staff accounts, product catalog, stock, orders, cash payments and reports. It is an ASP.NET Core MVC website backed by three separate C# APIs, built for the Parallel and Distributed Computing (P&DC) course. The OOAD course (120751) models the same system.

## Architecture

| App | Port | Responsibility | Database |
| --- | --- | --- | --- |
| CZone.Web | 7100 | Website; calls the APIs and has no SQL access | None |
| CZone.Identity.Api | 7101 | Staff accounts, roles, password reset, tokens | CZoneIdentityDb |
| CZone.Inventory.Api | 7102 | Catalog, images, stock, reservations | CZoneInventoryDb |
| CZone.Orders.Api | 7103 | Checkout, orders, cash payments, sales reports | CZoneOrdersDb |

Each API has its own database and restricted SQL login. During checkout, Orders calls Inventory over HTTPS to reserve and then commit stock. See [architecture notes](docs/architecture.md).

## P&DC requirements

| Requirement | Implementation | Start reading at |
| --- | --- | --- |
| Concurrency and async processing | Async APIs, background workers, atomic stock reservations, idempotent checkout | [OrderWorkflow.cs](src/CZone.Orders.Api/Services/OrderWorkflow.cs), [ReservationService.cs](src/CZone.Inventory.Api/Services/ReservationService.cs) |
| Authentication and authorization | JWT, three staff roles, separate service-to-service tokens | [ApiSecurity.cs](src/Shared/Api/ApiSecurity.cs) |
| Encryption of sensitive data | AES-256-GCM for customer phone numbers; salted password hashes | [PhoneCipher.cs](src/CZone.Orders.Api/Services/PhoneCipher.cs), [security notes](docs/security.md) |
| Microservices | Three independently running APIs that communicate over HTTPS | [InventoryClient.cs](src/CZone.Orders.Api/Services/InventoryClient.cs) |
| Distributed tracing | OpenTelemetry traces across services, viewed in Jaeger | [HostingExtensions.cs](src/Shared/HostingExtensions.cs) |
| Monitoring and alerting | System health page for Admins, health checks, Prometheus metrics, Grafana charts and email alerts | [MonitoringClient.cs](src/CZone.Web/Services/MonitoringClient.cs), [infra/](infra/) |

Test evidence and its limits are recorded in [rubric-evidence.md](docs/rubric-evidence.md). Load results are in [reference-benchmark.md](docs/reference-benchmark.md).

## First-time setup

You need Windows 11, .NET SDK 10.0.403 and SQL Server 2025 Developer. Follow [START-HERE.md](START-HERE.md) once per computer; it covers SQL, certificates, databases and Visual Studio.

## Run

**Visual Studio 2026:** open `CZone.sln`, choose the **CZone local** profile and press F5.

**PowerShell:** from this folder:

```powershell
dotnet restore CZone.sln --locked-mode
dotnet build CZone.sln --no-restore
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -NoBuild
```

Open https://localhost:7100 and sign in as `admin`, `inventory` or `cashier`. To see the initial passwords, run this privately:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Show-DemoAccess.ps1
```

To stop apps started by the script:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
```

Stop the apps before rebuilding, because Windows locks running files. Do not run the Visual Studio and script versions together; they use the same ports. VS Code users can use **Terminal → Run Task** instead.

## Tracing and monitoring demo

First time? Follow [Turn on Docker monitoring](docs/monitoring-setup.md). Otherwise start Docker Desktop, stop any running CZone apps, then run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-Observability.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -WithObservability
```

| Tool | Address | Shows |
| --- | --- | --- |
| System health | https://localhost:7100/SystemHealth | Status, speed, errors, alerts and recent traces on one page (Admin only) |
| Jaeger | http://localhost:16686 | One checkout traced across all services |
| Grafana | http://localhost:3000 | Metrics and alerts; user `czone-operator`, password in `.local/observability/grafana-password` |
| Mailpit | http://localhost:8025 | Captured alert and password-reset emails |

Follow the [demonstration guide](docs/demo-operations.md). Stop the tools with `scripts/Stop-Observability.ps1`. Docker is only needed for this demo.

## Tests

Stop the apps first, and run these one at a time. They use separate test databases and ports 7110–7113.

| Script in `scripts/` | Checks |
| --- | --- |
| `Test-Milestone2.ps1` | Accounts, security, catalog and browser pages |
| `Test-Milestone3.ps1` | Checkout, stock races, restart recovery and encryption |
| `Test-Milestone4.ps1` | Orders, payments, reports, exports and audit records |
| `Test-LiveOperations.ps1` | Tracing, metrics and outage alerts; needs Docker and must not be interrupted |
| `Test-PublishAssets.ps1` | Published website files |

`dotnet test` does not run these checks. GitHub Actions covers the build, instrumentation and published files only; see [ci.md](docs/ci.md).

## Folders

| Folder | Contents |
| --- | --- |
| `src/` | The website, three APIs, shared contracts and hosting code |
| `tests/` | Integration checks against real SQL Server, HTTP and Edge |
| `tools/` | Database setup and key recovery tools |
| `infra/` | Docker monitoring configuration |
| `scripts/` | Setup, start/stop, test and packaging scripts |
| `docs/` | Guides, decisions and evidence |

## Documentation

- [Milestones and current status](docs/progress.md); older detailed logs are in [docs/history/](docs/history/)
- [API reference](docs/api-reference.md), with a [PowerShell example](examples/api/Read-CZoneApi.ps1)
- [OOAD report](docs/ooad/report.html), [diagrams](docs/ooad/diagrams.html) and [viva guide](docs/ooad/viva-and-demo.md)
- [Visual Studio guide](docs/visual-studio.md), [backup and recovery](docs/recovery.md) and [source archives for sharing](docs/archive-scope.md)
- [Original requirements (SRS)](docs/requirements/CZone_SRS_v1.2_Windows_VSCode.md) and [project context](docs/requirements/CZone_Codex_Context_v1.2_Windows_VSCode.md)

CZone runs locally on one Windows computer and has not been deployed publicly. The original Windows Forms project is reference material only and is not used at runtime.
