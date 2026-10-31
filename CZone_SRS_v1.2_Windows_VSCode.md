# CZone Software Requirements Specification

## Document control

| Field | Value |
|---|---|
| Project | CZone Distributed Inventory and Order Management System |
| Document | Software Requirements Specification |
| Version | 1.2 |
| Date | 30 October 2026 |
| Project owner | Syed Muhammad Nihal Raza (66044) |
| Named collaborator | Muhammad Affan Mirza (66019) |
| Institution | KIET |
| Primary course | Parallel and Distributed Computing theory project |
| Additional course | Object Oriented Analysis and Design (120751) |
| Development environment | Windows 11 x64, Visual Studio Code, .NET CLI, PowerShell |
| Status | Implementation baseline draft prepared from the supplied requirements and project review |
| Companion document | `CZone_Codex_Context_v1.2_Windows_VSCode.md` |

This specification defines the planned web successor to CZone, an existing C# Windows Forms and SQL Server application. The successor will use an ASP.NET Core MVC interface and three independently running C# APIs. Its purpose is to retain CZone's useful business functionality while demonstrating concurrency, security, service communication, distributed tracing, monitoring, and alerting.

This document describes required future behaviour. It does not claim that these features have already been implemented, tested, deployed, or approved by the instructor. The legacy project was inspected statically, including the compiled method bodies in `Computer.dll`; the Windows application and its database were not executed during that review.

## 1 Purpose and scope

Version 1.2 supersedes the earlier SRS for implementation. It records the owner's Windows 11 and VS Code decision, clarifies P&DC as the primary course, and adds OOAD documentation for the same implementation.

### 1.1 Intended readers

This document is for the project owner, implementing developers or coding agents, teammates, testers, and the course evaluator. The companion context file explains the conversation decisions, migration findings, and suggested execution sequence. This SRS is the authority for feature scope and acceptance criteria; later explicit instructions from the project owner take precedence.

### 1.2 Project objectives

The system shall allow authorized store staff to manage products and stock, place and inspect orders, record payments, generate reports, and administer users through a polished browser interface. Its services shall process concurrent requests without blocking on synchronous database or network operations, preserve stock correctness, enforce access permissions, protect sensitive information, and expose operational evidence.

The intended outcome is a complete academic demonstration and an inspectable portfolio project. This is a single-store system. Multiple branches, public ecommerce checkout, real payment processing, and production compliance certifications are outside the baseline.

### 1.3 Requirement origins and priority

Three kinds of decisions must remain distinct:

1. **Instructor requirements:** C#; API-based implementation; concurrency or asynchronous request handling; authentication and authorization; sensitive-data encryption; multiple communicating services; distributed tracing; real-time monitoring and alerting; a clean, polished interface.
2. **Owner decisions:** migrate CZone to ASP.NET Core MVC with Bootstrap 5.3 and custom CSS; develop on freshly reinstalled Windows 11 using VS Code and terminal commands; retain the inventory/order domain and pursue portfolio quality. P&DC is the primary implementation brief, and the same system will supply OOAD (120751) analysis and design. The named members are Syed Muhammad Nihal Raza (66044) and Muhammad Affan Mirza (66019); confirm any different P&DC roster before preparing a submission cover. The exact deadline and division of work remain unspecified.
3. **Specification defaults:** the precise service boundaries, roles, runtime version, token lifetime, data fields, stock protocol, monitoring stack, and performance thresholds below are proposed engineering decisions. They make implementation concrete and may be refined with a recorded reason while preserving all instructor requirements.

Unless marked optional, requirements using **shall** are baseline commitments in this specification. Optional extensions shall not delay completion of the instructor requirements. Numeric thresholds are acceptance targets, not measurements of the existing application.

### 1.4 Baseline functionality

- Staff authentication, role management, account disabling, password changes, and safe account recovery.
- Product, brand, and category management, product images, stock adjustments, and low-stock visibility.
- Order entry with individual order items, authoritative prices, discounts, payment recording, and printable receipts.
- Search, filtering, pagination, order history, business dashboard, and date-based reports.
- Three communicating APIs with separate database ownership.
- Correct concurrent stock reservations and durable recovery after interrupted checkout.
- Application logs, distributed traces, metrics, health checks, and operational alerts.
- Repeatable local setup, automated tests, demonstration instructions, and project documentation.

### 1.5 Optional extensions

Optional extensions include CPU-parallel image thumbnail processing, a separate reporting service, message-broker integration, external OpenID Connect login, refresh tokens, dark mode, cloud deployment, advanced analytics, barcode scanning, and a public read-only demonstration. They are not part of the minimum acceptance gate. Real payment gateways, returns and refunds, tax engines, suppliers, purchase orders, and multiple warehouses require a separately agreed scope change.

## 2 Existing system and migration constraints

### 2.1 Reviewed source

The supplied archive is `CZone 2nd cleaned for gpt upload.rar`. It contains one .NET Framework 4.7.2 Windows Forms project, Guna UI controls, report definitions, a partial SQL script, and the 19,456-byte `Computer.dll` class library. The review decoded 74 managed methods across the library's classes, including database helpers and entity properties.

The existing screens cover login, password recovery, dashboard, brands, categories, products, orders, users, and reports. The DLL contains the principal CRUD queries and entity classes. Report loading also accesses SQL through a generated TableAdapter outside that DLL.

### 2.2 Verified findings and required disposition

| Finding | Required disposition |
|---|---|
| `IsValidNamePass` concatenates username and password into SQL. | Replace with parameterized user lookup and a supported password verifier. |
| `AddUser` and `ChangeUser` write the supplied password directly; `ForgotPassword` retrieves it. | Use salted password hashes and token-based reset. Never reveal an existing password. |
| Database helpers execute synchronous ADO.NET calls. | Implement asynchronous database operations in the new APIs. |
| Helpers accept `DataGridView` and `ComboBox` and show `MessageBox` dialogs. | Separate domain/data logic from presentation; APIs exchange DTOs and structured errors. |
| `SaveOrder` inserts only an order summary, with no item writes or stock deduction in the reviewed code. | Introduce persisted order items and Inventory-owned stock reservations. |
| `ChangeOrder` binds `@GrandTotal` but omits `Grand_Total` from its SQL update. | Calculate totals centrally and enforce the new order lifecycle. |
| `Count` can return before its connection is closed. | Dispose connections/contexts reliably and remove early-return resource leaks. |
| The due calculation uses paid minus total and does not correctly incorporate the discounted balance. | Use the financial rules in Section 7. |
| The SQL script mixes `Order_Id` and `Orders_Id`, lacks several table definitions, and makes customer number unique on Orders. | Create complete migrations; permit repeated customer purchases; inspect any live schema before importing. |

These findings describe the supplied artifacts. Undocumented database triggers, omitted source, or a different live schema were not available for verification. The implementer shall recheck the archive before editing and record discrepancies.

### 2.3 Migration rules

The original archive shall remain intact as a reference. The new implementation shall be created in a separate source directory or repository branch. The new web application shall not reference `Computer.dll`, Guna UI, Windows Forms, or the legacy report viewer as runtime dependencies.

Business concepts and suitable query logic may be adapted. Screens shall be rebuilt as Razor views. Database changes shall be defined by versioned migrations. Sample data shall be synthetic. Importing an existing database is optional and must use a dry-run mapping report and a backup; the supplied SQL script shall not be run blindly against an existing database.

## 3 Users and permissions

### 3.1 Roles

| Capability | Admin | Inventory Manager | Cashier |
|---|---|---|---|
| Sign in and manage own password | Yes | Yes | Yes |
| Browse active products and available stock | Yes | Yes | Yes |
| Create or edit products, brands, and categories | Yes | Yes | No |
| Adjust physical stock with a reason | Yes | Yes | No |
| Place orders | Yes | No | Yes |
| View orders and print receipts | All orders | No | Own orders |
| Record additional cash payments | All orders | No | Own orders |
| View sales and revenue reports | Store-wide | No | Own sales summary |
| View stock reports | Yes | Yes | No |
| Manage accounts, roles, and account status | Yes | No | No |
| View application audit records | Yes | No | No |
| Access full operations dashboards | Authorized evaluator/operator | No | No |

