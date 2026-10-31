# Milestone 2 handoff — 31 October 2026

Historical checkpoint: milestone 3 is now complete. Use [resume-milestone3.md](resume-milestone3.md) for the current hand-off; the remaining text records the earlier boundary.

The owner requested a pause near the session limit, then authorized continuation. Milestone 2 has now been verified and completed within the secured-catalog scope. Read progress.md for actual results. Read the root Codex context before the SRS when starting a fresh review. The next implementation milestone is durable checkout; it has not started.

## Verified state

- Milestone 1 results are historical and remain recorded in progress.md.
- Trusted SQL TLS now works using `Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Encrypt=True;TrustServerCertificate=False`. Windows native clients' handling of localhost caused the earlier timeouts. Waiting alone did not fix them. The administrator helper succeeded using Microsoft.Data.SqlClient; do not repeat server configuration unnecessarily.
- SQL is restricted to loopback. Separate service logins have DML access on their own schemas, no DDL/db_owner/sysadmin and no access to the other service databases.
- Development databases: CZoneIdentityDb, CZoneInventoryDb, CZoneOrdersDb. Isolated check databases: CZoneIdentityTestDb, CZoneInventoryTestDb, CZoneOrdersTestDb. All have migrations; Identity and Inventory have explicit synthetic seeds. Orders currently has only audit persistence.
- The seven-project Debug and Release builds passed with zero warnings/errors. Locked restore with fresh native HTTP metadata and MVC publish/asset verification passed.
- The final isolated SQL/HTTP/Edge regression passed. Browser coverage includes 18 page/viewport combinations. Test apps stopped cleanly. Normal development API/MVC sign-in/catalog, startup and an Inventory-process outage/image 503 check also passed; those owned apps were stopped afterward.
- All 203 legacy reference hashes still match. No development/test app sets are intentionally left running; SQL Server is deliberately left running.

## Implemented and checked, with explicit limits

Identity includes supported password hashing, RS256 staff/machine tokens, strict validation, RBAC, lockout/throttling, account administration, last-active-Admin protection and expiring single-use reset flows. MVC keeps bearer tokens in server memory behind a secure session-reference cookie, with antiforgery and persistent DPAPI-protected data-protection keys.

Inventory includes brands/categories/products, bounded lists, rowversion/ETags, audited idempotent stock adjustments and private decoded/re-encoded image storage. Images use SkiaSharp 4.154.0; ImageSharp was removed and Skia licenses retained under docs/licenses. MVC includes role-aware account, catalog and staff pages. SQL/API scenarios and scoped browser checks passed; see rubric-evidence.md for remaining acceptance portions.

OpenTelemetry instrumentation, optional OTLP export, privacy filtering and bounded business counters are present. No collector/dashboard/alert demonstration has run. Docker/WSL were unavailable at discovery. Recovery mail currently goes to a private local `.eml` pickup directory; this is not proof of SMTP delivery. Normal reset tokens last 15 minutes; the isolated test profile uses 5 seconds to check expiry.

`tests/CZone.IntegrationChecks` is a console harness, not a test-framework project. `dotnet test` does not execute it. `scripts/Test-Milestone2.ps1` provisions isolated databases, starts ports 7110–7113, runs the SQL/HTTP/Edge checks and stops its own processes in finally. Check cleanup is guarded to the named test databases; never point it at development data. Test keys, mail, images, cookies and user-secrets are separate from development.

## Reproduce this milestone

1. Build the solution, then run the isolated harness and record actual failures/results:

   ```powershell
   dotnet build CZone.sln --no-restore
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone2.ps1 -NoBuild
   ```

2. The final run passed; preserve honest results if a later run fails. AT-04 order ownership, AT-08 reservations, AT-17 reservation mutation and AT-19 checkout/receipt remain later work despite the catalog checks passing.
3. Development initialization was rerun successfully, including the Orders service-client seed. On a fresh setup or when adding a migration/seed, use this command, which preserves existing seed passwords:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Initialize-Databases.ps1 -NoBuild
   ```

4. README and VS Code tasks now describe current initialization/startup/checks. `Test-Milestone1.ps1` remains historical; do not use its anonymous-dashboard/readiness assumptions against the authenticated app.
5. Release/publish verifies custom site.js as well as framework assets. Security/key-backup limits are in security.md; local decisions are in decisions/0002-secured-catalog.md. Full backup/restore proof, SQL outage and final telemetry privacy/export proof remain pending.

## Next implementation milestone

Follow the milestone 3 checklist in progress.md: Orders persistence and snapshots, decimal calculations, AES-GCM phone envelopes and persistent keys, durable checkout idempotency, Inventory reservation/commit/release with tombstones, reconciliation/expiry/cancellation and real-SQL concurrent/restart failure tests. Preserve service data ownership and do not keep a SQL transaction open across HTTP. Complete those correctness checks before expanding payments/reports or claiming AT-09–17/26 complete.

Monitoring containers/dashboard/alerts and OOAD deliverables remain later requirements. Do not infer that basic instrumentation completes their evidence. Exact academic deadline/roster/allocation/rubric details are still nonblocking unknowns.

Secrets remain in .NET user-secrets and user profile stores outside source control. `Show-DemoAccess.ps1` is an explicit owner command that reveals initial demo passwords; do not put its output in documentation or chat. Do not reset signing keys silently. No commit, remote, public deployment or legacy import has been performed.
