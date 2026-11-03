# CZone API reference and examples

This is the developer/course companion to the MVC application. It describes the implemented controllers and DTOs, not a second frontend. The minimal friend archive intentionally omits developer examples/tests; this documentation does not require replacing that archive.

## Addresses and live contracts

| App | Development | Isolated tests |
| --- | --- | --- |
| MVC | `https://localhost:7100` | `https://localhost:7110` |
| Identity API | `https://localhost:7101` | `https://localhost:7111` |
| Inventory API | `https://localhost:7102` | `https://localhost:7112` |
| Orders API | `https://localhost:7103` | `https://localhost:7113` |

Each API exposes **`GET /openapi/v1.json` in Development only**. It provides the complete generated request/response schemas, bearer policies and required concurrency headers. There is no bundled Swagger UI. `/health/live` and `/health/ready` are anonymous minimal-status probes; MVC readiness describes its host, while each API readiness probes its owned database. Healthy probes do not certify an entire checkout.

JSON uses camelCase. IDs are UUIDs; money uses decimal PKR values. List responses normally use `{ items, totalCount, page, pageSize }`, with pages starting at 1 and sizes up to 100. A stock report nests that page under `products`. Date filters use `YYYY-MM-DD` and inclusive Karachi calendar dates; sales/audit windows permit at most 366 days, defaulting to seven days ending today.

## Runnable reads without saving credentials

Start the ordinary apps through Visual Studio **CZone local**, or the repository's documented launcher, then run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\examples\api\Read-CZoneApi.ps1
```

Enter this installation's staff username/password in the credential prompt. Use the private `Show-DemoAccess.ps1` helper for initial seed credentials. Do not put credentials into command arguments, source files or screenshots. The example signs in, checks the authenticated profile, reads products/brands and verifies a product's strong ETag when one exists. Admin/Cashier also read their permitted order-history page; InventoryManager skips that route. Output contains counts/flags/roles only, without customer rows, bearer tokens or passwords. Empty catalogs explicitly skip the product-detail check.

The script's `-ForTests` switch selects ports 7110–7113; use credentials from that separate installation, not ordinary demo passwords. It changes no business records; sign-in itself uses the supported authentication flow. Requests retain normal certificate validation. Tokens/password strings remain private in process memory; clearing variables does not guarantee erasure of immutable/framework buffers.

For an automated developer check with existing isolated databases:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-ApiReference.ps1
```

This verifies SQL TLS/isolation first, acquires the integration lock, starts only owned test apps, checks live contracts/reads/security, and runs the actual PowerShell example for all three roles. It stops its apps in `finally`. It does not initialize databases, change certificates, start Docker or run the full mutation/concurrency suite. `-NoBuild` reuses current Debug outputs. Exact executed results and any failure are recorded in [progress.md](progress.md); adding this guide alone is not a live test pass.

## Authentication and roles

Staff login is `POST /api/v1/auth/login` with `{ "username": "<staff-name>", "password": "<private-password>" }`. A successful response contains `accessToken`, `expiresAtUtc` and `user`. API clients send `Authorization: Bearer <access-token>` on protected requests. Tokens are RS256-signed, expire after 10 minutes and have 30 seconds of validation clock tolerance; there are no refresh tokens. Password/role changes do not instantly revoke an already issued JWT. Browser users use MVC's Secure/HttpOnly cookie reference; MVC retains the token server-side. Do not store tokens in browser storage or page HTML.

| Identity route | Access and behavior |
| --- | --- |
| `POST /api/v1/auth/login` | Anonymous; supported staff password/lockout checks. |
| `POST /api/v1/auth/service-token` | Anonymous credential exchange for `czone-orders`; request is `{ clientId, clientSecret }`. Its machine token has reservation scope and no staff roles. The MVC browser never receives this secret. |
| `GET /api/v1/auth/me` | Human staff token; current account/profile lookup. |
| `POST /api/v1/auth/change-password` | Human staff; `{ currentPassword, newPassword }`. |
| `POST /api/v1/auth/forgot-password` | Anonymous; `{ email }`. Generic **202** response for known/unknown accounts; link goes to the configured private local mail sink, never the response. |
| `POST /api/v1/auth/reset-password` | Anonymous; `{ userId, token, newPassword }`; successful **204**, invalid/expired/reused request **400**. Ordinary lifetime is 15 minutes; the isolated test profile uses five seconds. |
| `GET /api/v1/users`, `GET /api/v1/users/{id}` | Admin only; paginated list or profile. |
| `POST /api/v1/users` | Admin; `{ username, email, password, roles }`. |
| `PATCH /api/v1/users/{id}` | Admin; `{ isActive, roles }`; last active Admin cannot be removed/demoted. |
| `GET /api/v1/audit` | Admin; this API's own audit events. |

Role names are **Admin**, **InventoryManager**, **Cashier**. InventoryManager's seed username is `inventory`. An Admin staff token still cannot call machine-only reservation routes. A machine token cannot browse the staff catalog or act as a human cashier. Login/recovery endpoints share a per-process/IP rate limiter; 429 means wait rather than retrying in a tight loop.