Admin includes the union of staff permissions. Order ownership means the authenticated user identified by the order's server-set `CreatedByUserId`; the client shall not choose that field. Permissions shall be enforced on APIs, including detail, export, receipt, and payment routes. Hiding menu items is a usability measure, not an authorization boundary.

The Orders service has a separate machine identity for Inventory reservation operations. It is not a human role and shall not grant access to user administration or unrelated product mutations.

### 3.2 Actors outside the application

An evaluator or developer can run the test harness and inspect protected monitoring tools. A test mail sink receives password-reset messages in local development. A production email provider and public deployment are optional integrations.

## 4 Architecture and technology baseline

### 4.1 Application boundaries

| Component | Responsibility | Owned persistence |
|---|---|---|
| `CZone.Web` | ASP.NET Core MVC views, browser sessions, UI validation, authenticated API calls | No direct access to business databases; local server session cache |
| `CZone.Identity.Api` | Accounts, roles, password operations, user and service token issuance | `CZoneIdentityDb` |
| `CZone.Inventory.Api` | Catalog, images, stock, stock adjustments, reservations and expiry | `CZoneInventoryDb` and an image storage volume |
| `CZone.Orders.Api` | Orders, item snapshots, payments, financial calculations, reconciliation, sales reports | `CZoneOrdersDb` |
| Observability tools | Trace storage, metrics, dashboards, and alert evaluation | Tool-specific local volumes as needed |

One SQL Server instance may host the three databases during development. Each API shall use credentials restricted to its own database. Cross-service database queries and cross-database foreign keys are prohibited. Shared contracts or observability configuration are allowed; a shared business database context is not.

### 4.2 Architecture requirements

- **ARCH-01:** The solution shall contain a separately runnable MVC application and three separately runnable Web API projects. Each API shall have its own configuration, process, health endpoints, and deployment artifact.
- **ARCH-02:** All business operations initiated by MVC shall use API contracts, including reports and dashboard queries. MVC shall not execute SQL against service databases.
- **ARCH-03:** Orders shall communicate with Inventory over HTTP for reservations and stock completion. A visible trace of this interaction is a required demonstration.
- **ARCH-04:** Each service shall own its data and migrations. Other services shall store identifiers or snapshots and access live remote information through APIs.
- **ARCH-05:** Controllers shall delegate business rules to application/domain services. Persistence, DTO mapping, and UI code shall remain separated without unnecessary project fragmentation.
- **ARCH-06:** Local deployments may run all processes on one machine. That arrangement shall be described as a local simulation of a distributed architecture, not evidence of multiple physical hosts.
- **ARCH-07:** Service URLs, secrets, storage paths, and telemetry destinations shall be configurable. Shared request-wide mutable state and static shared database contexts are prohibited.

### 4.3 Proposed stack and compatibility

The default is ASP.NET Core MVC and Web API on **.NET 10 LTS**, EF Core with SQL Server, Bootstrap 5.3 with custom CSS, Bootstrap Icons, and small amounts of JavaScript for interactions. Exact compatible patch versions shall be checked and pinned at implementation time. Use an HTML print stylesheet for receipts; PDF download can follow after printing works.

Use OpenTelemetry instrumentation with an OTLP trace exporter, Jaeger for traces, Prometheus for metrics, and Grafana for dashboards and alert rules. Structured logging may use built-in `ILogger` with JSON output. A separate log search product is optional.

The primary development environment is **Windows 11 x64 with Visual Studio Code, Microsoft's C# Dev Kit, the .NET 10 SDK, and PowerShell**. Visual Studio IDE is not a prerequisite. Use the latest supported .NET 10 SDK patch available during setup, inspect `dotnet --info` and `dotnet --list-sdks`, and pin the chosen SDK in `global.json`. Install the SDK rather than only a runtime. Do not downgrade the target framework to accommodate an unused older IDE. See R1, R2, and R15.

For initial development, run the four .NET applications natively on Windows and use **SQL Server 2025 Standard Developer edition** with three service-owned databases on one local instance. Developer edition is for non-production development/testing. SSMS is a separate database administration tool; installing SSMS alone does not install the database engine. A compatible existing SQL Server 2022 Developer instance may also be used with a recorded decision. Avoid requiring both native and containerized SQL Server simultaneously.

Use Docker Desktop with its WSL 2 backend and Linux containers for the observability tools, local mail sink, and local alert receiver. Docker/WSL may be set up after the initial .NET/database smoke test, but the full course demonstration still requires working traces, monitoring, and alerts. A documented Compose profile may optionally run SQL Server in a container instead of the native instance. A separate user-installed Ubuntu distribution is not required just to use Docker Desktop's backend. Application development remains in Windows PowerShell by default.

The companion context contains the installation order, official links, and verification commands. JavaScript package managers, Sass, Visual Studio workloads, IIS, and .NET Framework developer packs are not baseline prerequisites for the new web implementation. NuGet packages and EF tools shall be restored from repository-managed versions rather than installed arbitrarily by the owner.

## 5 Functional requirements

### 5.1 Accounts and access

- **IAM-01:** A staff user shall sign in with a username and password. Invalid username/password combinations shall produce a generic error without disclosing which value was wrong.
- **IAM-02:** Identity shall store passwords through ASP.NET Core Identity's supported salted password hasher. Passwords shall never appear in API responses, grids, logs, or recovery messages.
- **IAM-03:** Identity shall issue signed JWT access tokens containing an immutable subject identifier, token identifier, issuer, audience, expiry, token kind, and authorized roles or machine scopes. Every protected API shall validate these properties and the signature.
- **IAM-04:** Admin shall create users, assign the three defined roles, disable accounts, and initiate password resets. Public registration is outside baseline. The last active Admin shall not be disabled or demoted.
- **IAM-05:** An authenticated user shall change their password after providing the current password. A reset flow shall accept a time-limited, single-use token sent through the configured email channel. Reset requests shall return a generic acknowledgement for both known and unknown accounts.
- **IAM-06:** The local reset demonstration shall use a development mail sink. A reset link shall never be returned by the public reset-request API. Reset tokens shall expire after 15 minutes by default and become unusable after successful redemption.
- **IAM-07:** Login shall apply per-account lockout and rate limiting. Proposed defaults are five failed attempts within 15 minutes followed by a 15-minute lockout, with a separately configurable per-IP request limit. Responses shall avoid account enumeration.
- **IAM-08:** Logout shall remove the MVC session and its cached API tokens. Baseline user access tokens shall expire after 10 minutes; refresh tokens are optional. A copied JWT can remain valid until expiry. Disabling an account or changing a role/password shall stop new token issuance; the maximum remaining access window is token lifetime plus configured clock skew, at most 30 seconds. Immediate revocation requires a separately implemented revocation check and shall not be claimed otherwise.
- **IAM-09:** Demo accounts shall be created through an explicit local seeding command. Credentials shall come from local configuration and shall not be embedded in the repository or production initialization.

### 5.2 Catalog and stock

- **CAT-01:** Authorized staff shall create, view, update, and deactivate brands and categories. Names shall be trimmed, length-limited, and unique under a documented case-insensitive normalization.
- **CAT-02:** Authorized staff shall create products with a unique SKU, name, optional description, brand, category, positive unit price, active status, and nonnegative integer reorder threshold. Product names need not be unique; SKU is the stable business identifier.
- **CAT-03:** Product lists shall support search by SKU/name, brand/category/status filters, sorting, and server-side pagination. The default page size is 20 and the maximum is 100.
- **CAT-04:** Product availability shall be derived from active status and `OnHand - Reserved`. Low stock means available quantity at or below the configured reorder threshold, not an arbitrary manually selected availability label.
- **CAT-05:** Product creation may specify initial stock. Later changes to physical quantity shall use an audited stock-adjustment operation with a signed quantity delta and nonempty reason. An adjustment shall not make `OnHand` negative or lower than `Reserved`.
- **CAT-06:** Product and catalog edits shall detect conflicting updates using a version token such as SQL Server `rowversion` exposed as an ETag. A stale edit shall return a conflict/precondition response and the UI shall offer reload rather than overwrite silently.
- **CAT-07:** Authorized users shall upload or replace one product image. Proposed limits are JPEG/PNG/WebP, 5 MiB, and 16 megapixels decoded size. The server shall validate actual file content, use generated storage names, reject executable/SVG uploads, and remove abandoned temporary files. A safe placeholder shall be available.
- **CAT-08:** Deactivation shall preserve historical order references. Products with active reservations shall not be destructively deleted. Deactivating a product or its brand/category shall block new reservations; existing reservations retain their captured terms until completion or expiry. Existing SKU and order snapshots remain stable.

