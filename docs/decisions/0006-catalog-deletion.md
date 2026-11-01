# 0006: Delete only unreferenced brands and categories

Date: 1 November 2026. Scope: the first implementation slice of V1.2-M1, extending CAT-01 under the owner's approved roadmap.

An incorrect or unused lookup should be removable. A lookup used by a product must remain available so that stock and sales history keep their meaning. An inactive product is still a reference. Deactivation continues to block new ordering without deleting the entry.

## Behavior and implementation

Admin and InventoryManager can use **Delete** beside a brand/category. A separate confirmation page names the entry and offers Cancel, Reload confirmation, a direct Deactivate link and navigation to all related products. Opening the confirmation or cancelling never deletes. The final MVC action is an antiforgery-protected POST; it calls the Inventory API with the reviewed rowversion as a strong `If-Match` header. A failed confirmation retains its submitted version until the user deliberately reloads. Catalog search/status filters survive these actions.

| API result | Meaning |
| --- | --- |
| 204 | Entry deleted; success audit committed in the same Inventory transaction. |
| 400 `VALIDATION_FAILED` | Missing or malformed strong version. |
| 403 | Staff member lacks catalog-editor permission, including Cashier. |
| 404 `NOT_FOUND` | Entry absent/already removed. MVC returns to the refreshed list with an explanation. |
| 409 `ENTRY_IN_USE` | At least one active or inactive product references the entry; deactivate it instead. |
| 412 `VERSION_CONFLICT` | Entry changed since confirmation; reload and review. |

Routes are `DELETE /api/v1/brands/{id}` and `DELETE /api/v1/categories/{id}`. Existing authentication, rate limiting, problem tracing and dependency failures still apply. The API's development OpenAPI document includes the required header and 204/404 responses.

The service checks references for a useful message, then uses EF's rowversion predicate for deletion. SQL's existing restrictive foreign key is the final authority when a product is created or reassigned concurrently. A lookup-delete foreign-key conflict becomes `ENTRY_IN_USE`; the transaction rolls back its success audit. Neither an application lock nor an earlier browser check substitutes for that SQL protection. No migration or new dependency is needed.

Successful deletion retains audit records. Repeated deletion returns 404 and writes no second success event. Products, stock, reservations, order snapshots and payments are never cascade-deleted. “Unused” means currently unreferenced; no historical brand/category fields are invented.

## Verification and remaining scope

`scripts/Test-CatalogForms.ps1` builds and runs the existing creation/edit regression plus `CatalogDeletionChecks` against isolated test databases. It checks real MVC cookies/antiforgery, cancellation, stale/missing versions, API roles/statuses, active/inactive references, repeated deletion and persisted audit outcomes. Concurrent product creation/deletion checks validate referential integrity and deletion/audit consistency on SQL. The browser subset checks both lookup lists and confirmation pages at 390/768/1366 px, keyboard cancellation/navigation and Cashier denial. Test fixtures are removed; audit records remain.

V1.2-M1 subsequently completed the workflow matrix, explicit lifecycle/filter actions, actual MVC daily stock journey and reassignment-race coverage. See [inventory-workflow.md](../inventory-workflow.md) and [progress.md](../progress.md) for exact final results and corrected failures, including EF-wrapped deadlocks now mapped to 409 RETRY_REQUIRED. The broader V1.2-M2 usability/accessibility review and Visual Studio/recipient-archive verification remain pending.
