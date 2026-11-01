# Version 1.2 usability review

V1.2-M2 is complete within the reviewed inventory, checkout, payment, report/account and keyboard/contrast scope. This register records actual findings and verification; it does not declare the full release or assistive-technology certification complete. Historical functional checks remain in progress.md.

## First slice: inventory and catalog

| Finding | Change | Verification scope |
| --- | --- | --- |
| Product detail/edit/stock/image actions discarded the selected inventory search, brand, category, status, sort and page. | Carry a validated inventory-list return URL across links, forms, successful redirects, validation failures, Cancel/Reload and Back to results. | Actual MVC forms plus browser navigation at 390/768/1366 px. |
| Selecting All products was silently replaced by the optional parameter's Active-products default. | Explicitly preserve an empty active query value in both MVC and Inventory API; an absent value still defaults to active. | An inactive fixture must appear in MVC/API All products, and the browser return journey must retain the empty status. Cashier filtering remains enforced by the API. |
| A generic Not orderable badge gave no recovery clue. | List/details show inactive product/brand/category and stock reasons. Details link editors to the inactive lookup; edit explains the effect of choosing an inactive lookup. | Actual inactive/zero-stock fixtures plus a live checkout reserving all stock, three reserved-stock viewports and compound product/brand/reservation blockers. |
| Long lookup names wrapped into narrow vertical strips on mobile. | Show status below the name on narrow screens, use a wider name column and keep the existing native table/actions. Desktop keeps a separate status column. | Long synthetic lookup names, screenshots, computed cell width, visible status/actions, keyboard navigation and no horizontal page overflow. |

The Inventory API remains the authority for ordering and stock. Two additive product-response fields, `BrandIsActive` and `CategoryIsActive`, expose already-known lookup state so the frontend can explain the existing `CanOrder` result. There is no schema migration, new package, relaxation of role checks or new ordering rule. `ProductDetailsViewModel` keeps navigation state separate from the business DTO.

Return URLs are bounded to 2048 characters, checked with MVC's local-URL guard and restricted to the inventory list paths `/Products` and `/Products/Index`. Other destinations fall back to `/Products`. Posted URLs receive the same checks; navigation fields never confer access. When rejecting a value, the controller also removes that field's attempted model-state value because Razor otherwise prefers it over the safe model value. Tests cover external, protocol-relative, backslash, unrelated local and traversal-shaped destinations.

Exact run results, intermediate failures and shutdown checks are in [progress.md](progress.md). Repeat with `scripts/Test-CatalogForms.ps1` using the dedicated test profile. Docker/WSL are unnecessary.

## Checkout, payment, reports and account review

| Finding | Implementation / verification |
| --- | --- |
| Cart add/remove lost the next useful keyboard focus and gave no action announcement. | Focus the quantity after Add; after Remove, focus an adjacent quantity or the product search. A polite live region announces the change. |
| Cart errors combined several causes into one generic message. | Distinguish empty cart, unavailable retained lines, quantity, discount, payment and total limits; confirmation remains disabled until those checks pass. API calculations remain authoritative. |
| Overlapping product searches could display an older response. | Cancel the prior fetch and reject superseded results. Tests delay an actual search response, then verify the later real result stays visible. Search failures retain the cart/previous results and explain recovery. |
| Missing checkout/payment references could fall back to model-generated GUIDs. | Reject missing/empty references, show a focused error, disable the unsafe retry and direct the user to history/cash entries. Never replace the missing reference on that response. Normal uncertain-response retries preserve the original values/reference. |
| Server validation did not move keyboard focus to the problem. | Focus the error summary and mark server-invalid inputs. Error-page tests check that focus; ordinary pages retain their Tab-to-skip-link check. |
| Payment inputs lacked a visible current-balance limit. | Show the current due, apply a normal-entry maximum and retain readonly original values for an uncertain retry. The API still checks balance atomically; no automatic retry/new payment is introduced. |
| Stock reports required users to type internal brand/category IDs. | Populate named lookup selectors; preserve the existing API/export filter values. Review empty/error/export and role-denial paths. |
| Secondary text on the page background measured 4.37:1. | Darken shared secondary text/link/outline colors. Representative rendered main-content text is measured against its resolved background at each reviewed viewport. |
| Recovery instructions referred to a development mail sink. | Give generic staff-email/administrator guidance without revealing whether the account exists. Local demo mail remains documented separately. |

Run `scripts/Test-Usability.ps1` for the combined SQL/browser review. It reuses existing payment/report fixtures and correctness checks, then exercises checkout, real API outages/recovery, pending cancellation, fully reserved/compound availability, payments, reports, accounts and staff. All data is confined to the dedicated test profile; services are restored and test apps stopped in cleanup. See progress.md for the final result and any corrected failures.

## V1.2-M2 verification checklist

- [x] Review checkout/cart and durable pending/error/cancel feedback for Admin/Cashier, including keyboard focus, retained input and same-request recovery.
- [x] Review order history, receipt/payment flow, current-balance guidance, overpayment/error handling and role restrictions.
- [x] Review reports/exports and account/staff recovery/validation/empty states using authorized roles, actual MVC CSV and dependency outage recovery.
- [x] Exercise fully reserved stock explanation through an actual checkout reservation and review compound availability blockers.
- [x] Review keyboard/skip/mobile navigation, semantic controls/live announcements, error focus, loading states and sampled main-content text contrast; correct the measured 4.37:1 failure.
- [x] Reassess findings against real MVC/API/SQL and browser behavior; record fixes and intermediate failures before closing the phase.

Final evidence: `Test-Usability.ps1 -NoBuild` passed the payment/report SQL suite and 57 browser screen/state/viewport cases. `Test-CatalogForms.ps1 -NoBuild` separately passed the earlier inventory journey, 34 catalog/product layout cases, role/version/audit checks and 16 creation/reassignment deletion races. The Release frontend asset check passed. Services were recovered, synthetic fixtures cleaned up, and apps/Docker/WSL stopped. Exact results and failures are in progress.md.

Accessibility limits: automated contrast samples visible main-content text (up to 200 matching elements/page, using resolved solid backgrounds); it does not certify every image/gradient/hover/focus-indicator or browser-chrome color. Keyboard, labels, focus, live-region wiring and responsive states were exercised in Edge. A manual screen-reader audit was not performed. No claim of complete WCAG certification is made; retain these limits for final handover rather than treating a layout pass as certification.

Operational alert/trace/load evidence remains V1.2-M3. Visual Studio, clean setup/recovery and exact recipient archive tests remain V1.2-M4/M5.
