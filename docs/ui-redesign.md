# UI redesign — version 1.2

Activated by the owner on **4 November 2026**. On **9 November**, the owner reported the refreshed archive working as intended/as the previous archive with the new UI, and requested moving to OOAD. Implementation/local verification and this owner feedback are recorded; remaining cross-Windows recovery and precise recipient IDE acceptance checks stay open. See [the OOAD plan](ooad/README.md). Hosting follows later.

## Direction

Build a practical computer-store workspace: a dark green navigation rail, a light neutral work area, readable task labels and clearly aligned product/stock figures. Preserve the text CZone name without restoring the removed template logo. Keep MVC, Bootstrap, local assets and the existing role/security/business contracts.

The reference is the everyday stock-and-sales workflow, rather than a promotional dashboard. Use product names, SKUs, prices, availability and task links as the structure. Remove implementation milestone content from the product interface. Synthetic demo data remains identified honestly.

## Scope and sequence

- [x] Pass 1: shared shell, typography/controls, Inventory list and Overview. Desktop/mobile layouts, roles, real filter submission, product links, empty-state recovery and existing catalog forms passed the checks below.
- [x] Owner feedback received 9 November: refreshed archive working with the new UI; no further UI change requested before moving to OOAD.
- [x] Pass 2: brands/categories, product details/editing/stock/image workflows and sign-in/account screens. Scoped verification is recorded below.
- [x] Pass 3: checkout/cart, order history/detail, payment/pending/error/receipt and reports/audit/staff screens.
- [x] Run affected workflow, keyboard/focus, sampled contrast and 390/768/1366 checks; verify published local assets. Scope and print/accessibility limits are recorded below.
- [x] Regenerate minimal Visual Studio source archives with the checked UI and repeat exact extracted-package checks. Existing delivered archives keep their original bytes and verification history. See the 6 November package refresh below.
- [ ] Remaining exact-recipient Visual Studio/debug/stop details remain separate from the owner's 9 November working-UI report. Regenerate/recheck only if feedback changes delivered files.

## First-pass design rules

- Primary action: pine `#176247`; navigation background `#192e25`; text `#22332b`; secondary text `#56635c`; work area `#f5f6f2`; borders `#dce1da`.
- Keep Segoe UI/system fonts locally available, suitable for the Windows store-workflow environment. Increase ordinary form/table/navigation text to roughly 14–15 px rather than the previous 10–13 px supporting text.
- Use one clear page title. Put related actions beside it; avoid decorative uppercase kickers on redesigned screens.
- Inventory: product/SKU hierarchy, price/quantity alignment, text status, low-stock warning, explicit filters and a direct product link. Scroll wide tables inside a named, keyboard-focusable region on small screens.
- Overview: compact labelled figures from the existing API data, recent orders, role-appropriate quick actions and actual service readiness. No invented sales or charts.
- Use native controls and the existing Bootstrap Icons. Keep clear focus/hover/disabled/error/empty states and respect reduced-motion preferences.

## Verification

`scripts/Test-UiRedesign.ps1` runs the focused browser checks against the existing isolated test profile, after strict SQL TLS/isolation verification. It owns and stops its temporary four-service app set. It reads seeded products and exercises browser navigation/filtering without creating orders or changing stock.

The broader existing catalog-form regression remains available through `scripts/Test-CatalogForms.ps1`. Screenshots are private, ignored evidence under `.local/redesign-browser/`; no credentials or test-browser profiles belong in the release archive.

Superdesign was suggested by the owner. Its skill was not exposed for the first pass; on 6 November it became available, but the required bare CLI preflight failed because `npx` is not installed. No Node toolchain, remote canvas, dependency or generated asset was added. Work continued with the existing Bootstrap/browser workflow and available Impeccable guidance. The earlier optional Impeccable context launcher could not create its engine cache; repository context was read directly instead.

### First-pass results — 4 November 2026

