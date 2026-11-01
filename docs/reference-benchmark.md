# Reference-load benchmark — 1 November 2026

**Result: the measured API workload met NFR-02 and NFR-03.** All seven read endpoints had p95 below 1 second. All 200 measured checkouts either completed within 2 seconds or returned a persisted `202 Accepted` within that budget. This completes V1.2-M3's measurement work; it does not complete the release, disaster recovery or Visual Studio handover.

The successful run's result timestamp is **19:10:49 PKT / 14:10:49 UTC, 1 November 2026**. Measurements are client-observed, including HTTPS and response-body transfer. Percentiles use the nearest-rank method. A p95 is the time within which at least 95% of the samples finished; it is not the slowest response.

## Actual environment

| Item | Observed configuration |
| --- | --- |
| OS | Windows 11 Pro, version 10.0.26100, build 26100 |
| CPU | Intel Core i7-7820HQ @ 2.90 GHz; 4 cores, 8 logical processors |
| RAM | 17,051,496,448 usable physical bytes, approximately 15.88 GiB; 4,558,232 KiB free before app startup |
| Disk | SAMSUNG MZVLB1T0HBLR-000L7, reported capacity 1,024,203,640,320 bytes; no disk-throughput claim |
| SDK / runtime | .NET SDK 10.0.403 / runtime 10.0.14 |
| Application profile | Native Windows Development / Debug apps, trusted HTTPS on isolated test ports 7110–7113 |
| SQL | Local native MSSQLSERVER service; version 17.0.1000.7, Standard Developer Edition (64-bit) |
| Connections | Separate restricted test logins/databases; encrypted TCP to 127.0.0.1:1433 with localhost certificate-name validation and no trust bypass |
| Monitoring | Shared instrumentation active; OTLP export disabled. Docker Desktop/backend process count 0; no running WSL distributions or monitoring containers |

The same laptop ran SQL, all four apps, the load generator and the owner's development tools. A brief legacy-hash verification and source-file reads overlapped the early read phase. This was a local development measurement, not an isolated machine, Release deployment, remote-network test or maximum-capacity study. Exporting telemetry to the full Docker stack may change the timings and has not been benchmarked here.

## Dataset and method

- Added **1,000 synthetic products** alongside 3 existing seed products: **1,003 total**. Fixture products share one brand/category, are active, cost PKR 10 and start with 1,000 current units each.
- Seeded **10,000 Confirmed historical orders**, distributed over 60 days and the 1,000 products. Each has one item snapshot, its own correctly bound encrypted phone, a PKR 5 initial payment against a PKR 10 total and a committed inventory reservation. Seeding took **12.14 seconds**, excluded from traffic timings. These are generated fixtures, not recovered legacy data or 10,000 measured checkouts.
- Warmed mixed reads for **20 seconds with 20 clients**, then completed **20 warm-up API checkouts**. Warm-up requests are excluded from results. The read phase therefore started with **10,020 orders**; the measured checkout phase ended with **10,220**.
- Ran **20 asynchronous logical clients**, sharing a pooled HTTP transport and one Admin token for reads. Each client sequentially cycled through the seven routes below without think time for 60 seconds; in-flight requests drained afterward. Pages use 20 rows; detail requests repeatedly use fixed fixture IDs. This covers a warm working set, not every search/filter/page or random-data distribution.
- Then ran **200 new checkouts at concurrency 20**, using one Cashier token, distinct UUID idempotency keys, one unit and PKR 1 initial payment per order. Each client reads its product before submitting; that read is excluded from acceptance/completion clocks. Products are distributed across the first 200 fixture products, not concentrated on one hot SKU. HTTP bodies are fully received before acceptance timing stops.
- Completion is the client's first observation of Confirmed. A `202` response is polled every 100 ms, with a 60-second ceiling. Thus completion includes polling delay and is not a server-span duration. Checkout throughput includes preceding reads and polling; it is **orders/second**, not HTTP requests/second.

Twenty logical clients do not mean twenty separate user accounts. C# tasks overlap asynchronous HTTP/database work; these timings do not establish a CPU parallel-speedup factor. Existing stock-contention/race checks remain separate correctness evidence.

## Read results

All **8,918 measured read requests returned HTTP 200**: zero failed responses or transport timeouts. Actual read-phase duration was **60.31 seconds**, including drain, for **147.87 requests/second** across the mix. Images, CSV exports and MVC page rendering were excluded.

