# CZone design responsibilities and database model

The analysis model identifies business concepts. The design model maps them to actual C# classes, service-owned persistence and HTTP collaborators. Class diagrams show selected members, not every framework property or overload. `+` denotes public, `-` private and `#` protected; an empty entity operation compartment does not imply missing business behavior. The application services implement that behavior.

## Responsibility and collaboration cards

| Class or component | Responsibility | Main collaborators |
| --- | --- | --- |
| CZone.Web controllers and Razor views | Collect/validate form data, preserve retry keys, display results and errors | CZoneApiClient; API DTOs; ServerTicketStore |
| CZoneApiClient | Send configured HTTP requests and translate responses into ApiResponse<T> | HttpClient; current server authentication ticket |
| ServerTicketStore | Keep tokens/tickets in a server memory cache behind a browser cookie reference | ITicketStore; IMemoryCache; cookie middleware |
| AccountService | Validate sign-in, manage accounts/roles/passwords and record audits | UserManager<StaffUser>; IdentityDbContext; TokenIssuer; DevelopmentResetMail |
| StaffUser | Extend the supported Identity user with active status and creation time | IdentityUser<Guid>; Identity role memberships |
| CatalogService | Catalog lookup/product changes, safe lookup deletion and stock adjustment | InventoryDbContext; Product; Brand; Category; StockAdjustment |
| ProductImages | Validate, rewrite, store and retrieve authorized product images | CatalogService; controlled local image storage |
| ReservationService | Atomically allocate stock and return stable terminal reservation outcomes | InventoryDbContext; Reservation/ReservationItem; WorkflowSql |
| ReservationExpiryWorker | Find due Active reservations and request expiry processing | Scoped context; ReservationService |
| CheckoutService | Normalize/accept durable intent, enforce actor-key replay, read/cancel visible orders | CheckoutRules; PhoneCipher; OrdersDbContext |
| OrderWorkflow | Advance durable Reserve/Commit/Release intent and reconcile remote outcomes | InventoryClient; OrdersDbContext; CheckoutRules; workflow lease |
| CheckoutWorker | Scan unfinished due work using fresh scopes; bound concurrent operations | IServiceScopeFactory; OrderWorkflow; BackgroundService |
| OrderHistoryService | Authorized history/detail/receipt and serialized cash recording | CheckoutService; OrdersDbContext; WorkflowSql |
| SalesReports | Build ownership-aware sales/cash aggregates and bounded exports | OrdersDbContext; ReportWindow; ReportCsv |
| PhoneCipher | Encrypt/decrypt authenticated order phone envelopes and fail on missing/tampered keys | AesGcm; persistent protected key ring; Order identifiers |
| AuditControllerBase<TContext, TAudit> | Reuse a restricted audit-reading implementation while retaining each service's context | Three service-specific AuditController subclasses |

Controllers do not contain all business logic and MVC does not query business databases. EF entities mostly have public setters; application-service boundaries and database constraints provide the principal invariant enforcement. That is the actual design, not a claim that this is a fully encapsulated rich-domain-object model.

## Relationships and multiplicities

Each Product has exactly one Brand and Category; either classification has zero or more Products. A Product has zero or more StockAdjustments and ReservationItems. A Reservation owns zero or more ReservationItems physically: normal Active/Committed reservations contain at least one, while an absent-reservation cancellation tombstone has none.

An Order owns zero or more OrderItems physically, but Confirming/Confirmed requires at least one. Before snapshots are persisted, Pending stores the requested cart as JSON. An Order has zero or more positive Payments; each Payment belongs to one Order. The API does not expose confirmed-order deletion even though local dependent rows have cascade mappings.

An OrderItem stores ProductId as a logical external reference with sale-time SKU/name/price. CreatedByUserId and RecordedByUserId are logical Identity references. There is no cross-database Product/User foreign key and no Customer table. Customer details belong to the individual Order snapshot. Staff and roles have many-to-many membership through ASP.NET Identity's join table.

## Physical database design

