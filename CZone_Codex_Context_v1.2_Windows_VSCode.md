# CZone — Context and implementation handoff for Codex

Version 1.2 · 30 October 2026

Read this file first, then `CZone_SRS_v1.2_Windows_VSCode.md`, then inspect the accompanying original project archive. These documents define a planned successor to an existing application; they are not evidence that the successor has been built.

## 1 What the owner wants

The owner, Syed Muhammad Nihal Raza (student ID 66044, KIET), has a C# Windows Forms inventory/order-management project called **CZone**. He wants an honest, technically sound upgrade for his Parallel and Distributed Computing theory course, with enough quality to include in a portfolio.

The chosen direction is a **complete web migration using ASP.NET Core MVC**, backed by **three separately running C# APIs**. Preserve useful business workflows, but rebuild the presentation and service layers. The UI direction is **Bootstrap 5.3 with custom CSS and Bootstrap Icons**, with a polished, consistent layout. The owner has selected **Windows 11 + Visual Studio Code + PowerShell/.NET CLI** after reinstalling Windows. He finds Visual Studio IDE difficult to use. Keep the Bootstrap baseline and provide VS Code-first instructions; no Visual Studio IDE installation is required.

The deadline was described as not close; the exact date is still unspecified. The named members are **Syed Muhammad Nihal Raza (66044)** and **Muhammad Affan Mirza (66019)**. These names were supplied for the OOAD proposal; do not assume a different P&DC roster without checking when preparing its submission cover. Task allocation has not been specified.

**P&DC remains the main implementation brief.** The same application will also be used for **Object Oriented Analysis and Design (120751)**. The later OOAD proposal changed that proposal's academic focus; it did not cancel the microservices, security, concurrency, tracing, or monitoring requirements. Build one system and prepare the relevant evidence/models for each course.

The owner originally asked whether to reuse CZone, modify it, or choose another idea. The current baseline is to retain its inventory/order domain and implement the architecture required by the course. Its viability depends on actually building and demonstrating those requirements; changing the UI framework alone is insufficient. Portfolio value similarly depends on working behaviour, readable source, reproducible setup, and honest evidence.

## 2 What the P&DC teacher actually requires

The following are the supplied requirements, paraphrased without adding technologies to the rubric:

1. **C# and APIs:** the project must be implemented in C# and be API-based. Windows Forms is not mandatory; ASP.NET MVC is allowed.
2. **Concurrency:** implement multithreading or asynchronous API processing to handle simultaneous requests without blocking.
3. **Security:** authentication and authorization using mechanisms such as OAuth, JWT, or RBAC, plus encryption of sensitive application data.
4. **Distributed systems:** break functionality into multiple smaller communicating services.
5. **Distributed tracing:** track API calls across multiple services.
6. **Real-time monitoring and alerting:** observe performance/health and deliver operational alerts.
7. **Presentation:** the interface should look polished and clean.

The teacher did not mandate a particular number of services, a payment gateway, cloud deployment, Kubernetes, a message broker, or a separate CPU-parallel algorithm. JWT/RBAC, three APIs, and the tools below are proposed ways to satisfy the brief. Do not describe these defaults as quotations from the teacher.

## 3 How to use the supplied materials

| Material | Purpose |
|---|---|
| `CZone_Codex_Context_v1.2_Windows_VSCode.md` | This handoff: background, settled direction, review findings, and working instructions |
| `CZone_SRS_v1.2_Windows_VSCode.md` | Detailed baseline: requirements, roles, state transitions, security, API routes, acceptance tests, and course traceability |
| `CZone 2nd cleaned for gpt upload.rar` | Original source and assets, including the compiled data-access library |

Treat explicit subsequent owner instructions as authoritative. Use the SRS as the feature/acceptance baseline and this handoff to interpret its context. If implementation exposes a substantive contradiction, record it, explain its impact, and resolve it explicitly rather than silently weakening a requirement. Routine choices within the stated defaults do not require asking the owner again.

The SRS separates instructor requirements, owner preferences, and proposed engineering defaults. Version choices, numeric thresholds, and detailed business rules may be refined with a short decision record. Preserve rubric coverage and the core correctness guarantees.

### Archive identity

The reviewed archive was 70,987,854 bytes. Its SHA-256 was:

```text
ff8549095ea2c3cedfb7bade85882ac75ae65902963406979e78237913c8c082
```

The reviewed `Computer.dll` was 19,456 bytes. Its SHA-256 was:

```text
d0564a4f35623926c67a26d42935e1d9826ec83e1cb9a35fe4ed557382e92d18
```

If the owner provides a changed archive, inspect the differences instead of assuming these findings apply unchanged. Keep the archive intact. Extract safely to a reference directory, checking archive paths before extraction, and build the successor separately. Do not execute bundled installers or unknown binaries to inspect the code.

## 4 What has and has not been verified

The legacy source, project metadata, partial SQL script, and compiled method bodies in `Computer.dll` were reviewed statically. The review decoded 74 managed methods, including entity accessors and database helper methods. This was more than a filename/string inspection.

**The Windows application was not run, the live database was not inspected, and no new web application has been implemented or tested by the preparation of these documents.** Full database backups and the original class-library source were not available. A static omission is not proof that an omitted database trigger or another version of the application never supplied that behaviour.

The future implementer should verify the findings from the supplied archive, using source inspection and an appropriate .NET decompiler if necessary. If a tool is unavailable, document the limitation. Do not claim the DLL is unreadable merely because its original C# project is missing; managed assemblies can often be inspected. Do not claim decompiled source is identical to the original source.

## 5 Legacy project map

Paths below are relative to the archive's top-level `CZone 2nd cleaned for gpt upload` folder; extraction tools may add or omit that outer folder.

| Path or component | What to inspect |
|---|---|
| `CZone 2nd attempt.sln` | Legacy solution structure |
| `CZone 2nd attempt/CZone 2nd attempt.csproj` | .NET Framework 4.7.2 target and references |
| `CZone 2nd attempt/Computer.dll` | Principal database helpers, SQL queries, and entity classes |
| `CZone 2nd attempt/PAL/` | Forms and event handlers for login, recovery, dashboard, brands, categories, products, orders, users, and reports |
| `SQLQuery1.sql` | Incomplete schema/procedure script; reconcile carefully |
| `DataSet.xsd` and generated dataset code under the project | Additional reporting queries through TableAdapters |
| Report definitions and image resources | Workflow/layout references and potentially reusable assets |

Find exact source files by symbols if paths differ. Search for `IsValidNamePass`, `ForgotPassword`, `SaveOrder`, `ChangeOrder`, `DisplayAndSearch`, `GetConnection`, `Grand_Total`, and `Orders_Id`.

### Verified concerns and required replacements

| Legacy finding | Why it matters and replacement direction |
|---|---|
| `IsValidNamePass` constructs SQL by concatenating the username and password. | SQL injection and insecure authentication. Replace with parameterized lookup and supported password hashing/verification. |
| `AddUser` and `ChangeUser` pass the supplied password directly as `@Password`; the user property does not hash it. `ForgotPassword` retrieves a password, and the recovery form displays it. | Plaintext/recoverable password design. Replace with salted hashes and a time-limited single-use reset flow. Never migrate plaintext passwords as usable new credentials. |
| Several ordinary CRUD operations do use SQL parameters. | Avoid the inaccurate claim that every legacy query is injectable. Assess each path. |
| `DisplayAndSearch` accepts raw query text and binds directly to a `DataGridView`; search handlers construct SQL strings. | Separate query/filter DTOs, safe parameterization, persistence, and browser rendering. |
| DLL helpers accept Windows Forms controls and display `MessageBox` dialogs. | They are coupled to desktop UI and are unsuitable as web-service dependencies. |
| `GetConnection` embeds a local SQLEXPRESS/CSMS integrated-security connection; changing `App.config` alone does not replace that DLL setting. It can catch an open failure, show a dialog, and return the connection. | Replace with service-specific validated configuration and structured failure handling. |
| Database calls use synchronous open/read/write/fill operations. | Rebuild with async database and HTTP operations. A `using System.Threading.Tasks` directive is not evidence of asynchronous execution. |
| `SaveOrder` inserts nine summary fields, with no item-row writes or stock deduction in the reviewed method. | Introduce order-item snapshots and Inventory-owned reservation/commit/release operations. The live database was not available to check for additional triggers. |
| `ChangeOrder` adds `@GrandTotal` but its SQL does not update `Grand_Total`. | Centralize calculations and use the specified immutable confirmed-order lifecycle. |
| `Count` can return before closing its SQL connection. | Use correctly scoped/disposed contexts/connections. |
| UI due calculation uses paid minus total and does not correctly incorporate the discounted balance. | Use `due = grandTotal - paid`, with nonnegative values and atomic overpayment checks. |
| `SQLQuery1.sql` inconsistently uses `Order_Id`/`Orders_Id`, omits some tables, and makes customer number unique on Orders. | Create complete migrations from the verified new model. Permit repeat customer purchases. Never execute the partial script blindly. |
| Generated report TableAdapters also query SQL. | Do not assume every query resides in `Computer.dll`. Rebuild reports through APIs and web printing/CSV. |