### 5.3 Order entry and lifecycle

- **ORD-01:** Cashier and Admin shall create an order containing a customer name, customer phone, one or more product identifiers with positive integer quantities, a fixed-amount discount, an initial payment amount, and an expected grand total for price-change detection.
- **ORD-02:** The server shall combine duplicate product lines, enforce a maximum of 100 distinct lines, retrieve authoritative product prices, and calculate all totals. It shall never accept browser-supplied prices or totals as authoritative.
- **ORD-03:** Every accepted checkout shall have a stable order ID and persisted request fingerprint before any stock mutation is attempted. Checkout shall require an idempotency key scoped to the authenticated user and operation.
- **ORD-04:** Every confirmed order shall have persisted item snapshots containing product ID, SKU, product name, quantity, unit price, and line total. Later product edits shall not alter historical orders or receipts.
- **ORD-05:** The system shall support `Pending`, `Confirming`, `Confirmed`, `Failed`, and `Cancelled` order states with the transitions defined in Section 8. Processing state and payment state shall be independent.
- **ORD-06:** Checkout shall reserve all requested stock atomically in Inventory. If any item is inactive, invalid, or insufficient, the reservation transaction shall not leave partial reservations.
- **ORD-07:** The same checkout key and equivalent payload shall return the same order without duplicating stock changes or payments. Reusing a key with a different payload shall return `409 IDEMPOTENCY_CONFLICT`.
- **ORD-08:** If authoritative pricing differs from `expectedGrandTotal`, checkout shall release any active reservation, terminate with `PRICE_CHANGED`, and require a fresh confirmed request and key. A client-supplied expected total is a user-experience check, not a pricing authority.
- **ORD-09:** Confirmed orders shall be immutable commercial records. Baseline shall allow cancellation only while Pending and before commit intent is persisted. Confirmed-order deletion, product-line editing, returns, refunds, and restocking from cancellation are outside baseline.
- **ORD-10:** Authorized users shall view permitted orders with order-number, status, payment-status, date, and ownership filters. A list response shall omit full customer phone data. Direct object identifiers shall not bypass ownership checks.
- **ORD-11:** The system shall record initial payment only when an order becomes Confirmed. Later positive cash-payment entries shall require idempotency keys and an atomic remaining-balance check. Overpayment and duplicate payment effects shall be rejected.
- **ORD-12:** Authorized users shall print a receipt for a Confirmed order showing a unique order number, local date/time, cashier, customer name, masked phone, item snapshots, discount, grand total, paid amount, and balance. Currency shall be clearly labelled PKR.
- **ORD-13:** When a downstream result is uncertain, checkout shall return `202 Accepted` with a status URL and the stable order ID. The UI shall show pending status and poll that URL; it shall not display success or tell the user to create a second order.

### 5.4 Dashboard and reports

- **REP-01:** Dashboard figures shall be derived from persisted data and respect the user's role and order ownership. Admin shall see store-wide sales figures; Cashier shall see their own sales; Inventory Manager shall see stock information.
- **REP-02:** Sales reporting shall provide Confirmed order count, sales total, payments recorded, outstanding balance, recent orders, and daily sales for a selected period. Sales value and cash collected shall be labelled separately.
- **REP-03:** Stock reports shall show active products, available quantity, reserved quantity, reorder threshold, and low-stock status. Displayed stock shall have a last-updated indicator when cached.
- **REP-04:** Date filters shall use inclusive start and end dates in the configured business timezone, Asia/Karachi by default. The API shall convert them to an inclusive UTC lower bound and exclusive UTC upper bound. Invalid ranges shall be rejected.
- **REP-05:** Authorized users shall export filtered sales or stock results to CSV and access print-friendly views. Exports shall preserve access filtering, mask customer phone values, escape spreadsheet formula prefixes, and use a documented row/range limit. Larger background exports are optional.

### 5.5 Audit records

- **AUD-01:** Each service shall record meaningful business mutations with UTC timestamp, actor ID or machine subject, action, entity ID, outcome, and trace ID. Required events include account/role changes, stock adjustments, reservation transitions, order transitions, and payment recording.
- **AUD-02:** Audit records shall exclude passwords, tokens, encryption keys, reset links, and plaintext customer phone data. Admin may inspect records through authorized service endpoints; cashiers shall not have a general audit endpoint.
- **AUD-03:** An audit record associated with a local database mutation shall be committed in the same transaction where practical. Operational logging failure shall not change a committed order into an uncommitted one. The system shall not describe ordinary database audit rows as tamper-proof.

## 6 Interface and user experience

### 6.1 Visual direction

Use a light neutral background, white content panels, dark readable text, and one restrained blue accent. Keep typography, spacing, border radii, icons, button hierarchy, and error presentation consistent. A compact sidebar, clear page title, and visible signed-in user/role provide navigation context. A chart is useful only when it communicates actual data.

Bootstrap supplies the responsive grid, form/table styling, and interactive components. Use Bootstrap Icons consistently and a small `site.css` loaded after Bootstrap to establish CZone's colours, typography, spacing, sidebar, cards, and print styles. Use CSS custom properties and ordinary CSS; Sass is optional. The final interface shall be deliberately styled beyond the starter template. Dialog behaviour, focus management, and keyboard access still require implementation and testing.

### 6.2 UI requirements

- **UI-01:** A shared Razor layout shall define navigation, header, content width, notices, and responsive behaviour. Repeated form fields, badges, pagination, and table actions shall use reusable partials or components.
- **UI-02:** Baseline pages shall include sign in, password recovery/reset, role-specific dashboard, product list/detail/edit, brand/category management, stock adjustment, order creation, order history/detail/receipt, reports, own account, and Admin user management.
- **UI-03:** The order page shall provide product search, availability, quantity adjustment, duplicate-line merging, cart removal, customer fields, discount/payment inputs, and a visible running summary. The server shall recalculate before acceptance.
- **UI-04:** All data screens shall include loading, empty, error, success, and permission-denied states. API unavailability shall present an actionable retry message and reference/trace ID where safe; it shall not show fabricated data.
- **UI-05:** Buttons shall have clear action labels and appropriate disabled/submitting states. Double-clicking Save shall reuse the same pending idempotency key. The browser shall preserve entered values after validation errors.
- **UI-06:** Forms shall have persistent labels, inline validation messages, an error summary where useful, logical tab order, and visible focus. Dialogs shall support keyboard operation and restore focus after closing.
- **UI-07:** Key workflows shall remain usable at viewport widths of 390, 768, and 1366 pixels. Tables may scroll inside their container; the whole page shall not overflow horizontally. Navigation shall collapse on small screens.
- **UI-08:** Normal text shall target at least 4.5:1 contrast, and large text at least 3:1. Status shall not rely only on colour. Interactive controls shall have adequate touch spacing; no claim of formal accessibility certification is implied.
- **UI-09:** Serve pinned Bootstrap 5.3 CSS, `bootstrap.bundle.min.js` (including Popper), Bootstrap Icons assets, and custom `site.css` locally from `wwwroot`, referenced once through the shared Razor layout. Preserve third-party licences and document exact versions and the vendoring/restoration procedure. The baseline shall require no Node/npm, Sass compilation, CSS watcher, or external CDN at runtime. Use Bootstrap 5 `data-bs-*` attributes and avoid duplicate framework scripts. Existing MVC form-validation scripts may remain where used; Bootstrap itself does not require jQuery.
- **UI-10:** Dashboard and order-entry layouts shall be reviewed first and used as the visual baseline. Final screenshots shall come from the running application and show both populated and empty/error states where relevant.

## 7 Data requirements and business rules

### 7.1 Ownership and core entities

