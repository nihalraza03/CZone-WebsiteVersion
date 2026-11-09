# Interface evidence

These are implemented MVC screens from the recorded 6 November 2026 UI verification, reused for the final OOAD report on 9 November. They are not claimed to be early prototypes or new live captures. The application source contains the editable Razor/Bootstrap implementation; the screenshots illustrate the final interface that the analysis supports.

All displayed customers, products, identifiers and transactions in these selected captures are synthetic test fixtures. The example phone is test input, not a real customer record. The sales report's January 2027 dates are deliberate date-boundary fixtures, not a claim that future sales have occurred. No credentials, session tokens, reset links or encryption keys are included.

## Checkout — UC-07

![Implemented checkout screen](images/checkout-1366.png)

Product selection and cart entry lead into customer details, discount and initial cash. Visible availability is advisory; Inventory rechecks stock transactionally at submission. The server calculates authoritative totals. The empty cart prevents accidental submission and offers a clear starting point.

## Order detail and payment — UC-09/10/11

![Implemented order detail screen with synthetic fixture data](images/order-detail-1366.png)

The detail view separates processing state from financial balance and shows item snapshots and payment history. Full fixture phone appears only on authorized detail. The receipt/report paths use masking. A Confirmed order can remain unpaid or partially paid; the next payment changes its balance, not its stock or sale terms. Unusual fixture product text is intentional encoding/export test data.

## Sales report — UC-12

![Implemented sales report with synthetic January 2027 fixtures](images/sales-report-1366.png)

Sales totals and cash receipts are distinct because an order may be confirmed and paid on different dates. Filters use Karachi dates. API ownership restrictions apply to both the page and CSV export; hiding a button alone would not provide authorization.

## Provenance and scope

Source captures: `.local/redesign-pass3-proof/0467862cc1c54e4aa05dde1e79484708/`, recorded verification timestamp `2026-11-06T15:52:13.0040019Z`. Selected images were inspected before inclusion and copied without alteration. The full M7 evidence includes 66 focused viewport cases and business/usability checks, as recorded in [UI redesign](../ui-redesign.md) and [progress](../progress.md). Those tests were not rerun for this report. No physical-printer or complete accessibility-certification result is inferred.

Razor sources: [checkout](../../src/CZone.Web/Views/Orders/Index.cshtml), [order views](../../src/CZone.Web/Views/Orders), [report views](../../src/CZone.Web/Views/Reports). Use [the diagram gallery](diagrams.html) to connect these screens to the modeled behavior.