One local SQL Server instance hosts three databases. Each runtime API uses a distinct restricted login for its own database. Administrative setup/migrations use separate setup access; the applications are not run as `sa` or sysadmin. Migrations are the executable schema authority. SQL types below summarize the model; inherited Identity support tables are retained by the framework.

### Identity ownership

| Table or entity | Key and principal fields | Integrity and purpose |
| --- | --- | --- |
| identity.AspNetUsers / StaffUser | Guid Id; username/email normalization; password hash; stamps; IsActive; CreatedAtUtc; lockout fields | Framework account constraints; unique normalized email; no plaintext password |
| identity.AspNetRoles | Guid Id; Name; NormalizedName | Framework role definitions; three CZone roles |
| identity.AspNetUserRoles | UserId + RoleId composite key | Local FKs to users and roles; permission membership |
| identity.AspNetUserClaims, AspNetRoleClaims, AspNetUserLogins, AspNetUserTokens | Framework keys and local user/role links | Framework schema support; table existence does not imply external login is a CZone feature |
| identity.ServiceClients | string ClientId PK; CredentialHash; Scope; IsActive | Orders machine credential verifier and permitted reservation scope |
| identity.AuditEvents | Guid Id; time, actor/action/entity/outcome/trace | Safe business metadata; time index |

Last-Admin protection is implemented in a serializable application transaction; it is not a simple one-row check constraint. Password handling, stamps and reset token behavior use supported ASP.NET Identity facilities.

### Inventory ownership

| Table | Key and principal fields | Constraints and local relationships |
| --- | --- | --- |
| inventory.Brands | Guid Id; Name/NormalizedName; IsActive; rowversion Version | Unique normalized name |
| inventory.Categories | Guid Id; Name/NormalizedName; IsActive; rowversion Version | Unique normalized name |
| inventory.Products | Guid Id; SKU/NormalizedSku; Name/Description; BrandId; CategoryId; UnitPrice; OnHand; Reserved; ReorderThreshold; ImageKey; IsActive; Version | Unique normalized SKU; restricted-delete Brand/Category FKs; positive decimal(18,2) price; nonnegative reorder; 0 <= Reserved <= OnHand |
| inventory.StockAdjustments | Guid Id; ProductId; Delta; Reason; ActorId; IdempotencyKey; RequestFingerprint; time | Restricted-delete Product FK; Delta != 0; unique actor/key; 64-character fingerprint |
| inventory.Reservations | Guid OrderId PK; RequestFingerprint; State; Created/Expiry/Terminal times | State in Active/Committed/Released/Expired; OrderId is not a foreign key into OrdersDb |
| inventory.ReservationItems | OrderId + ProductId composite key; Quantity; SKU/Name/UnitPrice snapshots | Local FK to Reservation with cascade; Product FK restricted; positive quantity/price |
| inventory.AuditEvents | Guid Id; time, actor/action/entity/outcome/trace | Safe mutation metadata and time index |

Product/classification Version is an eight-byte SQL rowversion exposed as a strong version token. Physical quantities use int with overflow-aware conditional updates. Product images are controlled files rather than arbitrary executable uploads or SQL image blobs. The normalized name/SKU columns support case-insensitive uniqueness consistently.

### Orders ownership

| Table | Key and principal fields | Constraints and local relationships |
| --- | --- | --- |
| orders.Orders | Guid Id; unique OrderNumber; CreatedByUserId; IdempotencyKey; RequestFingerprint; CustomerName; encrypted phone fields; MaskedPhone; CartJson; State; Intent; totals; UTC timestamps; retry/lease/error/trace fields; rowversion Version | Unique actor/key; five legal states and four intents; nonnegative bounded totals; paid <= grand total; final totals constraint for Confirming/Confirmed |
| orders.OrderItems | OrderId + ProductId composite key; SKU/Name/UnitPrice/Quantity/LineTotal snapshots | Local Order FK with cascade; ProductId has no cross-database FK; positive quantity, price and line total |
| orders.Payments | Guid Id; OrderId; IdempotencyKey; Kind; Amount; RecordedByUserId; time | Local Order FK; positive decimal(18,2) amount; unique order/key; filtered unique order/kind for Initial |
| orders.AuditEvents | Guid Id; time, actor/action/entity/outcome/trace | Safe mutation metadata and time index |