- Debug solution build passed with zero warnings/errors. Fresh Release MVC publish and source/published local CSS/JS/fonts/license hashes passed.
- Focused UI run passed 24 page/viewport cases: sign-in, Admin Overview/Inventory/add-product/checkout/sales report at 390/768/1366; empty Inventory at 390/1366; Cashier and InventoryManager Overview/Inventory at 1366. Checks cover no page overflow, local assets, sampled main-content text contrast, skip link and mobile navigation focus/Escape restoration. Actual filter submission preserved descending/all-status context; product-name navigation and empty recovery controls passed. This is scoped evidence, not full accessibility certification or a new checkout/payment correctness run.
- Existing catalog regression passed 12 inventory list/detail/edit/stock layouts and 22 catalog lifecycle layouts, actual role/form/image/stock/deletion checks, plus eight create-reference/delete and eight reassignment/delete SQL races. Synthetic fixtures were cleaned by the existing harness.
- All three test database connections passed trusted encrypted TCP and service isolation. All 203 legacy reference hashes matched. PowerShell parsing and Git whitespace checks passed.
- Owned test apps stopped; no listeners remained on 7100–7103 or 7110–7113, the test ownership file was removed and SQL Server was left Running. No migration, normal-profile business edit, archive regeneration, commit or push occurred.

Final focused screenshots/results: `.local/redesign-browser/7b47f1e8be0e4612b70904b391a94953/`. Final publish: `.local/redesign-publish-final/`. Selected desktop/mobile Inventory and Overview captures were visually inspected. Earlier focused runs failed because the new harness expected pre-redirect checkout/report paths, then assumed lowercase query field names; corrected to final routes and case-insensitive field comparisons. Those failed runs are not counted as passes.

### Second-pass results — 6 November 2026

The catalog now has a Brands/Categories switch, a separate entry editor and clearer list/filter structure. Product editing uses labelled fieldsets for details, placement, price/stock and availability. Product detail separates image management, price, stock and description; an absent image has a neutral placeholder. Stock adjustment groups the signed quantity, reason, examples and retry guidance. Existing form fields, permissions, versions, request keys and return filters remain in use.

Sign-in/recovery/reset use a focused account layout with text CZone branding. My account stays within the authenticated workspace. Password visibility buttons have labels, pressed state, keyboard activation and remasking on submit/pageshow. No password is written to browser storage. This UI pass does not change API authentication or password policy.

- Debug solution build: passed, zero warnings/errors. Fresh Release MVC publish and all required source/published local asset hashes: passed.
- Focused browser run: **51** page/viewport cases passed. It retains the first-pass checks and adds details/edit/stock, both catalog sections and My account at 390/768/1366; recovery/reset at those widths; plus narrow-screen sign-in/recovery/reset validation errors. It verifies scoped overflow/contrast/local assets/focus checks, three-role controls, real filtering/navigation, password visibility by click/Enter and remasking through a synthetic persisted-pageshow event. The event check is not a claim of actual browser-history/BFCache recovery. Failed sign-in retains the username, clears/masks the password and focuses the error summary. Invalid recovery/reset forms were used; no real reset email or password change was performed.
- Final catalog regression: **12** inventory journey and **22** catalog lifecycle layouts passed, with actual MVC creation/edit/image/stock/availability/deletion, version/antiforgery/role checks and **16** real SQL reference/deletion races. Fixtures were cleaned by the harness.
- Strict encrypted SQL connectivity/isolation passed for all three test databases. All 203 legacy reference hashes matched. The final source diff passed whitespace checks.
- Desktop/mobile captures were visually inspected in two bounded rounds. The correction batch fixed native fieldset legend spacing and replaced the old no-image cube in the product view. Earlier keyboard checks failed because the driver omitted Enter's carriage-return text; the corrected driver and final run passed. Failed runs are not counted as successes.

Final screenshots/results: `.local/redesign-browser/3f76a5f874d34eb4bcbef944a372b822/`. Final publish: `.local/redesign-pass2-final-publish/`. Apps started for these checks were stopped; SQL Server was left running. No migration, normal business-data edit, source archive regeneration, commit/push or public deployment occurred. Checkout/payment/receipt/report/staff/audit redesign and final whole-flow review remain pass 3; older CI/archive results do not cover this working tree.

### Third-pass results — 6 November 2026

Checkout now has a bounded product-search table, a separate cart and labelled Customer/Payment groups. Existing cart IDs, POST fields, exact-money calculations, request keys, polling and authoritative server checks remain in use. History links directly to orders and separates totals from due amounts. Detail pages group customer/status metadata, saved items, balance, cash entry and payment history. Empty cash history is explicit. Pending/retry pages keep their original safe retry/cancel behavior with clearer copy.

Receipts use a single paper-style sheet with customer metadata, saved items and aligned totals. Mobile item tables have a scroll hint. Print CSS hides navigation, controls, hints and even a focused skip link; print tables expand instead of clipping horizontally. Sales/stock reports have consistent navigation, compact real-data summaries and aligned figures; staff forms and audit lists use the same workspace conventions. Friendly payment-state labels change presentation only; query/API values remain unchanged.

