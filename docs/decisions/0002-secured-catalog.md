# 0002 — Secured catalog and local persistence

Date: 31 October 2026. Status: implemented for milestone 2; remaining proof is tracked in progress.md.

The original database is confirmed missing. Build fresh owned schemas with EF Core 10.0.14 and explicit synthetic seeds; do not reconstruct the incomplete legacy script or invent historical orders. Each API has a separate SQL login with DML access only to its schema. The owner's Windows SQL administrator identity applies migrations. This makes service ownership enforceable rather than a coding convention.

Native SQL clients on this machine handled localhost in a way that missed loopback-only listeners. Use explicit `tcp:127.0.0.1,1433` with `HostNameInCertificate=localhost`, trusted encryption and no certificate bypass. The administrator helper was successfully applied and isolation verified. The JWT signer is a separate persistent user-store certificate; it is unrelated to SQL/HTTPS server certificates.

MVC stores tokens in its server ticket cache and gives the browser a secure reference cookie. This is sufficient for one local MVC process; a restart requires sign-in again. Multiple MVC replicas would require a shared protected ticket store. APIs accept existing ten-minute JWTs until expiry, including the documented clock tolerance; disabling/role-changing an account does not immediately revoke old tokens.

Use a private local `.eml` pickup sink for recovery during native development while Docker/WSL are absent. This preserves generic public acknowledgement, private link delivery and expiring single-use tokens without external email. It does not prove SMTP delivery or replace the final container/mail infrastructure. Normal reset lifetime is 15 minutes; the isolated test profile uses 5 seconds through the same provider so expiry can be checked quickly.

Use SkiaSharp 4.154.0 to decode/re-encode still JPEG/PNG/WebP uploads into clean PNG files. The briefly evaluated ImageSharp dependency was removed. Keep the Skia license and native third-party notices under docs/licenses. Uploaded images stay outside wwwroot and are streamed through authorization checks. Size/pixel/concurrency limits bound memory use on the laptop.

Use real SQL Server with separate named test databases, credentials, signing keys, storage, cookies and ports. A console C# harness runs API/concurrency checks and installed Edge/CDP browser checks; its PowerShell runner owns startup/shutdown. `dotnet test` does not execute this harness. Never substitute EF in-memory storage for SQL transaction/race evidence.

OpenTelemetry packages and privacy filtering are foundations only. Jaeger/Prometheus/Grafana dashboards, exported cross-service checkout traces, alert delivery, phone encryption and tested key/database restore are still required in later milestones.