| Endpoint | Requests | p50 ms | p95 ms | Maximum ms | Failures |
| --- | ---: | ---: | ---: | ---: | ---: |
| Product page, `/api/v1/products?pageSize=20&sort=name` | 1,270 | 23.37 | 46.40 | 128.92 | 0 |
| Product search with fixture brand/category | 1,273 | 94.48 | 187.91 | 383.99 | 0 |
| Product detail, `/api/v1/products/{id}` | 1,274 | 12.40 | 24.56 | 76.86 | 0 |
| Order page, `/api/v1/orders?pageSize=20` | 1,277 | 377.11 | 690.63 | 1,135.55 | 0 |
| Order detail, `/api/v1/orders/{id}` | 1,272 | 9.84 | 22.57 | 119.02 | 0 |
| Payment history, `/api/v1/orders/{id}/history-detail` | 1,275 | 43.78 | 103.24 | 228.98 | 0 |
| Default-window sales aggregate, `/api/v1/reports/sales` | 1,277 | 333.83 | 620.94 | 1,084.41 | 0 |

**NFR-02 met for these routes:** each p95 is <=1,000 ms. Some order-page and report requests exceeded one second, as the maximum column shows; the requirement is a p95 target. Other endpoints and the complete monitoring profile are not covered by these results.

## Checkout results

| Measurement | Samples | p50 ms | p95 ms | Maximum ms |
| --- | ---: | ---: | ---: | ---: |
| Acceptance response | 200 | 192.51 | 496.77 | 871.20 |
| Observed Confirmed completion | 200 | 192.58 | 496.94 | 4,612.39 |

The phase took **5.39 seconds**, achieving **37.09 checkouts/second**. **198 responses were `201 Created`; 2 were `202 Accepted`**. All 200 eventually confirmed; no HTTP/transport/terminal checkout failures occurred. No acceptance response exceeded two seconds.

The two slower workflows completed in **4,484.43 ms** and **4,612.39 ms**. Their persisted `202` responses arrived in **864.79 ms** and **871.20 ms**, respectively. **NFR-03 met via its stated alternative:** completion within two seconds, or durable acceptance within two seconds. There were zero exceptions to those alternatives. This does not claim that all orders completed within two seconds or silently replace the requirement with a new p95 threshold.

## Correctness, resources and cleanup

Outside the timing windows, all 220 warm-up/measured orders were Confirmed. For every affected product, OnHand fell by exactly the confirmed quantity and Reserved was zero. Each new order had exactly one PKR 1 initial-payment record. Replaying one measured UUID returned the same order and preserved the stock/payment counts. These supplement, rather than replace, the earlier competing-stock and durable-recovery tests.

Snapshots immediately before read measurement and after checkout measurement show:

| Process | Working set before MiB | Working set after MiB | CPU seconds consumed between snapshots |
| --- | ---: | ---: | ---: |
| Web | 78.73 | 80.50 | 0.11 |
| Identity | 129.71 | 131.68 | 1.02 |
| Inventory | 196.96 | 203.93 | 23.44 |
| Orders | 220.44 | 223.35 | 38.34 |
| SQL Server | 614.89 | 638.88 | Unavailable to this Windows user |

These are snapshots and accumulated process CPU deltas, not peak memory or total system utilization. The load-generator/editor resource use was not sampled. Missing SQL CPU access was recorded as null, not zero.

Guarded cleanup removed the historical and live benchmark fixtures. A separate read-only verifier confirmed **zero M3 products/lookups/orders**, 3 remaining baseline products, zero orders/payments and zero reservation items/active reservations. **180 older terminal reservation tombstones remain unchanged**; their newest creation was 31 October 2026 at 12:34:41 UTC, before this run. They are not unfinished benchmark work. Audit history is retained. All **203 legacy SHA-256 hashes matched**. The four test apps stopped, no app ownership files remain, Docker/WSL are off, and SQL remains Running.

The initial pre-pause attempt failed while collecting SQL version metadata and produced no valid result file. A second attempt was deliberately interrupted in warm-up at the owner's pause request. Neither is counted as a pass. The completed run used the corrected metadata conversion and actual `brand`/`category` filter names. An additional ODBC `sqlcmd` cleanup probe to `localhost` timed out; verification instead used the application's already validated strict IPv4 SqlClient settings, with no certificate bypass or SQL configuration change.

## Reproduce

With this Windows user's existing dedicated test setup available, keep Docker/WSL and ordinary app instances stopped. From the repository root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-ReferenceBenchmark.ps1
```

Use `-NoBuild` only with current Debug outputs. The runner checks existing test SQL connectivity/permissions, takes the integration lock, records the environment, starts isolated apps and stops them in `finally`; it does not initialize/reset databases. Fixture cleanup runs before/after traffic. A forcibly killed driver may leave synthetic fixtures for the next run's guarded cleanup.

Safe detailed evidence is ignored under `.local/benchmark-evidence`: `environment.json`, `result.json` and `cleanup.json`. Prior files are archived there before another run. No tokens, passwords, phone values, request bodies or private keys are exported. The aggregate results in this report remain available without sharing local state. The read-only cleanup verifier can also be run with `dotnet .\tests\CZone.IntegrationChecks\bin\Debug\net10.0\CZone.IntegrationChecks.dll --verify-reference-cleanup`.
