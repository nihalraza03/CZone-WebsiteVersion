# Milestone 3 hand-off — 31 October 2026

Milestone 3 is complete within the durable-checkout scope in progress.md. Changes are uncommitted on top of milestone 1/2 commit `018911f`. All 203 legacy hashes still match. All owned app sets were stopped; SQL remains running. The full project is not complete.

Written: shared checkout/reservation DTOs; additive Inventory reservation/item schema and Orders order/item/payment schema; SQL transaction-owned per-order application locks, conditional stock updates in deterministic product order, 120-second expiry and terminal release tombstones; normalized checkout fingerprints and unique keys; AES-256-GCM phone envelopes with order/version/key AAD; persistent external DPAPI-protected key file initialized explicitly; durable Reserve/Commit/Release intents, SQL rowversion cancellation boundary, 20-second worker leases, five-second scans and bounded downstream timeouts; machine-token cache and authenticated Inventory client; status/detail/cancel APIs and a basic MVC cart/status/poll flow.

Migrations `20261031122226_DurableReservations` and `20261031122238_DurableCheckout` were applied to both isolated test and normal development databases. Existing catalog/roles/accounts/passwords were preserved. Separate phone keys stay in `%LocalAppData%\CZoneTests\Orders\keys` / `CZone\Orders\keys`, with paths in user-secrets. Missing configured files fail; no auto-regeneration.

Final complete checkout suite passed: rules/crypto, machine/human roles, atomic reservations and physical-adjustment contention, terminal/expiry races, snapshots, money/initial-payment cases, encrypted persistence and ownership. The 100-order/concurrency-50 run produced exactly 10 Confirmed/90 stock failures and zero physical/reserved stock (5.1s including reconciliation). Canonically equivalent cart/phone/decimal-scale payloads and restart replay produced one order/stock effect/initial payment. The actual Inventory outage returned stable Pending acceptance under two seconds and recovered. Three abrupt Orders interruption points recovered in 8.5/8.8/8.7 seconds. These are correctness timings, not reference-load benchmarks.

The COPY_ONLY/checksummed Orders test backup restored into a new GUID-named disposable database; a separately preserved DPAPI key file decrypted its phone fixture. Cleanup verified the generated name/physical file before removing only that database. Backups remain in SQL's default backup directory; ignored `.local/backup-proof/last-result.json` identifies the latest proof. This is same-Windows-identity recovery, not full disaster recovery after losing Windows/signing/session keys.

The 18 baseline browser layouts and actual checkout search/cart, original-payload retry, masked Pending page and polling to correct Confirmed paid/due passed. Pending was checked at 390/768/1366, confirmed at 390/1366 and retry at desktop width. Screenshots are ignored under `.local/milestone3-browser`. Accounts/catalog regression, Debug/Release builds, locked restore, script/JSON syntax and publish/assets checks passed. Normal startup/readiness, private sign-in/catalog/checkout shell and an owned Inventory outage passed without creating a normal-profile checkout.

Corrected failures remain in progress.md: sandbox NuGet access; four params/target-typed-new compiler errors; inherited-pipe restart-harness stall despite a healthy API; mobile absolute-label overflow; decimal scale changing equal-money hashes. Do not repeat SQL certificate/server setup: trusted loopback TLS and restricted connections passed again.

Important files: `Services/ReservationService.cs`, `Services/OrderWorkflow.cs`, `Services/CheckoutService.cs`, `Services/PhoneCipher.cs`, `Services/CheckoutRules.cs`, `Services/InventoryClient.cs`; Checkout MVC controller/views/js; `tests/CZone.IntegrationChecks/*Checks.cs`; `scripts/Test-Milestone3.ps1` and `Restart-CZoneService.ps1`. The restart helper validates PID/start-time/DLL ownership; fault barriers exist only under the isolated test profile and have no HTTP endpoint.

Reproduce from Windows PowerShell, after stopping development apps:

```powershell
dotnet restore CZone.sln --locked-mode
dotnet build CZone.sln --no-restore
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone2.ps1 -NoBuild
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-Milestone3.ps1 -NoBuild
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-PublishAssets.ps1
```

Run scripts sequentially; `dotnet test` does not execute the console harness. `--browser-only` is explicitly a subset. Fault barriers are honored only by isolated test processes and have no HTTP endpoint. The restart helper validates PID/start-time/DLL ownership and records replacement processes, allowing the runner to stop them in finally.

Next milestone 4: histories/filters, detail UI/receipts, idempotent additional payments and atomic overpayment checks, Karachi reports, safe CSV exports and audit views. AT-09 receipt, AT-16, full AT-26, operational dashboards/alerts and OOAD remain open. No M3 commit or public deployment was performed. Wait for the owner to request the next milestone.