| Owner | Entity | Core fields and constraints |
|---|---|---|
| Identity | User | ID, normalized username/email, password hash, active flag, lockout metadata, timestamps |
| Identity | Role and UserRole | Admin, InventoryManager, Cashier; validated membership |
| Identity | ServiceClient | Client ID, hashed or otherwise protected credential verifier, permitted scopes, active flag |
| Inventory | Brand and Category | ID, normalized unique name, active flag, version |
| Inventory | Product | ID, unique SKU, name, description, BrandId, CategoryId, price, OnHand, Reserved, reorder threshold, image key, active flag, version |
| Inventory | StockAdjustment | ID, ProductId, delta, reason, actor, UTC timestamp, idempotency key |
| Inventory | Reservation | OrderId as unique business key, request fingerprint, state, expiry, UTC transition times |
| Inventory | ReservationItem | ReservationId, ProductId, quantity, captured SKU/name/unit price |
| Orders | Order | ID, unique order number, creator, customer name, encrypted phone envelope, processing state, totals, currency, timestamps, idempotency key, request fingerprint, workflow intent, failure code, version |
| Orders | OrderItem | OrderId, ProductId reference, captured SKU/name/unit price, quantity, line total |
| Orders | Payment | ID, OrderId, amount, cash method, recorder, time, idempotency key |
| Each API | AuditEvent | ID, actor, action, entity, outcome, trace ID, timestamp, redacted details |

References across databases are logical identifiers, not database foreign keys. Local relationships shall have appropriate foreign keys and indexes. New IDs may be GUIDs; a separate unique readable order number shall be generated without using an unsafe `MAX + 1` query.

### 7.2 Financial and inventory rules

1. Currency is PKR for baseline. Money uses C# `decimal` and SQL `decimal(18,2)`, never binary floating point. Apply documented rounding to two decimal places using `MidpointRounding.AwayFromZero` where rounding is necessary.
2. Quantity is a positive integer per order line. Stock and reserved quantities are nonnegative integers.
3. `LineTotal = Quantity × AuthoritativeUnitPrice`.
4. `Subtotal = Sum(LineTotal)`.
5. `GrandTotal = Subtotal - DiscountAmount`; require `0 <= DiscountAmount <= Subtotal`.
6. `PaidAmount = Sum(CommittedPaymentAmounts)` and `DueAmount = GrandTotal - PaidAmount`; require `0 <= PaidAmount <= GrandTotal`.
7. An order with zero grand total has zero balance and payment status Paid. Otherwise status is Unpaid when paid is zero, PartiallyPaid when between zero and grand total, and Paid when equal to grand total.
8. `Available = OnHand - Reserved`. Maintain `0 <= Reserved <= OnHand` in every committed transaction.
9. A reservation reduces availability by increasing Reserved; commit decreases both OnHand and Reserved; release/expiry decreases Reserved only. Every effect is applied at most once per reservation transition.
10. Dates and workflow deadlines are stored as UTC timestamps. UI and business date filters use the configured timezone.
11. Confirmed order prices and item names are snapshots. Catalog changes shall not rewrite them.
12. Customer phone shall not have a uniqueness constraint on Orders. One customer may place many orders. Proposed input normalization supports Pakistani local mobile numbers and equivalent international form; validation rules shall be documented and tested.
13. Customer name shall be 1 to 150 characters after trimming. Product name maximum is 150; SKU maximum is 50; description maximum is 2,000; a stock-adjustment reason is 5 to 500. API validation shall also enforce numeric bounds matching SQL storage limits.
14. Customer name is access-controlled but not encrypted by this baseline. Full phone is encrypted and accessible only on an authorized order-detail response. Lists, exports, logs, and receipts use masking. Broader personal-data encryption is an optional scope extension.

## 8 Concurrency and distributed checkout

### 8.1 Required implementation behaviour

- **CON-01:** API database and HTTP paths shall use asynchronous APIs end to end and propagate cancellation/timeouts where appropriate. `.Result`, `.Wait()`, blocking sleeps, and `Task.Run` wrappers around synchronous SQL shall not be used in request paths.
- **CON-02:** Each request/workflow operation shall use its own scoped database context/connection. Concurrent operations shall not share an EF Core context. A process-local `lock` shall not be the sole protection for stock shared across service instances.
- **CON-03:** Inventory shall reserve all cart items in one local transaction using atomic conditional updates or an equivalent demonstrated locking strategy. Products shall be processed in a deterministic order to reduce deadlock risk. Insufficient stock on any line rolls back all line reservations.
- **CON-04:** Order, reservation, stock-adjustment, and payment idempotency shall be backed by persistent unique constraints and transactional checks. In-memory duplicate detection alone is insufficient.
- **CON-05:** Orders shall persist workflow progress and retryable intent. A background reconciliation process shall recover unfinished checkout after a process restart without relying on an in-memory queue.
- **CON-06:** Retries shall be bounded, use backoff/jitter, and apply only to safe reads or explicitly idempotent mutations. A network timeout shall not be interpreted as proof that the remote operation did not commit.
- **CON-07:** A C# load/concurrency harness shall demonstrate simultaneous API requests and stock correctness. Asynchronous I/O shall be described as concurrency; CPU parallel speedup shall be claimed only if an actual parallel workload is implemented and measured.

### 8.2 Order state transitions

| Current state | Allowed next states | Conditions |
|---|---|---|
| Pending | Confirming | Valid authoritative snapshots and totals persisted; reservation active; commit intent recorded |
| Pending | Failed | Validation, stock, price, or reservation-expiry failure; no unresolved committed reservation |
| Pending | Cancelled | Cancellation wins an atomic transition before Confirming; release an active reservation or persist release intent |
| Confirming | Confirmed | Inventory reports Committed; order items, totals, and initial payment finalized locally |
| Confirming | Failed | Inventory definitively reports Released or Expired, or a nonretryable failure proves commit did not happen |
| Confirmed | None in baseline | Additional payment entries are allowed without editing order contents |
| Failed or Cancelled | None | A fresh checkout uses a fresh idempotency key and order ID |

`Confirming` is an intentional durable commitment boundary. Do not mark a Confirming order Failed solely because an Inventory call timed out. Reconcile the remote reservation state first. Cancellation and the transition to Confirming shall compete through a database conditional update so they cannot both win.

### 8.3 Reservation transitions

| Current state | Allowed next states | Stock effect |
|---|---|---|
| Absent | Active | Increase Reserved for all requested products atomically |
| Absent | Released | Create a cancellation tombstone with no stock effect, preventing a delayed reserve from creating a new reservation |
| Active | Committed | Decrease OnHand and Reserved atomically |
| Active | Released | Decrease Reserved once |
| Active | Expired | Decrease Reserved once after expiry |
| Committed, Released, Expired | Same state only | Idempotent replay returns stored outcome; no additional stock effect |

A commit is allowed only while Active and before expiry, according to the same authoritative clock/check used by the Inventory transaction. Release shall not undo Committed stock. A late reserve for an existing Released/Expired reservation shall not recreate it. Keep terminal reservation records for the lifetime of the corresponding order in the classroom baseline.

### 8.4 Checkout sequence

1. Authenticate and authorize the user. Validate shape and required fields. Persist a Pending order with creator, encrypted phone, request cart, requested discount/payment, expected total, idempotency key, and fingerprint. Duplicate requests resolve to the existing record.
2. Request an idempotent Inventory reservation keyed by OrderId. Inventory checks active status and available quantities and captures price/name/SKU snapshots in its transaction.
3. Persist the returned snapshots and server-calculated totals in Orders. If pricing or financial validation fails, persist failure/release intent and release the reservation idempotently. Do not attempt a commit.
4. Atomically move Pending to Confirming and persist commit intent. This must occur before the remote commit call. If cancellation already won, execute release instead.
5. Request Inventory commit for the same reservation. Repeated requests return the existing terminal outcome. After a lost response, query reservation status rather than issuing a different reservation.
6. When Inventory is Committed, finalize Confirmed state and initial payment in one Orders transaction. A restart between Inventory commit and this transaction is repaired by reconciliation.
7. Return `201 Created` if confirmation completed within the request budget, or `202 Accepted` with a Location/status URL while durable work is unfinished. An initial terminal validation/stock conflict returns its documented error; later replay of an existing order returns its current representation.

The baseline uses local database transactions plus a persistent application workflow. It shall not claim one atomic transaction across both databases, global exactly-once delivery, or a production-complete saga platform.

### 8.5 Recovery defaults

Proposed defaults are a 120-second reservation lifetime, a 5-second reconciliation/expiry scan, a 3-second downstream request timeout, and at most three immediate attempts per workflow pass. Use a lease/version check when multiple workers may pick the same order. Persist attempt counts and last safe error; do not hold a database transaction open during HTTP calls.