- **66 focused page/viewport cases passed**, including staff creation/listing, stock reports, audit and order history in addition to the earlier slices. Checks include local assets, sampled text contrast, overflow, focus/menu behavior, real filters/navigation, role controls and password visibility/validation.
- **Full usability/business suite passed**: actual cart search/add/submit, exact displayed totals, pending-to-confirmed polling and masked phone; fully reserved stock; reordered search responses/search outage; pending polling outage/cancellation; history/receipt and actual cash submission; same-payment API-outage retry; receipt masking/print styles; reports, filtered export, invalid dates, dependency outages, three-role denials and account/staff validation. Tests also verified concurrent payment replay/overpayment, restart persistence, ledger totals, Karachi midnight semantics, safe CSV and actual 5001-row export rejection. Isolated fixtures were cleaned by the harness.
- After visual corrections, the **business/history/receipt/report suite passed again**. The correction batch hid the focused skip link from print, added the item-table hint and explained empty cash history. A subsequent screenshot-only harness correction captures the explicit print viewport rather than the browser's scrollbar-trimmed content width. Measured print-media width and document scroll width were both **1366 px**, with no horizontal overflow. The full receipt image was inspected. This is screen/print-media evidence, **not a physical-printer or paginated-PDF verification**.
- Debug solution and test-project builds passed with zero warnings/errors. Fresh Release MVC publish and local asset hashes passed under `.local/redesign-pass3-final-publish/`. All three strict SQL TLS/isolation checks passed. Idempotent test setup preserved existing accounts/keys/catalog; all databases were up to date and no migrations were applied. All 203 legacy hashes matched; final diff whitespace checks passed.

Stable selected screenshots and safe result summary: `.local/redesign-pass3-proof/0467862cc1c54e4aa05dde1e79484708/`. The full focused capture is `.local/redesign-browser/1406efb238b74de5a7c14a28b3b80bbe/`; business captures are `.local/usability-browser/` and `.local/milestone4-browser/` (latest receipt-print image supersedes the earlier pre-correction print capture). No normal-profile business edit, server-setting change, new migration, archive regeneration, commit/push or deployment occurred. Owned app sets were stopped; no CZone listeners remained on 7100–7103/7110–7113, no test ownership file remained, and SQL Server stayed Running.

The three implementation slices are complete within these checks. Owner visual feedback/final adjustments and regenerated, verified minimal Visual Studio archives remain open. Existing hosted CI and shared archives still refer to the older implementation; do not treat them as evidence for these uncommitted UI changes. Full accessibility certification, new benchmark/alert proof and cross-Windows recovery were not repeated by this UI pass.

### Redesigned archive refresh — 6 November 2026

The owner authorized continuing to packaging. Current minimal RAR/ZIP: `artifacts/handover/20261106-155921-5eef06e8/`, **167 files / six projects**, including all UI slices and the focused account layout. The unused disabled Home/NewOrder preview is excluded from handover (and was removed from the repository on 31 December 2026); the route's redirect to real checkout was verified. The guide includes first-run and same-PC/user update instructions without resetting data or credentials. Required source/assets/licenses/setup remain; private/generated/test/developer/course/monitoring/recovery files stay out.

Exact ZIP/RAR extraction/hashes passed. The exact ZIP passed locked restore, zero-warning Debug/Release builds, EF-only restore, Visual Studio MSBuild, packaged SQL TLS/isolation inspection, four test-profile ready hosts, real sign-in/page reads and exact custom CSS/JS response hashes. Safe result: `.local/archive-checks/da2282cc75a643238f8be4217d17fdbd/result.json`. Source provenance outside the archive matches 165 working-tree source/template hashes plus two derived files; this includes **uncommitted changes**, not just base commit `c2dafee` and not a new hosted CI pass. The earlier 168-file candidate is superseded, not deleted.

See [archive-scope.md](archive-scope.md) for checksums and sharing paths. All archive-owned apps stopped; SQL remains running. Earlier delivered archives/legacy files were preserved. No initialization/migration, normal business-data edit, certificate/server-setting change, commit/push or deployment occurred. Fresh recipient IDE acceptance of this exact UI revision, owner visual feedback and the previously deferred recovery/OOAD/hosting work remain distinct.
