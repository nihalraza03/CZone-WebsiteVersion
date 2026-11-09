# OOAD proposal review

Reviewed 9 November 2026 against the supplied 26 October proposal, the root SRS/context and current source. The owner selected the proposal's seven UML model types and editable draw.io files. This is a content and implementation review; Word page layout has not been rendered or assessed. The submitted DOCX remains unchanged.

## Assessment

The proposal is suitable for CZone's OOAD work. Its single-store scope, three staff roles, workflow choices, exclusion of customer self-service and emphasis on responsibilities agree with the application. There is no need to replace the proposal or change the implementation simply to make an early conceptual model literal. Instructor acceptance cannot be inferred; no separate marking rubric has been supplied.

Use the proposal as the original plan and explain the following refinements in the final design report.

| Proposal section | Clarification for the final models |
| --- | --- |
| 4, 6, 7: Customer entity | Customer is a valid analysis concept and stakeholder, but is not a direct application actor. The implementation stores customer name and encrypted phone details on each Order; there is no Customer table, CustomerId or customer CRUD module. Label a conceptual customer-details object accordingly; do not invent a corresponding C# class. |
| 7: OrderItem references Product; Order references User | These are logical identifiers across service boundaries, not EF navigation properties or cross-database foreign keys. Item SKU/name/price are immutable sale-time snapshots. Brand/Category/Product associations are local Inventory relationships. |
| 7: Order has one or more items | Correct for the completed business sale. A newly persisted Pending Order initially holds its requested cart in CartJson and can have zero OrderItem rows; authoritative item rows are saved with Confirming intent. Use 0..* in the implementation model with a Confirming/Confirmed constraint of 1..*. |
| 7: Quantities must be positive | Order/reservation line quantities are positive. Stock adjustments deliberately allow positive or negative nonzero deltas. Maintain 0 <= Reserved <= OnHand and Available = OnHand - Reserved. |
| 5: Record payment and receipt | Split into Record cash payment and Print receipt in detailed use cases. Printing does not require a new payment or a fully paid order; it requires an accessible Confirmed order. Payments are 0..* positive ledger entries; zero initial cash creates no payment row. |
| 8: Order state separate from payment status | Show Pending, Confirming, Confirmed, Failed and Cancelled. Show reservation states separately: Active, Committed, Released, Expired. Payment status is derived from confirmed totals and payments, not a checkout lifecycle transition. |
| 9: API boundaries can expose functions | The final design has four processes: MVC plus Identity, Inventory and Orders APIs, with three API-owned databases on one local SQL instance. Orders communicates with Inventory over authenticated HTTP. MVC has no business database. |
| 9: Encapsulation protects state | Most EF entity properties have public setters. Invariants are enforced by application services, authorization, transactions, rowversions and database constraints; do not claim all invalid mutations are prevented by private entity methods. |
| 9: Print/CSV polymorphism may use a common contract | This was optional design exploration. Current receipt rendering and CSV export do not implement a common report-output interface. Actual interface/base-class examples include ServerTicketStore implementing ITicketStore, StaffUser extending IdentityUser<Guid>, and workers overriding BackgroundService.ExecuteAsync. Roles remain permissions, not subclasses. |
| 10: Development sequence | Preserve the historical proposal. Explain that final models are now being reconciled with the built system; do not claim completed UML diagrams guided earlier implementation when that evidence does not exist. |

Add Reservation, ReservationItem, CheckoutService, OrderWorkflow and ReservationService to the detailed design where relevant. They explain how stock allocation and restart recovery work; they do not require new application features.

## Suggested final-report wording

Customer information is captured as an order-specific snapshot rather than a separately managed customer account. The implementation consists of an ASP.NET Core MVC frontend and separate Identity, Inventory and Orders APIs, each API owning its database. Application services coordinate validation and persistence. Checkout uses durable order intent and Inventory reservations so interrupted requests can be reconciled safely. Staff roles are permissions, while framework interfaces and base classes provide the implementation's concrete examples of polymorphism and inheritance.

## Source mapping

- [Order, OrderItem and Payment](../../src/CZone.Orders.Api/Data/Order.cs) and [Orders mappings](../../src/CZone.Orders.Api/Data/OrdersDbContext.cs).
- [Inventory entities and mappings](../../src/CZone.Inventory.Api/Data/InventoryDbContext.cs) and [Reservation entities](../../src/CZone.Inventory.Api/Data/Reservation.cs).
- [StaffUser and Identity mappings](../../src/CZone.Identity.Api/Data/IdentityDbContext.cs).
- [OrderWorkflow](../../src/CZone.Orders.Api/Services/OrderWorkflow.cs), [CheckoutService](../../src/CZone.Orders.Api/Services/CheckoutService.cs), [ReservationService](../../src/CZone.Inventory.Api/Services/ReservationService.cs).
- [ServerTicketStore](../../src/CZone.Web/Services/ServerTicketStore.cs), [report controller](../../src/CZone.Web/Controllers/ReportsController.cs) and [sales report service](../../src/CZone.Orders.Api/Services/SalesReports.cs).

See [the OOAD checklist](README.md) for diagram scope and completion status. This documentation stays outside the minimal Visual Studio friend archive.
