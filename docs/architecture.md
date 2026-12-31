# Architecture and viva notes

Current forward plan: [CZone Web v1.2](history/roadmap-v1.2.md). The owner selected inventory/catalog first, including safe deletion of unreferenced brands/categories, then workflow polish and remaining operational/release proof. Visual Studio is an additional development path; friend sharing uses a clean source RAR/ZIP with per-machine setup and fresh local keys/data. The four application/service boundaries, database ownership, immutable confirmed orders, history and concurrency guarantees remain. This planning update does not implement new deletion routes or change the runtime.

Handover priority clarified: Visual Studio IDE is the primary eventual run/debug path for the owner and archive recipients. VS Code/PowerShell stay supported. IDE launch configuration changes process startup/debugging, not the four-service architecture; setup still provisions each recipient's own local dependencies, data and keys.

Milestone 4 part 2 adds sales reports by confirmation time, cash totals by payment time, current due for selected sales and live stock reports. Karachi boundaries and SQL timezone grouping agree. Dashboard calls these APIs with the user's existing server-held token; no SQL access was added to MVC. CSV reuses ownership/filters, caps results at 5000 rows and never decrypts phone. Each API exposes Admin-only audit metadata from its own context through shared read infrastructure. Defaults/limits and spreadsheet protection tradeoffs are in decision 0004. Milestone 4 is complete; exported telemetry, alert delivery and final operational proof remain future work.

Milestone 4 part 1 adds an owned history/receipt/payment service inside Orders. A per-order SQL transaction lock protects additional payments, and the ledger row, paid balance and audit commit together. Ownership is checked before replay; same keys compare amount/recorder/kind, including after settlement. History is paginated and phone-masked; detail is authorized and decrypts phone; receipts never decrypt it. Receipt item terms are snapshots while paid/due reflect the moment opened. History date boundaries use Karachi midnight. No new schema/dependency was needed. Reports/CSV/audit views remain in the paused second half.

The implementation baseline is [SRS v1.2](requirements/CZone_SRS_v1.2_Windows_VSCode.md). Milestone 3 extends the secured catalog with durable checkout. Progress.md records actual verification and remaining scope. Four separate Windows processes communicate over trusted HTTPS; local SQL transactions never span an HTTP call.

| Process | HTTPS URL | Responsibility | Owned database |
| --- | --- | --- | --- |
| CZone.Web | https://localhost:7100 | Razor views and API clients; no business SQL | None |
| CZone.Identity.Api | https://localhost:7101 | Staff accounts, roles, password operations and token issuance | CZoneIdentityDb |
| CZone.Inventory.Api | https://localhost:7102 | Catalog, images, stock adjustments, atomic reservations and expiry | CZoneInventoryDb |
| CZone.Orders.Api | https://localhost:7103 | Durable checkout, phone encryption, snapshots, initial payment and reconciliation | CZoneOrdersDb |

MVC calls Identity, Inventory and Orders through its API client. Orders calls Inventory with a cached machine token obtained from Identity. MVC has no SQL credentials or business DbContext. Controllers validate DTOs, services enforce rules, and each API owns its EF context. CZone.Contracts shares transport DTOs/role names only. Separate restricted SQL logins enforce ownership on one local SQL instance.

Shared source under `src/Shared` configures JSON logging, safe errors, security headers, health and OpenTelemetry. It is linked through `src/Directory.Build.targets`; it shares host behavior rather than business persistence. Trace privacy filtering removes query/SQL parameter content, and reset-link GETs are excluded. An optional OTLP endpoint exports telemetry; the scoped M3 checks passed actual checkout/background-recovery traces, changing metrics and Firing/delivered/Resolved alerts. Exact evidence and limitations are in [operations.md](operations.md). No new runtime references Computer.dll. Developer API routes, DTO discovery, role boundaries and request examples are in [api-reference.md](api-reference.md).

Liveness asks whether a process responds. MVC readiness means its host can render; each API's readiness queries an owned mapped table. Orders also fails startup if its configured phone key cannot load. These probes do not certify every table or workflow. An unavailable API does not prevent MVC from explaining the failure. Health endpoints reveal minimal status; the apps bind to localhost by default.

Identity uses supported salted password hashes and RS256 tokens. MVC stores bearer tokens in an in-memory server ticket cache behind a secure cookie reference. A restart requires browser sign-in again; signing and DPAPI-protected reset keys persist. Admin manages staff; Admin/InventoryManager mutate catalog; Cashier reads active products. APIs enforce these permissions independently of hidden UI links. See [security.md](security.md) for the bounded token-disable window, local reset mail and backup limits.

Product and lookup rows have SQL rowversions. A client sends the version it read using If-Match; a stale save fails instead of overwriting someone else's update. Adjustments use an atomic conditional SQL update, so two requests cannot both spend stock based on an old read. The actor/key uniqueness constraint and fingerprint make retries safe, while a transaction commits stock, adjustment and audit together. The real-SQL harness checks concurrent duplicate keys and competing decrements.

Images are decoded and rewritten as PNG files under private storage, rather than trusting extensions or serving arbitrary uploads from wwwroot. Persistent audits record business changes separately from diagnostic logs. Synthetic fixtures replace the unavailable original database; they are not historical sales/customer data.

## Workflow and ownership decisions

Keep database transactions inside their owning services. Orders must persist Pending intent before requesting Inventory reservation, persist Confirming before requesting commit, and reconcile unknown outcomes after restart. No SQL transaction should stay open across an HTTP call. Repeating an idempotency key must not repeat the stock/payment effect. A released reservation tombstone stops delayed requests from reserving again.

Use decimal money, authoritative snapshots, fixed discounts and `due = grandTotal - paid`. Payments are append-only. Confirmed orders cannot be edited/deleted in baseline. Cashiers see their own orders on every detail, receipt, export and payment route. Human Admin tokens still cannot call the machine-only reservation endpoints.

Machine-only reservation mutations reject human tokens, including Admin. Order routes admit Admin/Cashier and enforce ownership for detail/status/cancel. AES-256-GCM phone envelopes bind order/version/key identifiers; the persistent key ring is outside SQL/Git and DPAPI-protected. Status/UI uses masking; authorized API detail can decrypt. See [0003-durable-checkout.md](decisions/0003-durable-checkout.md) for the transaction/lease/retry choices and scoped backup proof.

Use OpenTelemetry, Jaeger, Prometheus and Grafana with a local alert receiver. Demonstrate actual tracing and fired/delivered/resolved alerts. A business dashboard and JSON logs alone cannot satisfy that requirement. OOAD models must describe these same service boundaries and state machines; the detailed course rubric is still missing.
