# Architecture and viva notes

The implementation baseline is the root SRS v1.2. Milestone 2 adds a secured catalog to the four-process foundation. SQL/HTTP checks and the 18-case browser check passed on 31 October 2026; progress.md records remaining verification. The local setup uses four separate Windows processes communicating over trusted HTTPS.

| Process | HTTPS URL | Responsibility | Owned database |
| --- | --- | --- | --- |
| CZone.Web | https://localhost:7100 | Razor views and API clients; no business SQL | None |
| CZone.Identity.Api | https://localhost:7101 | Staff accounts, roles, password operations and token issuance | CZoneIdentityDb |
| CZone.Inventory.Api | https://localhost:7102 | Catalog, images and stock adjustments; reservations next | CZoneInventoryDb |
| CZone.Orders.Api | https://localhost:7103 | Audit schema/host; checkout, payments and reports next | CZoneOrdersDb |

MVC calls Identity for accounts and Inventory for catalog/stock data through its API client. It has no SQL credentials or business DbContext. API controllers validate transport DTOs, services enforce business rules, and each API's EF context owns its persistence. CZone.Contracts shares DTOs and role names only. Separate restricted SQL logins enforce those boundaries even though all three databases run on one local SQL instance.

Shared source under `src/Shared` configures JSON logging, safe errors, security headers, health and basic OpenTelemetry. It is linked through `src/Directory.Build.targets`; it shares host behavior rather than business persistence. Trace privacy filtering removes query/SQL parameter content, and reset-link GETs are excluded. An optional OTLP endpoint can export telemetry; no completed checkout trace or dashboard/alert delivery is claimed yet. No new runtime references Computer.dll.

Liveness asks whether a process responds. MVC readiness means its host can render; Identity/Inventory readiness queries an owned mapped table. Orders deliberately remains not ready until checkout exists. These probes do not certify every table or feature. An unavailable API does not prevent MVC from explaining the failure. Health endpoints reveal minimal status; the apps bind to localhost by default.

Identity uses supported salted password hashes and RS256 tokens. MVC stores bearer tokens in an in-memory server ticket cache behind a secure cookie reference. A restart requires browser sign-in again; signing and DPAPI-protected reset keys persist. Admin manages staff; Admin/InventoryManager mutate catalog; Cashier reads active products. APIs enforce these permissions independently of hidden UI links. See [security.md](security.md) for the bounded token-disable window, local reset mail and backup limits.

Product and lookup rows have SQL rowversions. A client sends the version it read using If-Match; a stale save fails instead of overwriting someone else's update. Adjustments use an atomic conditional SQL update, so two requests cannot both spend stock based on an old read. The actor/key uniqueness constraint and fingerprint make retries safe, while a transaction commits stock, adjustment and audit together. The real-SQL harness checks concurrent duplicate keys and competing decrements.

Images are decoded and rewritten as PNG files under private storage, rather than trusting extensions or serving arbitrary uploads from wwwroot. Persistent audits record business changes separately from diagnostic logs. Synthetic fixtures replace the unavailable original database; they are not historical sales/customer data.

## Decisions for the next milestones

Keep database transactions inside their owning services. Orders must persist Pending intent before requesting Inventory reservation, persist Confirming before requesting commit, and reconcile unknown outcomes after restart. No SQL transaction should stay open across an HTTP call. Repeating an idempotency key must not repeat the stock/payment effect. A released reservation tombstone stops delayed requests from reserving again.

Use decimal money, authoritative snapshots, fixed discounts and `due = grandTotal - paid`. Payments are append-only. Confirmed orders cannot be edited/deleted in baseline. Cashiers see their own orders on every detail, receipt, export and payment route. Human Admin tokens still cannot call the machine-only reservation endpoints.

The staff/machine token distinction already exists, but the machine-only reservation mutations arrive with checkout. Phone envelopes must use AES-256-GCM with order-bound associated data and persistent external keys. Phone encryption is future work; SQL TLS and signed JWTs do not satisfy that requirement.

Use OpenTelemetry, Jaeger, Prometheus and Grafana with a local alert receiver. Demonstrate actual tracing and fired/delivered/resolved alerts. A business dashboard and JSON logs alone cannot satisfy that requirement. OOAD models must describe these same service boundaries and state machines; the detailed course rubric is still missing.
