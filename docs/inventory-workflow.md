# Inventory and catalog workflow review

Reviewed 1 November 2026 for V1.2-M1. This compares inspected legacy source with the web implementation; it does not infer behavior from the missing original database. The preserved extraction remains untouched and ignored by Git. Prior DLL/query findings are in [migration-notes.md](migration-notes.md).

## Legacy-to-web matrix

Legacy paths below are relative to the original `CZone 2nd attempt` directory. `PAL` means its WinForms presentation folder. `Computer.Computer` methods were inspected through the decompiled reference DLL, not executed.

| User task / inspected evidence | Web behavior | Treatment |
| --- | --- | --- |
| Brand/category add, rename and status: `PAL/UserControlBrand.cs`, `PAL/UserControlCategory.cs`, `AddBrand/ChangeBrand/AddCategory/ChangeCategory` | MVC forms call Inventory-owned APIs. Required/unique names, editor roles and rowversion checks apply. Named Deactivate/Reactivate confirmations explain effects. | Preserved and improved. |
| Lookup name search and total count: `txtSearchBrandName_TextChanged`, `txtSearchCategoryName_TextChanged` | Name search, All/Active/Inactive filters and matching/total counts. Filters remain selected across edit/save, status/delete confirmation, cancel/reload and return. | Preserved and improved; no concatenated SQL from user search text. |
| Lookup removal: `btnRemove_Click`, `RemoveBrand/RemoveCategory` | Confirmed deletion only when no product currently refers to the entry, including inactive products. Audit survives; SQL foreign keys prevent dangling references. Used entries offer Deactivate and a link to all related products. | Deliberately constrained to preserve history. Original live FK/trigger behavior is unknown. |
| Product create, brand/category selection, rate and stock: `PAL/UserControlProducts.cs`, `AddProduct` | SKU, name, decimal price, initial stock, reorder threshold and lookup IDs. A product is orderable only when its own status and both lookups are active and stock is available. | Preserved with explicit availability rules. |
| Product photograph: `ImageUpload`, `AddProduct/ChangeProduct` image arguments | Authenticated upload with size/pixel limits and real format decoding; stored as a clean PNG outside the public web root. Placeholder before upload. | Improved; image upload is separate from product creation. |
| Product find/edit: product name search and `btnChange_Click` / `ChangeProduct` | Product name/SKU, brand/category/status filters and pagination; version-checked metadata edit. SKU and stock cannot be overwritten through the metadata DTO. | Preserved and separated by responsibility. |
| Quantity changed through the legacy edit form's numeric control | Signed, reasoned, idempotent stock adjustments; available stock cannot become negative or fall below reservations. | Deliberately changed for concurrency and audit. |
| Product removal: `btnRemove_Click` / `RemoveProduct` | Product deactivation/reactivation retains stock and history; product hard-delete is outside the approved baseline. | Deliberately changed. |
| Order stock changes: reviewed `SaveOrder` inserts only a summary; original triggers unavailable | Inventory owns durable reserve/commit/release; Orders owns immutable confirmed snapshots/payments. | New explicit behavior; no claim that legacy triggers were recovered. Existing checkout evidence is carried forward. |

## Findings addressed in V1.2-M1

1. Status changes were hidden inside an Active checkbox. Named actions now open a confirmation describing how new orders are affected; the actual mutation remains an antiforgery-protected POST using the reviewed version.
2. Lookup lists had no search/status filters. The MVC list now filters the existing complete editor lookup response; selector API contracts remain unchanged. Lookup pagination is not introduced without evidence it is needed. Product pagination already exists.
3. Leaving an action discarded lookup filters. Search/status values now travel as bounded, validated route/form values. Return links are generated locally; no arbitrary return URL is accepted. A change can move an entry out of the current filter, so success feedback and the filtered empty state explain what happened.
4. A blocked delete required users to find the edit checkbox themselves. The confirmation now links directly to Deactivate and to products using the entry, including inactive products.
5. Editing a removed lookup silently opened a blank add form. The refreshed page now explains that the selected entry no longer exists.

Changing status reuses the existing version-checked `PUT` API and its `BrandUpdated`/`CategoryUpdated` audit events. The server reads the current name; a status POST cannot rename through a submitted Name field. It sends the user's reviewed version, so a concurrent rename cannot be silently overwritten. Missing target status is rejected rather than defaulting to deactivation. No new database migration or API abstraction is required.

The expanded SQL race checks exposed an existing error-handler gap: EF sometimes wraps deadlock error 1205 inside both `InvalidOperationException` and `DbUpdateException`. The shared API filter now searches the inner-exception chain for SQL errors, preserving the existing 409 `RETRY_REQUIRED` contract. It does not add automatic transaction retries. A deterministic check uses real SQL retry error 51001 inside that same wrapper shape; concurrent create/reassignment races exercise real persistence separately.

## Repeatable verification

Run `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-CatalogForms.ps1` after initializing the dedicated test profile. Docker/WSL are unnecessary for this suite. It checks the InventoryManager's actual MVC forms for catalog/product creation, lookup rename/duplicate validation, image upload, finding/filtering products, metadata edit, idempotent stock receipt/invalid subtraction, product and lookup deactivation/reactivation and unused deletion. It also checks stale/missing versions, antiforgery, API persistence and Cashier selection restrictions. The separate deletion checks cover Admin/InventoryManager/Cashier roles, active/inactive references, duplicate deletion, retained audit and SQL creation/reassignment races.

The browser subset covers populated filtered lists and delete/status confirmations at 390/768/1366 px, inactive/reactivate desktop pages, keyboard cancellation/navigation and Cashier denial. Exact measured results and corrected failures belong in [progress.md](progress.md); this document describes coverage, not a substitute for a successful run. Synthetic test stock/catalog/images are cleaned up; audit records remain.

## Follow-up in V1.2-M2

The first V1.2-M2 slice now preserves product filters across detail/edit/stock/image/error journeys, rejects non-inventory return destinations, explains unavailable product/brand/category/stock states and improves mobile catalog name/status layout. It also fixes All products silently becoming Active products in MVC/API. See [usability-review-v1.2.md](usability-review-v1.2.md) and the latest progress.md entry for actual run results.

V1.2-M2 subsequently passed the role-specific checkout/payment/report/account review, real fully reserved and compound-blocker UI cases, error/focus/keyboard paths and sampled text contrast. See usability-review-v1.2.md for the exact scope and manual assistive-technology limits; a no-overflow browser check alone does not establish complete accessibility. Operational benchmarks/alerts and Visual Studio/archive handover stay in V1.2-M3–M5.