Guna UI controls, WinForms designers, and RDLC viewing controls are desktop implementation details. Reuse workflow knowledge and suitable assets; do not attempt a literal designer-to-Razor conversion. The new runtime must not depend on `Computer.dll`.

## 6 Architecture to implement

| Application | Responsibility | Data ownership |
|---|---|---|
| `CZone.Web` | Razor/MVC UI, secure browser session, typed API clients | No direct business database access |
| `CZone.Identity.Api` | Accounts, roles, password recovery, JWT issuance | `CZoneIdentityDb` |
| `CZone.Inventory.Api` | Brands, categories, products, images, stock, reservations | `CZoneInventoryDb` |
| `CZone.Orders.Api` | Checkout workflow, item snapshots, payments, receipts, sales reporting | `CZoneOrdersDb` |

One SQL Server instance with three databases is acceptable locally. Each API owns its schema/migrations and uses its own restricted database credentials. No cross-service database joins or shared business `DbContext`.

The MVC application calls APIs for all business operations, including dashboard/report data. Orders calls Inventory over authenticated HTTP during checkout. Identity issues signed tokens; the other APIs validate them. Shared DTOs or observability setup may live in small libraries, but do not share domain persistence across services.

The system can run on one laptop for the demo. Describe this accurately as separately running services in a local distributed-system setup. Multiple physical computers, a gateway, and a broker are not baseline requirements.

### Proposed technology defaults

- .NET 10 LTS, ASP.NET Core MVC and Web API, EF Core with SQL Server.
- Bootstrap 5.3, Bootstrap Icons, a small custom `site.css`, and small amounts of JavaScript where needed. Use precompiled local assets; no frontend compilation toolchain is required.
- OpenTelemetry, Jaeger traces, Prometheus metrics, Grafana dashboards and alert rules.
- Structured `ILogger` output; persisted business audits are separate from diagnostic logs.
- Native Windows SQL Server 2025 Standard Developer edition for initial development; three service-owned databases on one local instance. SSMS for administration.
- Docker Desktop with WSL 2/Linux containers and Compose for observability, mail sink, and local alert receiver; containerized SQL is an optional alternative, not a second mandatory database installation.
- Real SQL Server integration tests, a C# concurrent-request harness, and ordinary unit tests for calculations/policies.

Check and pin compatible versions when starting. Use the .NET 10 SDK and VS Code with Microsoft C# Dev Kit on Windows 11. Inspect `dotnet --info`, `dotnet --list-sdks`, Git, SQL Server connectivity, and Docker/WSL readiness. Do not assume tools survived the Windows reinstall. Do not install or require Visual Studio IDE, its Package Manager Console, IIS, or old .NET Framework targeting packs to build the successor. Run the four .NET apps natively in Windows; WSL is Docker infrastructure unless the owner later chooses otherwise.

The previously described laptop has 16 GB RAM and an i7-7820HQ. That is a planning reference, not a benchmark result. Avoid unnecessary infrastructure; record actual hardware and resource use when measuring.

### Windows setup checklist for the owner

Install the current stable Windows **x64** builds suitable for the Intel laptop. Download from official pages, apply Windows updates, and restart when requested. This is a prerequisite checklist, not a claim that anything is installed yet.