## Inventory routes

| Route | Access / required input |
| --- | --- |
| `GET /api/v1/products` | Staff. Filters: `page`, `pageSize`, `search`, `brand`, `category`, `active`, `sort`, `descending`. Default active=true; editors can request `active=` for all statuses. Cashier visibility remains server-restricted. |
| `GET /api/v1/products/{id}` | Staff, subject to visibility; returns `ETag` equal to quoted `version`. `available = onHand - reserved`; `canOrder` also reflects lifecycle status. |
| `POST /api/v1/products` | Admin/InventoryManager; CreateProductRequest, including `sku`, `initialStock`, price, brand/category IDs and reorder threshold. |
| `PUT /api/v1/products/{id}` | Admin/InventoryManager + **If-Match**. UpdateProductRequest; SKU/OnHand/Reserved/image key cannot be mass-assigned. Deactivate/reactivate with `isActive`; there is no product-delete API. |
| `POST /api/v1/products/{id}/stock-adjustments` | Admin/InventoryManager + **Idempotency-Key**; `{ delta, reason }`, reason at least five characters. Atomic stock validation; no If-Match requirement. |
| `GET /api/v1/products/{id}/image` | Staff subject to product visibility; sanitized PNG, or an application-generated SVG placeholder when absent. Private/no-store response. |
| `POST /api/v1/products/{id}/image` | Admin/InventoryManager + **If-Match**; multipart field `file`. JPEG/PNG/WebP input is decoded/sanitized; uploaded SVG is refused. Limit 5 MiB / 16 megapixels. |
| `GET /api/v1/brands`, `GET /api/v1/categories` | Staff; each lookup includes its own `version`. Cashier visibility remains restricted. |
| `POST /api/v1/brands`, `POST /api/v1/categories` | Admin/InventoryManager; `{ name, isActive }`. Creates have no existing rowversion. |
| `PUT /api/v1/brands/{id}`, `PUT /api/v1/categories/{id}` | Admin/InventoryManager + **If-Match**; `{ name, isActive }`. |
| `DELETE /api/v1/brands/{id}`, `DELETE /api/v1/categories/{id}` | Admin/InventoryManager + **If-Match**; unused row only, success **204**. Active or inactive product references block deletion with **409 ENTRY_IN_USE**. |
| `GET /api/v1/reports/stock/summary` | Admin/InventoryManager; aggregate counts/availability. |
| `GET /api/v1/reports/stock`, `GET /api/v1/reports/stock/export` | Admin/InventoryManager; `search`, `brand`, `category`, `low`; page/size on JSON report. Export is bounded formula-safe CSV. |
| `GET /api/v1/audit` | Admin; Inventory audit events only. |

Internal routes require the Orders **machine** token: `PUT /api/v1/internal/reservations/{orderId}` with `{ items: [{ productId, quantity }] }`, `GET` that resource to inspect it, and `PUT` its `/commit` or `/release` subresource. The order UUID identifies the reservation; these do not take a human Idempotency-Key or If-Match header. Repeating a reservation for different items conflicts. Normal clients submit checkout to Orders and let its durable workflow call these routes.

## Orders, payments and reporting

All order/sales routes require **Admin or Cashier**. Admin sees all orders; Cashier access is restricted to the authenticated creator on list/detail/status/receipt/payment/cancel/report routes, even when IDs or creator filters are supplied.

| Route | Behavior |
| --- | --- |
| `GET /api/v1/orders` | Paginated history; `number`, `state`, `paymentStatus`, `from`, `to`, `creator` filters. |
| `POST /api/v1/orders` | CheckoutRequest + **Idempotency-Key**. Persists acceptance before downstream work. |
| `GET /api/v1/orders/{id}/status` | State/payment totals with masked phone; poll the same resource after 202. |
| `GET /api/v1/orders/{id}` | Authorized detail, full decrypted phone and captured item snapshots. |
| `GET /api/v1/orders/{id}/history-detail` | Detail plus cashier ID/latest 100 payment entries and total payment count. |
| `POST /api/v1/orders/{id}/cancel` | Conditional lifecycle action, not deletion of a confirmed sale. |
| `POST /api/v1/orders/{id}/payments` | `{ amount }` + **Idempotency-Key**; positive cash amount, confirmed order and no overpayment. Append-only ledger. |
| `GET /api/v1/orders/{id}/receipt` | Confirmed-sale JSON receipt, masked phone; MVC supplies printable HTML. |
| `GET /api/v1/reports/sales`, `GET /api/v1/reports/sales/export` | `from`, `to`, `creator`; sales and cash collection are distinct aggregates. Export is masked/formula-safe CSV, maximum 5000 rows. |
| `GET /api/v1/audit` | Admin only; Orders audit events. |

