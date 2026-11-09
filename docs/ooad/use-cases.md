# CZone requirements and use-case specifications

Course 120751. These specifications describe the implemented single-store staff application at source commit `a7601c0`, reviewed on 9 November 2026. The proposed requirements in the original proposal are reconciled with the design in [proposal-review.md](proposal-review.md).

## Scope and stakeholders

The store owner needs reliable stock, sales, balances and controlled staff access. Admin oversees accounts and operations; InventoryManager maintains the catalog and physical stock; Cashier records sales and payments. A customer supplies purchase/contact information but does not use this staff application. A maintainer operates the software and investigates failures. The evaluator assesses the requirements, models, working software and evidence. These are responsibilities, not an invented allocation of work between the two students.

The system boundary includes MVC, Identity, Inventory and Orders APIs and their owned persistence. The Orders machine identity is an internal collaborator, not another staff role. The local mail sink supports recovery. Public shopping, customer accounts, payment gateways, suppliers, multiple branches, refunds and confirmed-sale deletion are excluded. Public cloud deployment is future work.

## Role matrix

| Goal | Admin | InventoryManager | Cashier |
| --- | --- | --- | --- |
| Authenticate, own password, browse products | Yes | Yes | Yes; active catalog |
| Maintain catalog/images and adjust stock | Yes | Yes | No |
| Orders, additional cash, receipts | All orders | No | Own orders |
| Sales report/export | Store-wide | No | Own sales |
| Stock report/export | Yes | Yes | No |
| Staff administration and business audits | Yes | No | No |

An account can hold multiple roles. The API enforces permissions even if a user constructs a direct URL or request. Login is a precondition for protected use cases; it is not modeled as a mandatory included operation executed again for every click. Recovery is available before authentication. Diagrams show separate goal views rather than artificial staff-role inheritance.

## Business rules

| ID | Rule |
| --- | --- |
| BR-01 | Money is PKR, C# decimal and SQL decimal(18,2); rounding uses two decimal places, AwayFromZero. |
| BR-02 | Positive order quantities; at most 100 distinct products after duplicate-line normalization. |
| BR-03 | Available = OnHand - Reserved; 0 <= Reserved <= OnHand. |
| BR-04 | Inventory reserves every line in one local transaction or rolls back all lines. |
| BR-05 | Subtotal is the sum of authoritative quantity × price snapshots; 0 <= discount <= subtotal. |
| BR-06 | GrandTotal = Subtotal - Discount; PaidAmount equals committed cash entries; Due = GrandTotal - PaidAmount >= 0. |
| BR-07 | Confirmed sales keep their item terms; additional payments do not edit those terms. |
| BR-08 | Only Pending can be cancelled. Cancellation competes with persisted Confirming intent. |
| BR-09 | Same request key and equivalent input return the saved result; different input conflicts. Keys and results survive restart. |
| BR-10 | Cashier access is restricted by server-set CreatedByUserId, including direct detail, payment, receipt and export requests. |
| BR-11 | Full phone is encrypted and appears only on authorized detail; lists, receipts and exports use masking. Passwords are hashed and never recovered. |
| BR-12 | Catalog edits require the version read. Delete only unreferenced brands/categories; otherwise deactivate while retaining history. |
| BR-13 | Stock adjustments use a nonzero signed delta and a reason, and cannot reduce physical stock below reserved stock. |
| BR-14 | The last active Admin cannot be disabled/demoted. Issued JWTs have the documented bounded expiry window. |
| BR-15 | Sales reporting uses confirmation time; cash reporting uses payment time. Dates are interpreted in Karachi time. |
| BR-16 | Timeout does not prove remote rollback. Persisted intent and terminal reservation outcomes govern recovery. |

## UC-01 Sign in and sign out

**Actor and trigger:** any staff member submits credentials or selects Sign out. **Preconditions:** for sign-in, an eligible seeded/Admin-created account exists; no public registration. **Success:** an authorized server session is established, or the current session is removed on logout. **Failure guarantee:** no usable session is issued on rejected credentials.

1. Staff enters username and password in MVC.
2. Identity locates the account, checks active/lockout status and verifies its password hash.
3. Identity issues a signed user JWT with the permitted roles and expiry.
4. MVC keeps the JWT in its server ticket store and gives the browser a protected session-reference cookie.
5. On Sign out, MVC removes the ticket and clears the browser session cookie.