| Order | Install | Purpose and selection |
|---|---|---|
| 1 | [VS Code](https://code.visualstudio.com/download) | Windows x64; enable PATH integration. This is the editor, not Visual Studio IDE. |
| 2 | [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) | Choose the Windows x64 installer under **SDK**. A runtime-only installation cannot build the project. |
| 3 | [C# Dev Kit by Microsoft](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csdevkit) | Install inside VS Code and allow its C# dependencies. Follow its account prompts if shown. |
| 4 | [Git for Windows](https://git-scm.com/install/windows) | Use the x64 installer and make Git available from the terminal. |
| 5 | [SQL Server 2025 Standard Developer](https://www.microsoft.com/en-us/sql-server/sql-server-downloads) | Free non-production development/testing engine. Install Database Engine Services; record the instance name and add the current Windows user as a database administrator during setup. |
| 6 | [SQL Server Management Studio](https://learn.microsoft.com/en-us/ssms/install/install) | Administration and query tool; separate from the database engine. Its setup uses Visual Studio Installer, which does not mean the Visual Studio IDE is needed for CZone. |
| 7 | [7-Zip](https://www.7-zip.org/) | Windows x64 utility for extracting and inspecting the original RAR. |
| Later | [Docker Desktop](https://docs.docker.com/desktop/setup/install/windows-install/) with WSL 2 | Needed for the planned local infrastructure profile and full monitoring demonstration. Select the WSL 2 backend and Linux containers. |
| Optional | Postman, a SQL extension, and draw.io | Useful convenience tools; not build prerequisites. Existing browser access to diagrams.net can be used for UML editing. |

No separate Node.js/npm, Bootstrap installer, NuGet executable, or global EF installation is required for the baseline. Codex will supply pinned Bootstrap assets, NuGet package references, a repository-local EF tool manifest, and application configuration. GitHub Desktop and Python are not required for the C# application. The owner's chosen Codex client can be used independently of these application prerequisites.

For the native SQL installation, a default instance can normally be addressed as `localhost`; a named instance must use its actual name. Do not assume `SQLEXPRESS` or `(localdb)` exists. Begin by confirming a connection in SSMS with Windows Authentication. Initial administrator access is for setup only: Codex must provision the three databases and distinct, least-privilege service identities before the acceptance demonstration. If SQL logins are selected, configure mixed authentication deliberately, keep their passwords in local secret storage, and never run the apps as `sa` or a sysadmin. Keep SQL access local; do not open public firewall access to resolve a connection problem.

Docker can wait until basic application startup works. For its WSL 2 backend, enable CPU virtualization in firmware if disabled, then run in **Administrator PowerShell** on a fresh installation:

```powershell
wsl --install --no-distribution
```

Restart if requested, then run:

```powershell
wsl --update
wsl --version
```

Install/start Docker Desktop and verify `docker version` shows both Client and Server and `docker compose version` works. Docker's current Windows/WSL requirements must be checked during installation. A personal Ubuntu distro is optional. Do not move the repository into WSL merely because Docker uses WSL.

After installing the core tools, reopen VS Code and run in its **Windows PowerShell terminal**:

```powershell
dotnet --info
dotnet --list-sdks
git --version
code --version
dotnet dev-certs https --trust
```

The last command creates/trusts a development HTTPS certificate; accept the Windows trust prompt if shown. Inspect version output and errors rather than declaring success based on installer completion. SQL readiness requires an actual successful SSMS/database connection as well. Use a simple local repository directory, for example `C:\Projects\CZone`, outside a synced OneDrive folder; preserve the original archive and build the successor separately.

### Repository responsibilities for Codex

1. Create a solution and pin a supported installed .NET 10 SDK with `global.json`; align EF Core/provider/tool major versions and record exact package versions.
2. Provide `.vscode/extensions.json`, tested run/debug tasks or a documented C# Dev Kit equivalent, and a PowerShell start/stop workflow for Web, Identity, Inventory, and Orders. Use distinct ports, readiness checks, per-service logs, and HTTPS. Keep secrets out of editor files.
3. Provide documented commands for `dotnet restore`, `dotnet build`, `dotnet test`, `dotnet tool restore`, and service-specific migrations. The owner should not need Visual Studio's Package Manager Console.
4. Detect the real SQL instance. Create only the intended development databases, separate app credentials, migrations, and synthetic seeds. Keep signing/encryption/session keys persistent and outside source control.
5. Provide Compose configuration for the operational tools with pinned images, persistent volumes where needed, local ports, and resource-conscious profiles. Initial catalog work may use fewer tools; final acceptance must run and demonstrate the full required stack.
6. In a hybrid Windows-app/container-tools setup, remember that container `localhost` points to the container, not Windows. Configure and verify host reachability, for example through `host.docker.internal` where appropriate, with narrowly scoped networking and correct TLS trust. Never disable the firewall globally or disable certificate validation.
7. Update the README and progress log with what was actually installed, started, and tested. A command printed in documentation is not execution evidence.

## 7 Correctness decisions that must survive implementation

Read SRS Sections 7–10 in full before implementing checkout or security. The details below highlight common failure modes; they do not replace those sections.

### Stock and checkout

- Stock obeys `0 <= Reserved <= OnHand`; available stock is `OnHand - Reserved`.
- Inventory reserves all cart lines in one local database transaction using conditional updates or demonstrated equivalent locking. An in-process C# lock alone is insufficient.
- Persist Pending order intent, its creator, cart, encrypted phone, idempotency key, and normalized request fingerprint before asking Inventory to mutate stock.
- Inventory captures authoritative price/name/SKU snapshots. Browser totals are only an expectation check. A mismatch must be shown to the user, with reservation release and a fresh confirmed request.
- Persist the transition to **Confirming before** requesting Inventory commit. A cancellation can win only while Pending. Use atomic transitions to resolve that race.
- A lost commit response does not prove failure. Query the reservation outcome. If stock was committed, reconciliation must finish the local Confirmed order and initial payment exactly once in effect.
- Persist retry/release intent. Recovery must work after process restart; an in-memory queue is not durable state.
- Releasing an absent reservation creates a terminal tombstone so a delayed reserve request cannot recreate stock allocation after cancellation.
- Reservation terminal states remain terminal. Commit/release/expiry races must change stock only once. Never hold an SQL transaction open across HTTP.
- Uncertain work returns a stable order ID and `202` status URL. The browser keeps the same idempotency key and polls rather than creating another order.
- Use short request wait budgets plus database-backed workflow recovery. Do not implement untracked fire-and-forget work inside a controller.

The workflow uses local transactions and persisted intent. It is not a global SQL transaction, and it does not establish exactly-once network delivery.

### Financial rules

Use C# `decimal` and SQL `decimal(18,2)` for money, with the SRS rounding policy. Currency is PKR. Calculate subtotal from authoritative item snapshots; subtract a nonnegative fixed discount no greater than subtotal; sum committed payment entries; compute nonnegative due. Reject overpayment atomically. Distinguish sales value from cash collected in reports.

Confirmed orders are immutable except for append-only payment entries. Returns, refunds, confirmed-order deletion, and editing confirmed item lines are outside baseline. Do not copy the legacy free-edit/delete workflow into the new system.

### Security

- Roles are `Admin`, `InventoryManager`, and `Cashier`. Cashiers can access only their own orders, receipts, exports, and payments. Inventory managers manage stock/catalog and do not get sales/order access by default.
- Use supported password hashing, real signed JWTs, strict token validation, and API authorization policies. JWT signing does not encrypt its claims.
- Orders uses a separate machine identity and narrowly scoped token for internal Inventory operations. Even an Admin user token must fail those internal routes.
- Store API tokens on the MVC server. The browser gets a secure HttpOnly session-reference cookie; no JWTs in localStorage or page HTML. Apply antiforgery protection.
- The baseline uses 10-minute user access tokens without refresh tokens. Logout removes the MVC session, but a copied token can remain valid until expiry. Account/role/password changes stop new issuance; do not claim instant revocation without implementing a check.
- Encrypt full customer phone using AES-256-GCM with fresh nonces, authentication tags, key versioning, and associated data. Keep keys outside source and outside the business database; preserve them across restarts and document backup/restore.
- Customer names are access-controlled but not encrypted in the baseline. Full phone appears only in authorized order detail; mask it in lists, receipts, and exports. Exclude credentials, bodies containing personal information, and SQL parameter values from logs/traces.
- Use HTTPS and valid local trust configuration. Never disable certificate validation as a workaround.

## 8 UI expectations

Implement a reusable Razor shell with a compact sidebar, clear page titles, consistent form/table components, neutral surfaces, readable text, and one restrained blue accent. Start with the dashboard and order-entry page as layout references, then extend the same system to remaining modules.

Bootstrap provides responsive layout, styled components, and JavaScript interactions. Accessibility still depends on correct markup, configuration, and testing. Implement focus states, keyboard navigation, meaningful labels, dialog focus handling, validation, confirmation, and readable contrast. Test the specified 390, 768, and 1366-pixel viewports. Large tables may scroll within their own container; important actions must remain reachable.

Every data screen needs honest loading, empty, error, success, and pending states where applicable. Checkout must make its running total, stock problems, price changes, and recovery status understandable. Prevent duplicate effects through server idempotency as well as appropriate button feedback.

Serve pinned Bootstrap CSS, `bootstrap.bundle.min.js` (including Popper), Bootstrap Icons and font assets, and custom `site.css` locally from `wwwroot`. Reference the framework once in `Views/Shared/_Layout.cshtml` and load custom CSS after it. Use CSS custom properties and ordinary CSS to customize the sidebar, cards, typography, colours, spacing, and receipt layout. Use Bootstrap 5 `data-bs-*` attributes; retain MVC validation scripts where needed, but do not add jQuery solely for Bootstrap. Document exact asset versions, licences, and vendoring/restoration. The baseline needs no Node/npm installation, Sass compilation, CSS watcher, or external CDN at runtime. Check static assets are included in published output. Optional frontend tooling must have a concrete reason and documented setup. Use synthetic data when prototyping and replace it with actual API data before declaring a feature complete.

Receipts should work through a print stylesheet first. PDF generation is optional. No React rewrite is needed for the agreed MVC direction.

## 9 Required proof for the course and portfolio

The SRS contains acceptance tests AT-01 through AT-28 and a rubric traceability table. Track their actual status. Installing a package or adding a screenshot-shaped placeholder does not prove a feature.

The final demonstration must include:

1. Working role-specific MVC workflows backed by actual APIs.
2. Simultaneous checkout attempts with stock correctness and idempotency evidence.
3. Password hashing, rejected unauthorized requests, and encrypted phone storage with authorized retrieval.
4. A real trace across MVC, Orders, Inventory, and relevant database operations.
5. Metrics changing under real load, plus a triggered alert delivered to a local receiver and resolved after recovery.
6. Recovery after interrupting checkout between service operations.
7. A fresh local setup using documented scripts, migrations, synthetic data, and configuration.

The SRS's latency and recovery numbers are targets, not observed results. Report accepted-versus-completed checkout latency separately. Record hardware, dataset, concurrency, errors, and any failed target. Do not substitute EF's in-memory provider for real SQL Server concurrency tests.

For portfolio delivery, include an understandable README, architecture explanation, screenshots of the running UI, test results, an API collection or HTTP examples, setup/troubleshooting instructions, and a short demonstration walkthrough. A public deployment is optional and has not been authorized by these documents.

### OOAD documentation for course 120751

Use the same implementation for OOAD. Follow SRS OOA-01 through OOA-04: actor/use-case analysis; class responsibilities and relationships; activity, sequence and state diagrams; and component/deployment models. Keep editable diagram sources with exports and trace representative requirements to classes/components and tests. The detailed OOAD rubric has not been supplied, so label these as proposed deliverables rather than teacher-mandated diagrams.

The OOAD proposal is not an alternative implementation specification. Retain the three APIs, their database ownership, and the durable checkout workflow in models of the implemented design. Any conceptual Customer object or Product association must be reconciled with actual snapshots/value objects and service boundaries; do not add a customer-management service or cross-database foreign keys just to match an early diagram. Explain actual OOP choices rather than forcing inheritance between staff roles.

## 10 Suggested repository organization

The following is a suggestion, not a demand to create every folder before delivering functionality:

```text
CZone/
  CZone.sln
  global.json
  README.md
  .vscode/
  src/
    CZone.Web/
    CZone.Identity.Api/
    CZone.Inventory.Api/
    CZone.Orders.Api/
    CZone.Contracts/
    CZone.Observability/
  tests/
    CZone.UnitTests/
    CZone.IntegrationTests/
    CZone.LoadTests/
  infra/
    compose.yaml
    observability/
  scripts/
  docs/
    CZone_SRS_v1.2_Windows_VSCode.md
    CZone_Codex_Context_v1.2_Windows_VSCode.md
    decisions/
    migration-notes.md
    progress.md
    rubric-evidence.md
    ooad/
      use-cases.md
      diagrams/
      traceability.md
```

Keep migrations inside the owning service or its dedicated persistence project. Small shared projects are optional. Avoid creating elaborate layers or generic frameworks that do not solve a requirement. Keep the legacy extraction outside the new runtime source/dependency tree.

## 11 Implementation sequence

### Phase 1 — Verify and scaffold

Read both documents and the archive, verify framework/schema/library findings, inspect tooling, and record material discrepancies. Create the new solution separately with pinned versions, safe configuration templates, initial migrations, synthetic seeds, and runnable health endpoints. Document the agreed service boundaries and startup procedure.

### Phase 2 — Establish the UI and secured catalog

Build the shared MVC shell and the dashboard/order-entry layouts. Implement Identity, role policies, JWT validation, MVC session/token handling, and the Inventory CRUD/stock workflows. Add logging and tracing foundations now. Keep temporary UI fixtures clearly identified until replaced.

### Phase 3 — Make checkout correct

Implement monetary calculations and invariants, durable order/item persistence, reservation transitions, idempotency, commit intent, cancellation, and reconciliation. Test concurrent real SQL operations and interrupted service calls before adding optional features.

### Phase 4 — Complete business workflows

Finish order history/detail, payment recording, receipts, reports, date handling, CSV exports, user administration, audit access, images, and all permission-aware UI states. Replace remaining placeholders with real data.

### Phase 5 — Prove operations and package the project

Finish metrics/dashboards, readiness signals, alerts and local notification delivery, failure recovery tests, UI checks, benchmarks, and fresh setup verification. Add CI, source documentation, screenshots, demonstration instructions, and an accurate evidence checklist.

After each phase, update `docs/progress.md` with implemented behaviour, verification actually performed, unresolved issues, and the next step. Keep decisions and failed/skipped tests visible so a future Codex session can resume without guessing.

## 12 Working instructions for Codex

- Proceed with the settled Windows 11, VS Code, Bootstrap, and MVC/API direction. Do not repeatedly ask the owner to choose an OS/editor again or require Visual Studio IDE. P&DC is primary; OOAD uses the same system.
- Use Windows PowerShell commands for owner-facing steps. Inspect prerequisites before installing duplicates, and do not infer completion from an earlier machine setup.
- Preserve the supplied archive and legacy reference material. Do not overwrite or delete them to make room for the new solution.
- Inspect source before changing it. Recheck the compiled DLL and reporting queries; do not merely copy the old SQL into API controllers.
- Use current official documentation to resolve version-specific API behaviour and pin actual versions. Do not assume package names and APIs from memory are current.
- Never commit real credentials, production customer data, private signing keys, or encryption keys. Use configuration placeholders and an explicit local seeding process.
- Do not run destructive database scripts against an existing database. Work with documented development databases; migration/import of real data needs a backup and verified mapping.
- Do not deploy publicly, provision paid services, or send external messages merely because the project aims for portfolio quality. Local implementation is the authorized baseline.
- Build runnable increments. Avoid a large skeleton containing routes that return fake success while required workflows remain unimplemented.
- Report precisely what was built, what tests ran, what failed or was skipped, and why. Never label missing SDK/container/database access as a passing test.
- Keep asynchronous I/O, concurrency correctness, and measured CPU parallelism conceptually separate. Do not add `Task.Run` around blocking database calls to claim compliance.
- Use the SRS acceptance criteria to identify completion. If scope must change, preserve teacher requirements and explain the tradeoff instead of quietly removing difficult cases.

## 13 First-session deliverable

Begin by producing a brief verified inventory of the archive and the freshly installed Windows/VS Code development environment, identifying missing prerequisites and discrepancies with this handoff. Then start the first runnable increment: separate solution, service boundaries, configuration/migrations foundation, and MVC shell. Keep progress and requirements evidence in the repository as implementation proceeds.

At the time of this handoff, **the original application has been reviewed and the successor specified; the successor's implementation, execution, tests, benchmark results, and deployment remain future work.**