Phone storage includes ciphertext, a 12-byte nonce, 16-byte authentication tag, key ID and format version. Encryption keys are outside SQL and Git. The name is access-controlled, not encrypted. The request fingerprint is a hash of normalized input; it is not a plaintext customer record.

The initial cart JSON records durable request intent. Later item rows capture authoritative terms. These represent different workflow phases rather than two competing authoritative price sources. PaidAmount is a stored aggregate maintained atomically with append-only payment entries; the ledger provides the component amounts. Snapshot duplication is deliberate: later catalog edits must not rewrite historical sales. These are explicit design tradeoffs, not an assertion of perfect third-normal-form storage for every field.

## Transaction boundaries

1. **Reserve:** lock the reservation identity; conditionally reserve products in deterministic order; write items/audit; commit locally or roll back every line.
2. **Confirm:** save Confirming intent before HTTP commit. After Inventory reports Committed, save Confirmed and initial cash in one Orders transaction. The two databases are never claimed to form one atomic transaction.
3. **Cancel:** conditionally update Pending to Cancelled with release intent. A racing Confirming update is resolved through rowversion/conditional writes. Unacknowledged release is retried.
4. **Additional cash:** acquire a transaction-owned per-order application lock, enforce visibility/replay/current balance, then commit payment + aggregate + audit.
5. **Stock adjustment:** conditional update and unique actor/key insertion share a transaction. A duplicate insert rolls back the preceding quantity update before replay.

The state diagrams are business processing models. Unknown network results are not failure transitions. The sequence diagrams show representative scenarios rather than an exhaustive trace of every framework call.

## OOP justification

**Abstraction:** controllers and typed DTOs present a small use-case interface to clients. Internal SQL locks, encryption envelopes and retries stay inside the responsible services. **Encapsulation:** services group operations and dependencies; private helpers hide implementation details, while transactions and database constraints protect persisted invariants. Public EF setters mean entity-only encapsulation is limited.

**Composition:** Order owns its item snapshots, and Reservation owns reservation items. They do not independently represent reusable shared sales lines. **Inheritance:** StaffUser extends IdentityUser<Guid> to add CZone state; worker classes extend BackgroundService and override ExecuteAsync. Three concrete audit controllers specialize the shared generic AuditControllerBase without sharing business data.

**Polymorphism:** cookie middleware calls ServerTicketStore through ITicketStore; the hosting framework invokes overridden worker execution. Dependency injection supplies framework/service collaborators. There is no invented `IReportExporter` or Cashier/Admin subclass tree. Reuse is justified by actual contracts, not by adding abstractions solely to mention a principle.

**Cohesion and coupling:** Inventory owns allocation, Orders owns sale completion, Identity owns account access. Their coupling is through contracts and HTTP. Shared DTOs mean changes can still require coordinated updates; this is not a claim of perfect independent evolution. The current design is intentionally small enough to explain and test.

## Source authority

- [Identity entities/mappings](../../src/CZone.Identity.Api/Data/IdentityDbContext.cs)
- [Inventory entities/mappings](../../src/CZone.Inventory.Api/Data/InventoryDbContext.cs) and [reservation entities](../../src/CZone.Inventory.Api/Data/Reservation.cs)
- [Order entities](../../src/CZone.Orders.Api/Data/Order.cs) and [Orders mappings](../../src/CZone.Orders.Api/Data/OrdersDbContext.cs)
- [Workflow SQL helpers](../../src/Shared/Api/WorkflowSql.cs), [report/audit base](../../src/Shared/Api/ReportSupport.cs), [ServerTicketStore](../../src/CZone.Web/Services/ServerTicketStore.cs)

All names and relationships above were reviewed against source. No database migration or business behavior was changed to manufacture diagram agreement.