The browser-facing checkout wait budget is separate from a worker's downstream timeout. Return a persisted `202` response within the 2-second acceptance target if completion is still pending. Database-backed workers shall own continued processing; do not leave untracked fire-and-forget tasks using a disposed request scope. A synchronous fast path may complete initial processing within the budget, with reconciliation recovering any interruption. Preserve originating trace context for linked background spans and demonstrate the initial HTTP service interaction as required by OBS-03.

After dependencies recover, reconciliation should resolve reachable unfinished work within 30 seconds. Terminal orders with unresolved release intent must still be scanned until Inventory acknowledges release or expiry. Pending transactions with uncertain outcomes remain visible and diagnosable. Cancellation of an HTTP request must not erase persisted workflow intent.

## 9 API contracts

### 9.1 Common conventions

All application APIs shall use versioned routes under `/api/v1`, JSON DTOs, documented validation, and HTTPS. Internal reservation routes are also authenticated. OpenAPI definitions shall describe request/response models, authentication, status codes, and idempotency requirements. Anonymous documentation exposure outside development requires an explicit deployment choice.

Use `application/problem+json` for errors, including `status`, safe `title/detail`, stable `code`, `traceId`, and optional field errors. Never return SQL text, stack traces, tokens, or decrypted sensitive fields in errors. Return `401` for missing/invalid authentication and `403` for authenticated requests without permission. Ownership-protected order routes may consistently return `404` to avoid revealing existence.

### 9.2 Endpoint baseline

| Owner | Method and route | Purpose and access |
|---|---|---|
| Identity | `POST /api/v1/auth/login` | Validate credentials and issue user access token |
| Identity | `GET /api/v1/auth/me` | Return safe current-user profile |
| Identity | `POST /api/v1/auth/change-password` | Change own password |
| Identity | `POST /api/v1/auth/forgot-password` | Generic reset acknowledgement |
| Identity | `POST /api/v1/auth/reset-password` | Redeem reset token |
| Identity | `POST /api/v1/auth/service-token` | Machine authentication; issue Inventory-limited service token |
| Identity | `GET, POST /api/v1/users` | Admin list/create |
| Identity | `PATCH /api/v1/users/{id}` | Admin role/active-state changes |
| Inventory | `GET, POST /api/v1/products` | Authorized list; Admin/InventoryManager create |
| Inventory | `GET, PUT /api/v1/products/{id}` | Detail; version-protected edit/deactivation |
| Inventory | `POST /api/v1/products/{id}/image` | Validated multipart image upload |
| Inventory | `GET /api/v1/products/{id}/image` | Authorized image read or safe placeholder |
| Inventory | `POST /api/v1/products/{id}/stock-adjustments` | Authorized audited adjustment with idempotency key |
| Inventory | `GET, POST /api/v1/brands` and `/categories` | Catalog list/create |
| Inventory | `PUT /api/v1/brands/{id}` and `/categories/{id}` | Version-protected edit/deactivation |
| Inventory | `PUT /api/v1/internal/reservations/{orderId}` | Machine-only idempotent reserve with item quantities |
| Inventory | `GET /api/v1/internal/reservations/{orderId}` | Machine-only reservation outcome lookup |
| Inventory | `PUT /api/v1/internal/reservations/{orderId}/commit` | Machine-only idempotent commit |
| Inventory | `PUT /api/v1/internal/reservations/{orderId}/release` | Machine-only idempotent release/tombstone |
| Orders | `POST /api/v1/orders` | Authorized idempotent checkout |
| Orders | `GET /api/v1/orders` | Filtered list constrained by ownership |
| Orders | `GET /api/v1/orders/{id}` | Authorized details/status; controlled full-phone access |
| Orders | `POST /api/v1/orders/{id}/cancel` | Idempotent cancellation of eligible Pending order |
| Orders | `POST /api/v1/orders/{id}/payments` | Idempotent additional cash payment |
| Orders | `GET /api/v1/orders/{id}/receipt` | Authorized immutable receipt DTO |
| Orders | `GET /api/v1/reports/sales` | Authorized daily aggregates and sales summary |
| Orders | `GET /api/v1/reports/sales/export` | Authorized limited CSV export |
| Inventory | `GET /api/v1/reports/stock` and `/stock/export` | Authorized stock report and CSV |
| Each API | `GET /api/v1/audit` | Admin-filtered audit records |
| Each process | `GET /health/live`, `/health/ready` | Minimal health status; details restricted |
| Instrumented processes | `GET /metrics` | Prometheus scrape on a restricted operations interface |

The MVC application composes dashboard information from the existing reporting/list APIs. A dashboard-specific aggregate endpoint may be added without creating a fourth service. Image bytes shall be streamed, not embedded into every product-list response.

### 9.3 Checkout request example

```http
POST /api/v1/orders
Authorization: Bearer <user-access-token>
Idempotency-Key: <client-generated-uuid>
Content-Type: application/json
```

```json
{
  "customerName": "Demo Customer",
  "customerPhone": "+923001234567",
  "items": [
    { "productId": "11111111-1111-1111-1111-111111111111", "quantity": 2 }
  ],
  "discountAmount": 500.00,
  "initialPaidAmount": 3000.00,
  "expectedGrandTotal": 3500.00
}
```

The UUID and customer details above are illustrative test values. The actual total depends on Inventory's authoritative prices. `CreatedByUserId`, order number, item unit prices, processing status, and final financial fields are server-generated.

### 9.4 Errors and concurrency responses

| Response | Examples |
|---|---|
| 400 | `VALIDATION_FAILED`, malformed key or date range |
| 401 | Missing, expired, invalid-signature, issuer, or audience token |
| 403 | `FORBIDDEN`, wrong role/token kind/scope |
| 404 | Unknown or nonvisible resource |
| 409 | `INSUFFICIENT_STOCK`, `PRICE_CHANGED`, `IDEMPOTENCY_CONFLICT`, `INVALID_ORDER_STATE`, duplicate SKU, `OVERPAYMENT` |
| 412 | `VERSION_CONFLICT` for stale `If-Match` |
| 413 or 415 | Upload size or file-type rejection |
| 429 | Login or request throttling with an appropriate retry indication |
| 503 | Dependency unavailable before work can be durably accepted |

Once checkout is durably accepted, a transient failure normally produces a Pending/Confirming resource and `202`, not an ambiguous instruction to submit another order. Bound and validate idempotency keys. Hash a canonical normalized request fingerprint; never persist plaintext phone data in the fingerprint material or diagnostic logs. Retain checkout keys with the order and payment keys with payments.

## 10 Security requirements

- **SEC-01:** APIs shall validate signed JWTs with an explicit algorithm allowlist, issuer, audience, lifetime, and signature. Tokens shall not contain customer phone data, passwords, or encryption keys. A signed JWT does not encrypt its claims.
- **SEC-02:** Use ASP.NET Core Identity for account/password management and an explicit JWT issuer/validator or a standards-based identity provider. Identity's built-in proprietary bearer tokens shall not be labelled JWTs. The local issuer is an academic authentication component, not a claim of full OAuth/OIDC implementation.
- **SEC-03:** Proposed signing is RS256 with a generated private key held only by Identity and public verification keys available to APIs. Keys shall survive ordinary restarts and be excluded from source control. Unknown or missing keys shall fail securely. Production key rotation is a documented extension.
- **SEC-04:** MVC shall use a Secure, HttpOnly, SameSite cookie containing a protected session reference. API tokens shall remain server-side and never be placed in localStorage, rendered HTML, URLs, or JavaScript-readable cookies. The single-instance baseline may use an in-memory server cache with absolute expiry matching token expiry; restart requires login again. MVC data-protection keys shall be persisted and protected.
- **SEC-05:** State-changing MVC forms shall validate antiforgery tokens. Razor output shall be encoded. The application shall avoid untrusted raw HTML and shall apply appropriate security headers. Direct browser-to-API cross-origin calls are outside the baseline; do not enable permissive credentialed CORS.
- **SEC-06:** Full customer phone values shall be encrypted in Orders persistence with AES-256-GCM through platform cryptography. Store ciphertext, a fresh 12-byte nonce, 16-byte tag, key identifier, and format version. Bind encryption to the order ID/version using authenticated additional data. Never reuse a nonce with the same key or store the key beside ciphertext in the database.
- **SEC-07:** Encryption/signing keys, service credentials, and database passwords shall come from local secrets/configuration or a secret store, never tracked files. Missing encryption keys shall not trigger silent regeneration that makes existing data unreadable. Document key backup and restore; key rotation must retain old keys while old ciphertext exists.
- **SEC-08:** The Orders machine token shall have `token_kind=service`, a stable Orders subject, and only reservation scopes. Human tokens shall have `token_kind=user`. Internal reservation endpoints shall reject human tokens, including Admin tokens, and public staff endpoints shall reject machine tokens. Machine identity shall be checked in addition to network location.
- **SEC-09:** All SQL access shall use EF parameterization or explicit parameters. Input validation, DTO allowlists, upload limits, and output redaction shall be enforced server-side. API mass assignment of role, stock counters, creator ID, price, or order state shall be prohibited.
- **SEC-10:** Browser and service communication shall use HTTPS in the accepted demonstration, with trusted local certificates or documented internal TLS termination. Do not disable certificate validation to make calls succeed. Keep database and operations ports private/local unless explicitly configured otherwise.
- **SEC-11:** Application/SQL logs and telemetry shall not capture request bodies containing credentials or customer information. Avoid recording raw SQL parameter values. Access to Jaeger, Grafana, Prometheus, the mail sink, and diagnostics shall be restricted.

