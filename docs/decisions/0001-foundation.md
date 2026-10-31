# 0001 — Native .NET foundation and honest UI shell

Date: 31 October 2026 (Asia/Karachi). Status: accepted for milestone 1.

Use the verified installed SDK 10.0.403 targeting net10.0, pinned without roll-forward. Runtime is ASP.NET Core/.NET 10.0.14. Use MVC and three separate API projects, localhost HTTPS ports 7100–7103, local Bootstrap 5.3.8 and Bootstrap Icons 1.13.1. No Node toolchain, frontend framework, API gateway or broker is needed for this milestone.

The user's first deliverable is a verified structure and UI shell. Database models/migrations/seeds, restricted service credentials and the local EF tool move to milestone 2, where their actual entities and security rules are introduced together. Do not add empty migrations or claim the broader specification's discovery/setup phase is complete. AT-01 remains partial. EF Core SQL Server 10.0.14 was checked as compatible; it is not yet a runtime dependency.

The native default SQL Server instance is verified using Windows authentication over shared memory, but an encrypted ODBC connection fails certificate-chain validation. No certificate validation was disabled, no SQL settings changed, and no legacy SQL executed. Resolve SQL TLS trust and establish least-privilege application connections before database-backed implementation is accepted. Local SQL access succeeding does not prove the future API connections work.

Business API readiness remains 503. Unknown business routes return 404, rather than fake successful CRUD. The anonymous UI has no business data, shows dashes instead of invented sales, disables checkout, and labels planned capabilities. Backend services are reported separately as running and ready.

PowerShell scripts are blocked by the current saved Windows execution policy. Run repository scripts using `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File ...`; this changes policy for that invocation only. No machine or user policy changes are part of setup.

Version references: [Bootstrap compiled downloads](https://getbootstrap.com/docs/5.3/getting-started/download/), [Bootstrap Icons v1.13.1](https://github.com/twbs/icons/releases/tag/v1.13.1), [EF Core SQL Server 10.0.14](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.SqlServer/10.0.14), [ASP.NET Core health checks](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks?view=aspnetcore-10.0).