**Alternatives:** unknown, disabled, locked or incorrect credentials produce a generic failure; excessive attempts are limited. An unavailable Identity API produces an error, not a fake login. MVC restart loses cached tickets and requires sign-in again. Logout does not revoke an already copied API token; its remaining validity is bounded by expiry.

## UC-02 Change or recover a password

**Actor and trigger:** staff changes their own password or requests account recovery. **Preconditions:** change requires sign-in and current password; reset requires an eligible account and a valid delivered token. **Success:** supported Identity hashing replaces the credential; a reset token cannot be reused. **Failure guarantee:** no existing password is disclosed.

1. For a change, staff provides current and new passwords; Identity validates and records the change.
2. For recovery, the person submits their email; the public response is generic regardless of eligibility.
3. An eligible account receives a token link through the configured local development mail channel.
4. The person follows the link and submits a policy-compliant new password.
5. Identity validates the token and commits the password change and audit.

**Alternatives:** incorrect current password, invalid/expired/used token, disabled account or password-policy rejection leave the credential unchanged. Delivery failure still uses the generic public acknowledgement. The diagrams do not invent an Admin-only reset button: the current Staff controller has list/create/role/status actions; recovery is the common account flow.

## UC-03 Browse products and availability

**Actor and trigger:** signed-in staff opens Inventory or searches products while entering an order. **Preconditions:** valid staff session. **Success:** only permitted catalog data, current prices and availability are shown. **Failure guarantee:** unavailable dependencies are not displayed as zero stock or invented results.

1. Staff supplies search, classification/status filters, sorting or a page.
2. Inventory validates the query, applies permitted visibility and returns a bounded page.
3. MVC presents SKU/name, price, stock availability and relevant actions.
4. Staff may inspect a permitted product and image.

**Alternatives:** no matches shows an empty state; invalid filters fail validation; API outage offers feedback/retry. Cashier browsing is restricted to the active catalog. Displayed stock is a snapshot; checkout rechecks it atomically.

## UC-04 Maintain products and images

**Actor and trigger:** Admin or InventoryManager creates/edits a product or replaces its image. **Preconditions:** catalog-edit permission; existing references for brand/category; version token for updates. **Success:** valid product changes or a sanitized image are stored with the new version. **Failure guarantee:** a stale form cannot silently overwrite a newer edit.

1. Staff enters SKU/name/classification, positive price, optional description and reorder threshold.
2. Inventory validates normalized SKU uniqueness and references.
3. Creation may set initial stock; later physical changes use UC-06.
4. Update submits the version previously read; Inventory saves and records the audit.
5. For an image, Inventory validates content/size/pixels, decodes and rewrites it as PNG under controlled storage.

**Alternatives:** duplicate SKU, invalid data or missing reference fails; stale version returns a conflict requiring reload. Invalid/oversized image is rejected. Deactivation blocks new reservations while existing reservation/item snapshots retain their terms. Arbitrary product deletion and direct stock editing are not offered.

## UC-05 Maintain brands and categories

**Actor and trigger:** Admin or InventoryManager adds, renames, activates/deactivates or requests deletion of a classification. **Preconditions:** catalog-edit permission and version token for mutation of an existing entry. **Success:** the lookup is updated, or an unused lookup is deleted. **Failure guarantee:** referenced product/history relationships are preserved.

1. Staff opens Brands or Categories, retaining applicable filters.
2. Staff submits a trimmed, unique name and state, or confirms deletion.
3. Inventory validates normalization, version and references within its database operations.
4. The system saves the change and audit, then refreshes the list.

**Alternatives:** duplicate name and stale version fail. A referenced lookup cannot be deleted; the UI explains deactivation. Concurrent product creation/reassignment cannot create an orphan during deletion. Deactivation blocks new reservations without undoing existing allocations.

## UC-06 Adjust physical stock

**Actor and trigger:** Admin or InventoryManager records a counted stock change. **Preconditions:** existing product; nonzero signed delta, reason and request key. **Success:** stock, adjustment and audit commit together once. **Failure guarantee:** physical stock remains nonnegative and covers all reserved units.