A common logical audience such as `czone-api` is acceptable for this small system if token-kind and scope policies enforce the separation above. The final audience/issuer scheme shall be documented consistently in all services and tested with intentionally wrong values.

## 11 Logging monitoring and tracing

- **OBS-01:** MVC and all APIs shall emit structured logs containing UTC time, severity, service name, event ID, safe message, and trace/span identifiers where available. Domain audit records and diagnostic logs shall remain conceptually distinct.
- **OBS-02:** Every instrumented application shall configure a unique `service.name`. Incoming ASP.NET requests, outbound `HttpClient` calls, and relevant database calls shall be instrumented through OpenTelemetry.
- **OBS-03:** W3C trace context shall propagate across MVC, Orders, and Inventory. An initial checkout trace shall show the actual HTTP call across both APIs, including duration and status. Background recovery shall use a new span/trace with a link to persisted originating context where supported; it shall not leave an original span open indefinitely.
- **OBS-04:** Prometheus shall collect request counts, request duration distributions, response status groups, process/runtime metrics, and selected domain counters such as successful reservations, stock conflicts, and unresolved checkout work. Labels shall avoid customer names, order IDs, user IDs, and raw URLs with identifiers.
- **OBS-05:** Grafana shall show per-service request rate, p50/p95 latency, unexpected error rate, scrape availability, dependency readiness, and checkout outcomes. Use approximately 5-second collection and 5-to-10-second refresh intervals for the local demo.
- **OBS-06:** Configure and prove alerts for a service unavailable for 30 seconds, required database readiness failing for 30 seconds, unexpected 5xx rate above 5 percent for 2 minutes with adequate traffic, and p95 latency above 2 seconds for 2 minutes with adequate samples. These are tunable demo defaults. Expected stock-conflict 409 responses shall not be counted as unexpected 5xx failures.
- **OBS-07:** At least one alert shall transition to Firing and reach a configured local notification receiver during the demo, then resolve after recovery. Store notification settings without real personal destinations or credentials in tracked configuration.
- **OBS-08:** Liveness shall indicate that the process can respond. Readiness shall check its own critical database/configuration and report safe failure details to authorized operations tooling. Inventory database outage shall trigger an observable readiness signal even if `/metrics` remains reachable. A failed optional telemetry exporter shall not make business readiness fail.
- **OBS-09:** Dashboard definitions, metric scrape configuration, alert rules, and trace-export configuration shall be versioned. The demonstration shall work from those files without manually recreating every dashboard.

The business dashboard's sales and stock cards do not fulfil API performance monitoring by themselves. The operational dashboard is a separate deliverable. Scheduled scraping is near-real-time monitoring, not instantaneous detection.

## 12 Quality and operational requirements

### 12.1 Acceptance targets

| ID | Target and measurement |
|---|---|
| NFR-01 | Correctness: concurrent stock and payment tests shall preserve all Section 7 invariants with no duplicate effects. |
| NFR-02 | Responsiveness target: with warmed services, 1,000 synthetic products, 10,000 orders, and 20 concurrent clients, ordinary read endpoints should achieve p95 at or below 1 second, excluding image transfer and exports. Record actual results and hardware; report any unmet target. |
| NFR-03 | Checkout target: normally finish within 2 seconds at the same reference load or return a persisted `202` status within that budget. End-to-end completion and acceptance latency shall be reported separately. |
| NFR-04 | Recovery target: after dependencies return, reachable unfinished checkout should resolve within 30 seconds without lost orders or duplicate stock effects. |
| NFR-05 | Usability: defined workflows shall pass keyboard and viewport checks at 390, 768, and 1366 pixels with readable feedback and no obstructed actions. |
| NFR-06 | Maintainability: domain calculations, authorization policies, persistence, and views shall be testable separately; source shall contain no runtime dependency on the legacy DLL. |
| NFR-07 | Repeatability: a clean checkout shall restore dependencies, include the documented static assets, initialize fresh local databases, run, and execute documented tests using the repository instructions. |

The owner's previously described laptop has 16 GB RAM and an i7-7820HQ. That is a planning reference, not a verified benchmark environment. Record actual CPU, RAM, OS, runtime, SQL deployment, active containers, dataset, concurrency, warm-up, run duration, and failures with every measurement. Performance targets may be adjusted through an explicit recorded decision; correctness and rubric coverage may not be silently relaxed.

### 12.2 Operational requirements

- **OPS-01:** Provide a solution file, `global.json`, reproducible package versions, a pinned frontend asset inventory/restoration procedure (plus a lockfile if optional package tooling is introduced), service-specific configuration examples, migrations, and synthetic data seeding.
- **OPS-02:** Provide local scripts for dependency startup, migration/seeding, application startup, health verification, tests, and shutdown. A destructive reset shall require an explicit flag/confirmation and target only documented development databases.
- **OPS-03:** The repository shall include a dependency/runtime matrix and Windows PowerShell plus VS Code instructions for restore, build, migrations, running, debugging, and tests. Visual Studio IDE and its Package Manager Console shall not be required. Resolve source paths relative to the repository; do not hardcode a previous agent's workspace.
- **OPS-04:** Provide OpenAPI artifacts, a role-aware test collection or HTTP examples, automated tests, architecture documentation, and a rubric evidence checklist.
- **OPS-05:** CI shall build and run tests that its environment supports and verify that the published MVC output includes all required local CSS, JavaScript, and icon assets. Integration tests requiring SQL/containers shall be explicitly provisioned or reported skipped with a reason, never described as passed.
- **OPS-06:** Shutdown and restart shall preserve databases, product images, signing/encryption keys, and necessary observability configuration. Backups and key-restoration instructions shall be documented and demonstrated against disposable data.
- **OPS-07:** External deployment, public demo accounts, paid resources, and external email/notification delivery are not authorized by this SRS alone. Local implementation is the default. A future deployment shall receive a specific environment/secrets review and owner direction.

- **OPS-08:** Provide VS Code extension recommendations and tested task/debug configuration, or a documented equivalent using C# Dev Kit, for the MVC app and three APIs. Include a PowerShell start/stop workflow with distinct ports, per-service logs, readiness checks, and HTTPS configuration. A single command should start the local application set after prerequisites/configuration are ready; shutdown shall stop only processes started by that workflow. Keep secrets out of tracked editor files.

## 13 Acceptance tests and evidence

Tests shall exercise actual service behaviour. Mocked unit tests are appropriate for calculations, but SQL concurrency and cross-service recovery shall use a real SQL Server test database and real API processes. Use synthetic fixtures, unique keys, and isolated test databases. No results in the table below have been executed as part of writing this specification.