Checkout accepts `{ customerName, customerPhone, items, discountAmount, initialPaidAmount, expectedGrandTotal }`. Items contain product ID and quantity; prices come from Inventory. Money has at most two fractional digits. `expectedGrandTotal` detects a price change, not a trusted server total. Customer phone is normalized as a Pakistani mobile. There is no payment gateway or general order-update/delete route.

## Optional write examples — templates, not executed by the read script

Use a disposable configured installation for these examples. Replace angle-bracket placeholders with IDs/tokens/version values you actually read. They create/change business records; the default example above does not execute them. Full request DTOs are in [CZone.Contracts](../src/CZone.Contracts).

```http
POST https://localhost:7102/api/v1/brands
Authorization: Bearer <Admin-or-InventoryManager-token>
Content-Type: application/json

{"name":"API example brand","isActive":true}
```

For a lookup update/delete, quote the lookup's `version` from its list response. For a product update/image replacement, copy the strong ETag returned by product GET. Do not send a weak ETag, wildcard or an unquoted version:

```http
PUT https://localhost:7102/api/v1/brands/<brand-id>
Authorization: Bearer <Admin-or-InventoryManager-token>
If-Match: "<version-read-from-this-brand>"
Content-Type: application/json

{"name":"API example brand","isActive":false}
```

Create a UUID **once per logical request** for stock adjustment, checkout or payment. Reuse that UUID with identical values after an uncertain response; changing the payload under the same key conflicts. For stock adjustment/payment, retain the original product/order ID too. Do not generate a new key merely because an accepted operation is pending.

```http
POST https://localhost:7103/api/v1/orders
Authorization: Bearer <Admin-or-Cashier-token>
Idempotency-Key: <new-UUID-kept-for-this-checkout>
Content-Type: application/json

{"customerName":"API demonstration","customerPhone":"+923001234567","items":[{"productId":"<active-stocked-product-id>","quantity":1}],"discountAmount":0,"initialPaidAmount":0,"expectedGrandTotal":10.00}
```

The example's 10.00 is illustrative: use the actual authoritative price/expected calculation for your chosen product. First confirmed creation returns **201**. **202** means the same durable order is Pending/Confirming, with its stable status URL/Location; poll it until terminal. An identical terminal replay returns **200**; a new checkout that fails its business checks can return **409**. Confirming remains in progress, not success or a reason to resubmit a new sale. After confirmation, an additional payment is:

```http
POST https://localhost:7103/api/v1/orders/<confirmed-order-id>/payments
Authorization: Bearer <authorized-Admin-or-creator-Cashier-token>
Idempotency-Key: <new-UUID-kept-for-this-payment>
Content-Type: application/json

{"amount":1.00}
```

## Errors, tracing and verification scope

| HTTP | Common meaning |
| --- | --- |
| 400 | Invalid fields/pagination/missing or malformed strong If-Match or UUID key; safe `VALIDATION_FAILED` where applicable. |
| 401 / 403 | Authentication required/invalid versus authenticated policy denial. Bearer challenges can be empty; do not assume every denial has a JSON ProblemDetails body. |
| 404 | Missing resource or a resource hidden by ownership/visibility rules. |
| 409 | Business conflict such as insufficient stock, changed price, reused key with different content, in-use lookup, overpayment or export limit. Inspect the safe code and original order state. |
| 412 | Rowversion changed; reload and review before retrying the edit/delete. |
| 429 | Per-process/IP/user rate limit; wait before retrying. |
| 503 | Dependency/protected-data unavailable; preserve the same logical operation/key after uncertainty. A timeout is not proof that a write failed. |

Handled validation/domain/database errors include safe `code` and `traceId`; responses also carry `X-Trace-Id`. An unexpected 500 is a defect/dependency symptom to investigate. Do not log credentials, authorization headers, full customer data, reset URLs or SQL parameter values. Retain safe codes/trace IDs for diagnosis. Business audit entries are separate from diagnostic traces/logs.

The scoped runner checks three real generated OpenAPI documents and selected live reads, policies, header declarations, ETag/version consistency, validation traces and human/machine denials; it executes the PowerShell read example for each staff role. It does not redo checkout/payment/idempotency/concurrency/image/reset/CSV correctness tests; those have separate recorded integration suites. OpenAPI lists possible errors but does not prove every operation returns every listed code. No hosted CI, fresh-PC archive or full recovery success follows from this API reference check.

Executed on **4 November 2026 (Karachi)**: the complete runner passed after the owner started SQL, including strict SQL TLS/isolation, a zero-warning Debug build, **11/23/11** Identity/Inventory/Orders OpenAPI operations and the actual PowerShell example for all three staff roles. Three products were available for each role's strong-ETag read; InventoryManager skipped Orders as intended. Owned test apps were stopped and SQL left Running. The earlier stopped-SQL attempt did not run API assertions and is recorded separately. Interactive credential-prompt UI and the optional write templates were not exercised. See [progress.md](progress.md) for the safe result location and remaining gates.
