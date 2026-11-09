# Viva and demonstration guide

Use this as speaking notes, not a claim that a presentation has already taken place. The original proposal lists Syed Muhammad Nihal Raza (66044) and Muhammad Affan Mirza (66019), KIET, OOAD 120751. Confirm the instructor's final cover/submission requirements before handing in; no extra rubric or personal contribution allocation has been supplied.

## A ten-minute explanation

| Time | Show | Explain |
| --- | --- | --- |
| 0–1 minute | Report overview and use-case views | One-store staff application; Admin, InventoryManager and Cashier. Customers supply details but do not use it directly. |
| 1–3 minutes | Conceptual class view, then Orders/Inventory design | An Order owns sale snapshots and cash entries. Product identity crosses an HTTP boundary; it is not a cross-database foreign key. Customer details belong to each order. |
| 3–5 minutes | Checkout activity, success and recovery sequences | Persist intent, reserve all lines, persist Confirming, commit inventory, finalize sale. A missing reply is uncertain, so inspect/retry the same reservation. |
| 5–6 minutes | Three state views | Order state, reservation state and derived payment status answer different questions. Cancellation is allowed only while Pending. |
| 6–8 minutes | Running MVC application | Browse a demo product, create a small affordable sale, show Confirmed details and receipt. Use synthetic customer details and preserve the original order if a response times out. |
| 8–9 minutes | Component/deployment diagrams | Four independent processes and three owned databases on one workstation. Monitoring containers are supporting infrastructure; this is not a cloud deployment. |
| 9–10 minutes | Traceability and one real OOP example | Connect a requirement to a use case, service and recorded test. Explain ITicketStore or BackgroundService from the actual code. State evidence limits honestly. |

## Prepare and stop the demonstration

Use the repository [START-HERE](../../START-HERE.md) and [Visual Studio guide](../visual-studio.md), or the self-contained START-HERE inside the supplied minimal source archive. A new computer needs its own explicit setup, databases, certificates and private material. Do not copy the owner's `.local` directory or credentials into a submission.

1. Complete setup beforehand and verify trusted SQL connectivity using the documented setup inspector. The missing legacy database has been replaced by service-owned migrations and synthetic seed data; it has not been recovered.
2. Keep script-launched apps stopped. In Visual Studio open `CZone.sln`, select **CZone local**, then F5. Open `https://localhost:7100` once all four services are ready.
3. Retrieve this installation's initial access privately using `scripts/Show-DemoAccess.ps1`. Do not display passwords, reset links or secret files during the presentation.
4. Use a synthetic customer name/mobile and a product with enough available stock. Choose an amount within the displayed balance. One checkout is sufficient; check Order history before retrying an uncertain submission.
5. Explain the receipt and separate payment balance. If showing a second role, sign out and use the locally configured account; do not imply an InventoryManager can create orders.
6. Stop debugging with **Shift+F5** and confirm all four application terminals/processes stop. Closing the browser alone is insufficient. If you used the PowerShell launcher instead, use its matching `scripts/Stop-CZone.ps1`.

For a read-only debugger example, set breakpoints in MVC OrdersController.Index and Orders API OrdersController.List, then open Order history. Continue promptly. Pausing a process can exceed ordinary HTTP/health-check timeouts; a TaskCanceledException during a long debugger pause is not itself evidence of corrupt stock. The prior owner-reported order reached Confirmed after continuation. Avoid breakpoints during the main checkout demonstration unless explaining recovery deliberately.

## Questions you should be able to answer

**Why use MVC and separate APIs?** MVC handles forms/views/session concerns. Identity owns accounts, Inventory owns stock and Orders owns sale completion. The split makes dependencies and failure boundaries visible for the course. Four processes add operational complexity; a smaller monolith would also be a valid design for many stores.

**Where is Customer?** In the analysis it is customer details captured for a sale. In code the name and encrypted phone fields are on Order. There is no customer account or independent customer CRUD requirement.

**Why can an Order have zero items in the design diagram?** Pending intent is saved before Inventory supplies authoritative snapshots. Confirming and Confirmed orders require one or more item rows. The conceptual completed sale still has one or more items.

**How do you avoid overselling?** Inventory conditionally updates stock inside a local transaction and reserves every line or none. Reserved stock remains covered by physical stock. Concurrent requests compete in SQL, not against a stale browser value.

**Is checkout one distributed transaction?** No. Orders and Inventory commit locally. Durable intent, stable reservation identity, replay rules and reconciliation connect those commits. We claim one business effect under the implemented protocol, not exactly-once network delivery.

**Why save Confirming before calling commit?** It records that cancellation can no longer win. If Orders crashes after Inventory commits, the worker can inspect that same reservation and finish the original sale.

**Why not mark a timeout Failed?** The remote operation may have committed before its reply was lost. A terminal reservation outcome provides evidence; a timeout alone does not.

**Why are order state and payment status different?** Confirmed means stock and sale terms were committed. Paid/PartiallyPaid/Unpaid describes money received. A receipt can be printed for an unpaid Confirmed order and shows its due amount.

**What does composition mean here?** An Order owns its item snapshots, and a Reservation owns its lines. They have meaning as parts of those aggregates. A Product is independently managed and is referenced by identifier, not owned by the Order.

**Give actual inheritance and polymorphism examples.** StaffUser extends IdentityUser<Guid>; workers override BackgroundService.ExecuteAsync. ServerTicketStore implements ITicketStore and cookie middleware uses that interface. The three audit controllers reuse a generic base while keeping separate DbContexts. Admin and Cashier are roles, not subclasses. Print/CSV do not implement the optional common exporter proposed earlier.

**Are the entity properties private?** Mostly not: EF entities use public setters. Services, transactions, locks, rowversions and database constraints enforce persisted invariants. Do not describe this as a completely encapsulated rich-domain model.

**Why preserve price/name snapshots?** A catalog rename or price change must not rewrite old receipts. Snapshot duplication is an intentional historical-data tradeoff.

**What security distinctions matter?** Passwords are hashed; phone values are encrypted because authorized detail needs recovery. The browser keeps a session-reference cookie while JWTs remain server-side. APIs enforce roles/ownership and SQL identities are restricted. Existing JWTs have a bounded validity window rather than immediate global revocation.

**What proves it works?** Point to a concrete case in traceability.md and its recorded scope in rubric-evidence.md. Diagram/schema checks prove document structure, not application correctness. Tests run previously are dated as previous results; no business suite was rerun for OOAD authoring.

**What remains outside this OOAD package?** Instructor evaluation/presentation, any newly requested submission template, deferred public hosting, and the separately recorded cross-Windows recovery/precise IDE acceptance gaps. Those do not justify marking the entire release complete.

## Suggested presentation sequence

If slides are requested later, use eight topics: problem and objectives; scope/actors; requirements/use cases; class/database design; checkout collaboration and recovery; states/components/deployment; implemented interface and test evidence; limitations and conclusions. The current report and gallery can be presented directly without requiring a new slide format.