| Test | Scenario and pass criteria | Requirements |
|---|---|---|
| AT-01 | Fresh setup builds all four apps, serves local Bootstrap/custom CSS/JavaScript/icons without CDN access, migrates all databases, and loads seeded roles/products without editing source paths. | ARCH-01, OPS-01, OPS-02, NFR-07 |
| AT-02 | Valid login succeeds; invalid/unknown credentials are generic; configured failed attempts cause lockout/rate limiting. | IAM-01, IAM-07 |
| AT-03 | Missing, expired, tampered, wrong-issuer, and wrong-audience JWTs fail; valid tokens work. | IAM-03, SEC-01 |
| AT-04 | Cashier cannot edit products/manage users/read another cashier's order/export/receipt; authorized Admin succeeds. Last active Admin cannot be removed. | IAM-04, ORD-10, SEC-09 |
| AT-05 | Password hashes are stored; original password cannot be recovered; reset email appears only in mail sink; expired/used reset token fails. | IAM-02, IAM-05, IAM-06 |
| AT-06 | Phone is ciphertext in database, decrypts for authorized order detail, and is masked elsewhere. Tampered ciphertext/tag/AAD fails securely. Restart with preserved keys works. | SEC-06, SEC-07, AUD-02 |
| AT-07 | Product CRUD, deactivation, SKU uniqueness, filters, image validation, and stale-version edit behaviour meet their contracts. | CAT-01, CAT-02, CAT-03, CAT-06, CAT-07, CAT-08 |
| AT-08 | Concurrent stock adjustment/reservation attempts never reduce OnHand below Reserved or zero; adjustment audit reason is recorded. | CAT-05, CON-03, AUD-01 |
| AT-09 | Order persists exact item snapshots and correct discount/paid/due amounts, including zero payment, partial payment, and full discount cases. Receipt matches. | ORD-01, ORD-02, ORD-04, ORD-11, ORD-12 |
| AT-10 | With stock 10 and no other demand, submit 100 distinct one-unit orders at concurrency 50. After reconciliation, exactly 10 Confirmed, 90 Failed for stock, OnHand=0, Reserved=0, no negative values. | CON-01, CON-03, CON-07, NFR-01 |
| AT-11 | A multi-product cart with one unavailable line leaves no active reservation or stock change for its other lines. | ORD-06, CON-03 |
| AT-12 | Send the same checkout key/payload concurrently and replay after restart. Exactly one order/stock effect/payment occurs. Different payload with that key returns conflict. | ORD-03, ORD-07, CON-04 |
| AT-13 | Change product price before checkout; expected-total mismatch returns PRICE_CHANGED, releases reservation, and never confirms at an unacknowledged price. | ORD-02, ORD-08 |
| AT-14 | Interrupt Orders after reserve, after Confirming intent, and after Inventory commit but before order confirmation. Restart and verify safe recovery and one stock effect. | ORD-13, CON-05, CON-06, NFR-04 |
| AT-15 | Race commit with expiry and cancellation. Exactly one legal reservation transition wins; no double release or unexplained stock loss occurs. A delayed reserve after release tombstone cannot create a new reservation. | ORD-05, ORD-09, CON-03, CON-04 |
| AT-16 | Additional payments reject duplicates and overpayment under concurrency and update paid/due/payment status correctly. | ORD-11, CON-04, NFR-01 |
| AT-17 | Human/Admin token cannot call internal reservation mutation; Orders service token cannot manage products/users or act as a cashier. | SEC-08 |
| AT-18 | Date-boundary fixtures around Karachi midnight produce correct daily reports. CSV filtering, phone masking, formula escaping, and access rules hold. | REP-01, REP-02, REP-03, REP-04, REP-05 |
| AT-19 | Keyboard and three viewport checks cover login, product management, checkout, error/pending state, and receipt. Submit retries preserve the same key. | UI-01, UI-02, UI-03, UI-04, UI-05, UI-06, UI-07, UI-08, UI-09, UI-10 |
| AT-20 | One checkout trace displays MVC, Orders, Inventory, and instrumented database operations with propagated context. Related logs contain its trace ID and no secrets. | OBS-01, OBS-02, OBS-03, SEC-11 |
| AT-21 | Generated traffic changes real latency/rate/error panels. Stop an API and then its database separately; availability/readiness alerts fire and reach a local receiver, then resolve. | OBS-04, OBS-05, OBS-06, OBS-07, OBS-08, OBS-09 |
| AT-22 | Antiforgery rejection, role tampering, injection-like input, unsafe uploads, and invalid numeric values fail safely. Valid literal search text remains usable. | SEC-05, SEC-09, CAT-07 |
| AT-23 | Browser storage/network inspection confirms tokens are not in localStorage/HTML and cookies have required flags. Logout clears session; token-expiry/disable window matches documentation. | IAM-08, SEC-04, SEC-10 |
| AT-24 | Benchmark with the documented reference dataset/load records actual p50/p95, throughput, accepted-versus-completed checkout latency, and failures. | NFR-02, NFR-03, CON-07 |
| AT-25 | Each service starts independently, owns only its DB, and returns safe errors when a dependency fails. No direct MVC SQL or shared business DbContext is present. | ARCH-01, ARCH-02, ARCH-03, ARCH-04, ARCH-05, ARCH-06, ARCH-07, CON-02 |
| AT-26 | Disposable backup/restore preserves encrypted records and required keys; missing keys fail securely rather than silently replacing them. | OPS-06, SEC-03, SEC-07 |
| AT-27 | From Windows PowerShell and VS Code, restore, build, run/debug the MVC app and three APIs, run tests, and stop the app set without Visual Studio IDE or its Package Manager Console. | OPS-03, OPS-08 |
| AT-28 | Review OOAD artifacts against implemented roles, service boundaries, order/reservation states, and representative use cases; trace requirements to models and tests. | OOA-01, OOA-02, OOA-03, OOA-04 |

Additional unit tests shall cover rounding, financial boundary values, reservation transitions, request normalization, and authorization policies. Validate database uniqueness constraints under actual concurrent requests. Integration tests shall not substitute EF's in-memory provider for SQL Server transaction semantics.

## 14 Course requirement traceability

| Supplied course requirement | SRS coverage | Demonstration evidence |
|---|---|---|
| C# API-based project | ARCH-01 through ARCH-05; API contracts | Four running C# applications, OpenAPI, actual MVC API calls |
| Concurrent or asynchronous request processing | CON-01 through CON-07 | AT-10, AT-12, AT-24; request timing and stock invariants |
| Authentication and authorization | IAM-01 through IAM-09; SEC-01 through SEC-05; SEC-08 | AT-02 through AT-05, AT-17, AT-23 |
| Encryption of sensitive data | SEC-06, SEC-07, SEC-10 | AT-06 and AT-26; ciphertext and authorized retrieval |
| Multiple communicating services | ARCH-01, ARCH-03, ARCH-04; Section 8 | AT-14, AT-20, AT-25 |
| Distributed tracing | OBS-01 through OBS-03 | A real trace spanning Orders and Inventory |
| Real-time monitoring and alerting | OBS-04 through OBS-09 | AT-21; changing metrics plus fired/delivered/resolved alert |
| Polished clean interface | UI-01 through UI-10 | AT-19; running UI screenshots and usability walkthrough |

The instructor supplied no mandatory number of services, specific authentication vendor, cloud provider, service mesh, message broker, or CPU-parallel algorithm. The three-service design and the tool choices above are implementation defaults. All required capabilities must be demonstrable; installing packages or displaying static charts is insufficient evidence.

### 14.1 OOAD use of the same project

The owner will also use CZone for **Object Oriented Analysis and Design (120751)**. The OOAD-specific proposal is an academic presentation of the same system, not an instruction to remove P&DC functionality. Its simplified architecture or preliminary class suggestions shall not override this SRS. The instructor's detailed OOAD marking rubric has not been supplied; the following are proposed deliverables, not invented teacher requirements.