1. Staff selects a product and enters a positive receipt or negative correction with its reason.
2. Inventory validates input and checks actor/key replay.
3. One local transaction conditionally changes OnHand only if the new value satisfies the stock bounds.
4. It inserts the adjustment and audit and commits.
5. MVC shows the saved change and updated product.

**Alternatives:** missing product or insufficient unreserved stock fails. Same-key same-input replay returns the original adjustment. Changed input conflicts. A concurrent duplicate insert rolls back its stock update before loading the original result. See activity 03b.

## UC-07 Create a sales order

**Actor and trigger:** Admin or Cashier submits the cart. **Preconditions:** sales permission; customer name/mobile, positive cart quantities, nonnegative discount/cash and stable request key. **Success:** a Confirmed order has authoritative item terms, correct stock effect and at most one initial cash entry. **Minimum guarantee:** once accepted, the original order ID and recovery intent persist even if the response is lost.

1. Staff selects products/quantities and enters customer details, fixed discount and initial cash. The browser displays an expected total.
2. Orders normalizes input and checks the actor/key fingerprint. It persists Pending intent, cart and encrypted phone before contacting Inventory.
3. Inventory reserves all lines in one transaction and returns sale-time snapshots.
4. Orders calculates authoritative totals and checks discount, initial cash and the expected total.
5. Orders persists item snapshots and Confirming/Commit intent, competing with cancellation through concurrency control.
6. Inventory commits the same reservation, reducing OnHand and Reserved exactly once in effect.
7. Orders commits Confirmed status, initial payment if positive and audit together.
8. MVC shows confirmation; if unfinished, it shows the stable Pending/Confirming order and polls its status.

**Alternatives:** malformed input fails before acceptance. Stock shortage rolls back the all-line reservation. Changed prices, invalid discount or overpayment fail the order and persist release work; staff reviews values and starts a fresh request/key. Equivalent replay returns the existing order; a changed payload conflicts. If the request budget expires, a 202/status URL can be returned while the worker continues. A lost commit reply is resolved by inspecting the reservation, never by assuming failure. See activity 03a, sequences 04a/04b and states 05a/05b.

## UC-08 Cancel an eligible pending order

**Actor and trigger:** Admin or the order's Cashier selects Cancel on unresolved work. **Preconditions:** visible order, still Pending when the atomic update executes. **Success:** Cancelled with durable release intent; any allocation is eventually released or known expired. **Failure guarantee:** cancellation cannot undo a Confirming/Confirmed sale.

1. Orders checks ownership and conditionally changes Pending to Cancelled in a local transaction.
2. Release intent and audit are committed before returning the status.
3. Reconciliation asks Inventory to release the same reservation.
4. Inventory releases Active stock once, or creates an absent-row Released tombstone.
5. Orders clears the release intent after a terminal acknowledgement.

**Alternatives:** if Confirming won first, cancellation is refused. Repeated cancellation of Cancelled is harmless. A delayed reserve sees the tombstone and cannot allocate again. Dependency failure preserves release intent for retry. See sequence 04c.

## UC-09 View order history and details

**Actor and trigger:** Admin or Cashier opens Order history or a selected order. **Preconditions:** sales permission. **Success:** authorized results reflect current processing/payment status. **Failure guarantee:** another Cashier's order is not revealed through an identifier.

1. Orders validates page/date/state/payment filters and applies ownership.
2. It returns a bounded, masked history page.
3. Authorized detail loads item snapshots and payment history and decrypts the phone.
4. MVC displays applicable next actions and safe failure/retry information.

**Alternatives:** no matches is a valid empty result; inaccessible IDs return not-found behavior. Invalid filters are rejected. Missing or invalid encryption keys fail securely rather than manufacturing phone data. Payment history is bounded to the latest 100 entries with a total count.

## UC-10 Record additional cash

**Actor and trigger:** Admin or the order's Cashier submits cash against a Confirmed order. **Preconditions:** positive amount, visible Confirmed order, sufficient remaining balance and request key. **Success:** one append-only payment, paid-balance change and audit commit together. **Failure guarantee:** no overpayment or duplicate financial effect.

1. Orders validates money/key, begins a transaction and acquires the order's transaction-owned payment lock.
2. It loads the visible order and checks the payment key before any balance mutation.
3. A new payment requires Confirmed state and an amount no greater than current due.
4. Orders inserts the cash entry, increases PaidAmount and records an audit, then commits.
5. MVC displays the payment and new balance.

**Alternatives:** identical replay returns the original payment, even after settlement. Changed amount/recorder/kind conflicts. Another concurrent payment may consume the balance first; the second is rejected if excessive. An uncertain response is retried using the same key. No stock change occurs. See sequence 04d.

## UC-11 Print a receipt

**Actor and trigger:** Admin or the order's Cashier opens Print receipt. **Preconditions:** visible Confirmed order. **Success:** an itemized, masked receipt view is available to the browser print function. **Failure guarantee:** no unconfirmed receipt and no phone decryption in the receipt path.

1. Orders checks visibility and Confirmed state.
2. It returns order/item snapshots and the current paid/due amounts, with masked phone.
3. MVC renders the paper-style view and print CSS hides navigation/actions.
4. Staff invokes the browser's print command.

**Alternatives:** fully unpaid or partially paid Confirmed orders can still have receipts. Other-user or unfinished orders are denied. Browser/physical-printer settings are external; recorded print-media verification is not proof of a physical printout.

## UC-12 View and export reports

**Actor and trigger:** permitted staff opens Sales or Stock reports and selects filters/export. **Preconditions:** sales access for Admin/own-order Cashier; stock access for Admin/InventoryManager. **Success:** authorized, filtered aggregates or CSV rows are returned. **Failure guarantee:** no cross-user sales disclosure or misleading fabricated totals.

1. Staff selects valid date/catalog/low-stock filters.
2. Orders reports confirmed sales by confirmation time and cash by payment time; Inventory reports stock.
3. APIs apply role/ownership restrictions and return actual data.
4. On export, the same access/filter rules are applied; phone remains masked and CSV cells are quoted/formula-protected.

**Alternatives:** invalid date ranges fail; an empty result is valid. Sales report windows use inclusive Karachi dates up to 366 days. More than 5000 export rows requires narrower filters. A dependency outage is displayed, not interpreted as zero business activity.

## UC-13 Administer staff

**Actor and trigger:** Admin lists, creates or changes account access. **Preconditions:** Admin permission; valid username/email/password on creation and allowed roles. **Success:** account/roles/active state and audit are committed. **Failure guarantee:** at least one active Admin remains.

1. Admin lists existing staff or opens Create/Edit.
2. For creation, Identity hashes the initial password and assigns permitted roles.
3. For changes, Identity checks the last-Admin rule in a serializable transaction, updates roles/status and security stamp.
4. MVC shows the saved result without returning the password.

**Alternatives:** duplicates, invalid roles or password policy fail. Concurrent attempts to remove the last active Admin are refused. Usernames/emails are not edited by the current Staff edit workflow. Existing issued JWTs are not instantly revoked; new issuance reflects changed access.

## UC-14 Inspect business audits

**Actor and trigger:** Admin chooses a service's audit view and filters. **Preconditions:** Admin permission. **Success:** paginated safe business metadata is shown. **Failure guarantee:** no passwords, tokens, reset links or plaintext phone are supplied as audit detail.

1. MVC calls the selected API's own audit endpoint.
2. That API validates filters and reads its owned audit table.
3. MVC displays actor/action/entity/outcome/time/trace identifiers.

**Alternatives:** unavailable services show failure independently; no matches gives an empty result. Ordinary database audit rows are not claimed tamper-proof. Diagnostic traces/metrics are separate operational tools.

## Quality requirements

Use async database/HTTP calls and scoped contexts. Protect invariants with database transactions, locks, unique constraints and rowversions. Preserve secrets/keys across restarts, use trusted HTTPS/SQL TLS, and retain durable workflow intent on timeout. Maintain keyboard feedback and responsive views at the recorded 390/768/1366 widths. Measure responsiveness using the repository benchmark methodology; do not infer parallel CPU speedup from async I/O or replace measured evidence with a target.

See [traceability](traceability.md) for requirement IDs, classes and tests, and [validation](validation.md) for what was checked while producing these models.