- **OOA-01:** Document actors, the system boundary, and use cases with preconditions, main and alternative flows, and postconditions. Include login, catalog/stock management, checkout, payments, reporting, and user administration.
- **OOA-02:** Produce an analysis/domain model and design class diagrams showing responsibilities, attributes, operations, associations, multiplicities, and composition. Distinguish conceptual business relationships from physical database constraints: a cross-service Product reference must not become a cross-database foreign key. Customer details may be value objects/snapshots on Orders; a separate customer-management module is not mandatory.
- **OOA-03:** Provide activity, sequence, and state diagrams for representative workflows, plus component and deployment diagrams for the actual four-application architecture. Checkout diagrams shall include validation, stock reservation, commit intent, failure/recovery, and cancellation where relevant. Distinguish order, reservation, and payment state. Keep the diagrams synchronized with code and provide editable sources such as draw.io or PlantUML alongside readable exports.
- **OOA-04:** Explain encapsulation, abstraction, composition, and justified polymorphism/inheritance using actual implementation examples. Use roles/permissions rather than artificial staff subclasses unless a genuine domain requirement warrants inheritance. Map important SRS requirements to use cases, classes/components, and tests; do not invent an inheritance hierarchy just to name an OOP concept.

The final P&DC presentation shall emphasize concurrency, service communication, security, tracing, and monitoring. The OOAD presentation shall emphasize requirements, models, relationships, responsibilities, and correspondence between design and implementation.

## 15 Delivery sequence and completion gate

### 15.1 Suggested milestones

1. **Discovery and setup:** inspect archive and environment; record version choices and missing source/schema; create clean solution, migrations, safe configuration examples, and synthetic fixtures.
2. **Interface foundation:** implement shared MVC shell and dashboard/order-entry prototypes with clearly identified temporary data. Review key layouts before copying them across modules.
3. **Secured catalog:** implement Identity, JWT validation, MVC session handling, roles, Inventory CRUD/images/adjustments, and basic instrumentation.
4. **Checkout correctness:** implement durable order/item persistence, reservation/commit/release, calculations, idempotency, concurrency tests, cancellation, and reconciliation.
5. **Business completion:** implement histories, payment recording, receipts, reports, user administration, audit views, and all missing UI states.
6. **Operational proof:** complete trace propagation, metric dashboards, readiness checks, alert notification delivery, and service failure tests.
7. **Portfolio packaging:** finalize tests, CI, startup scripts, architecture/API documentation, screenshots, demonstration recording, and honest benchmark evidence.

Observability and security foundations should be added early; final proof occurs in later milestones. Each milestone should produce runnable incremental functionality and a short record of verified versus pending behaviour.

### 15.2 Required handover artifacts

- Full readable source for MVC, APIs, tests, migrations, and UI assets.
- Reproducible configuration examples and local setup scripts with secrets omitted.
- OpenAPI documents and API usage examples or a test collection.
- Versioned monitoring/alert configuration and a working local notification receiver setup.
- A README, architecture explanation, role matrix, security assumptions, migration notes, and troubleshooting instructions.
- Test results, measured performance report, demonstration steps, and screenshots from the running application.
- A rubric checklist identifying the implementation location and evidence for every P&DC instructor requirement.
- Editable OOAD diagrams, use-case descriptions, class responsibility notes, and requirements-to-design/test traceability for course 120751.

### 15.3 Definition of done

The project is complete when all baseline workflows operate through the MVC interface and APIs; required roles and encryption are enforced; stock/payment invariants survive concurrent requests and interrupted processes; real traces and metrics are visible; an alert is delivered; the interface passes the specified checks; and another developer can run the project from its Windows/VS Code documentation. The proposed OOAD artifacts shall describe the same implemented system. Remaining optional features and any unresolved limitations shall be listed explicitly. No test, benchmark, deployment, or security claim may be fabricated.

## 16 Assumptions risks and open decisions

| Item | Default or action |
|---|---|
| Exact deadline and role allocation unknown | Use milestones; named members are Nihal Raza (66044) and Affan Mirza (66019). Confirm any different P&DC submission roster; do not invent dates or task ownership. |
| Fresh Windows 11 installation | VS Code is the selected editor; inspect installed SDK, SQL, and Docker/WSL before claiming setup is complete. |
| Detailed OOAD rubric not supplied | Keep proposed diagram deliverables explicit and adjust to the actual rubric when provided; retain the P&DC implementation baseline. |
| Full original database unavailable | Create complete new migrations and synthetic fixtures; optional import requires a separate verified mapping. |
| Original class-library source absent | Use reviewed DLL behaviour as reference; write maintainable source for the successor. |
| Three API processes plus monitoring may stress a laptop | Provide resource-conscious local profiles; final acceptance still exercises the full stack. |
| Secrets/keys lost during reset | Persist and back up separately; clearly distinguish app restart from destructive data reset. |
| Distributed workflow adds complexity | Implement reservation invariants and restart tests before expanding optional functionality. |
| User wants portfolio value | Prioritize inspectable code, correct behaviour, reproducible setup, and evidence over extra feature count. |
| External hosting not selected | Deliver locally first; deployment remains an explicit follow-up decision. |

Runtime/tool versions, performance targets, and detailed business defaults can be refined through a short decision record. Such changes shall preserve the owner's MVC direction, all instructor requirements, financial/stock correctness, and honest evidence reporting.

## 17 Glossary

| Term | Meaning in this project |
|---|---|
| MVC | The server-rendered browser application using Models, Views, and Controllers |
| API | An authenticated HTTP interface exposing application operations |
| Microservice | An independently runnable service with a defined capability and owned data |
| Concurrency | Multiple requests/workflows making progress during overlapping periods |
| Parallelism | Work actually executing simultaneously, such as independent CPU tasks |
| Idempotency | Repeating an operation with the same identity does not duplicate its business effect |
| Reservation | A durable temporary allocation of available stock to an order |
| Reconciliation | Comparing persisted workflow intent with remote outcome and safely finishing recovery |
| JWT | A signed token whose claims must be validated; signing does not make claims confidential |
| RBAC | Role-based access control enforced at the API |
| Trace | Linked spans describing a request's path across services |
| Metrics | Aggregated measurements such as request counts, durations, and error rates |
| Readiness | Whether a process has its required dependencies/configuration to serve useful work |

## 18 Technical references

The original architecture references were checked on 20 October 2026; Windows/VS Code setup links were checked on 30 October 2026. They support implementation choices; they do not replace the instructor's supplied brief. Verify current compatible package versions when implementation begins.

- **R1** [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) — supported runtime lifecycle.
- **R2** [.NET SDK and Visual Studio compatibility](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs) — supported tooling combinations.
- **R3** [ASP.NET Core MVC overview](https://learn.microsoft.com/en-us/aspnet/core/mvc/overview) — Razor views, controllers, and separation of responsibilities.
- **R4** [Direct clients and microservices](https://learn.microsoft.com/en-us/dotnet/architecture/microservices/architect-microservice-container-applications/direct-client-to-microservice-communication-versus-the-api-gateway-pattern) — MVC clients communicating with services.
- **R5** [Microservices architecture](https://learn.microsoft.com/en-us/dotnet/architecture/microservices/architect-microservice-container-applications/microservices-architecture) — independent deployment and ownership.
- **R6** [ASP.NET Core performance practices](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/best-practices) — asynchronous I/O and request handling.
- **R7** [JWT bearer authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication) — token validation and authorization.
- **R8** [Password hashing](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/consumer-apis/password-hashing) — supported password hashing guidance.
- **R9** [AesGcm encryption](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aesgcm.encrypt) — authenticated encryption and nonce uniqueness.
- **R10** [.NET observability with OpenTelemetry](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/observability-with-otel) — logs, metrics, and distributed traces.
- **R11** [Jaeger architecture](https://www.jaegertracing.io/docs/latest/architecture/) — trace collection and inspection.
- **R12** [Grafana alerting with Prometheus](https://grafana.com/docs/grafana/latest/datasources/prometheus/alerting/) — metric alerting and notification.
- **R13** [Bootstrap introduction](https://getbootstrap.com/docs/5.3/getting-started/introduction/) — precompiled CSS, JavaScript bundle, and component setup.
- **R14** [ASP.NET Core MVC views and layout](https://learn.microsoft.com/en-us/aspnet/core/tutorials/first-mvc-app/adding-view?view=aspnetcore-10.0) — shared Razor layout and template Bootstrap references.

- **R15** [C# in VS Code setup](https://code.visualstudio.com/docs/csharp/get-started) and [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
- **R16** [SQL Server downloads](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) and [SSMS installation](https://learn.microsoft.com/en-us/ssms/install/install).
- **R17** [Docker Desktop for Windows](https://docs.docker.com/desktop/setup/install/windows-install/) and [WSL commands](https://learn.microsoft.com/en-us/windows/wsl/basic-commands).
