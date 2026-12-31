# Milestones and current status

Last updated: **31 December 2026**

All four P&DC requirement areas are implemented. The work left is final checks and optional extras.

## Milestones

| Milestone | Status | Delivered | Commit |
| --- | --- | --- | --- |
| M1. Foundation | Complete | MVC site, three API projects, Bootstrap interface, health endpoints, start/stop scripts | `018911f` |
| M2. Accounts and catalog | Complete | Separate databases, password hashing, JWT and roles, password reset, products, images, stock adjustments | `018911f` |
| M3. Checkout | Complete | Atomic stock reservations, phone encryption, safe retries, recovery after restart, cancellation | `5d80e53` |
| M4. Business workflows | Complete | Order history, receipts, cash payments, reports, CSV export, audit records | `476d721` |
| M5. Tracing and monitoring | Complete | Traces across services, metrics, Grafana dashboard, email alerts, load benchmark, System health page in the website | `9d66f61` to `4b58314`; System health page on branch `system-health-and-cleanup` |
| M6. Usability and redesign | Complete | Safe catalog deletion, clearer workflows, redesigned interface | `9d66f61` to `a7601c0` |
| M7. Handover | In progress | Visual Studio profile, source archives, backup/recovery, API reference, CI, OOAD package | `4b58314` to `d6eb0d7` |
| M8. Public hosting | Optional, not started | None | None |

This numbering replaces the older one. In the history files, "V1.2-M1" and "M2" are now part of M6, "V1.2-M3" is part of M5, "V1.2-M4" and "M5" are M7, "V1.2-M6" is M8, and "V1.2-M7" is part of M6.

## Remaining work

- [ ] Rehearse the full demo with Docker running, using the [demonstration guide](demo-operations.md).
- [ ] Push the `system-health-and-cleanup` branch and merge it into `main`.
- [ ] Install the [.NET 10.0.16 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) or later. The packages are updated, but the installed 10.0.14 runtime has the same security flaws.
- [ ] Rebuild the source archives with `scripts/New-SourceArchive.ps1` before sharing. The 6 November archives do not include the latest work.
- [ ] Record a full Visual Studio run, with and without debugging, including stopping all four apps and the versions used (AT-27).
- [ ] Confirm the GitHub Actions runs for `a7601c0` and `d6eb0d7`. The last recorded pass is for `c2dafee`.
- [ ] Optional: recover existing encrypted data under another Windows user or PC (AT-26).
- [ ] Optional: M8 public hosting.

## Latest checks

| Date | Check | Result |
| --- | --- | --- |
| 31 Dec 2026 | Restore, Debug build and vulnerability scan | Passed: 0 warnings, no known vulnerable packages |
| 31 Dec 2026 | Milestone 2, 3 and 4 suites | Passed. |
| 31 Dec 2026 | Interface checks (`Test-UiRedesign.ps1`) | Passed: 69 page and screen-size cases, with the monitoring tools on and off. Earlier runs failed because Edge pauses hidden pages when the screen is off; the test now handles this. |
| 31 Dec 2026 | Live monitoring (`Test-LiveOperations.ps1`) | Passed: checkout trace, metrics, System health page, and API and database outages with alert and resolved emails |
| 31 Dec 2026 | API reference, instrumentation and publish checks | Passed. |
| Oct–Nov 2026 | SQL, browser, monitoring, recovery and load suites | Passed within their recorded scope; see [rubric-evidence.md](rubric-evidence.md) |

## Facts worth knowing

- `dotnet test` does not run the integration checks. Use the `scripts/Test-*.ps1` runners, one at a time and with nothing else heavy running.
- Do not interrupt `Test-LiveOperations.ps1`. It takes a test database offline and must finish to bring it back.
- SQL connections use `127.0.0.1` with certificate name `localhost`. Using `localhost` as the address caused timeouts.
- Phone encryption keys are under `%LocalAppData%\CZone\Orders\keys`, outside SQL and Git. A missing key is never regenerated.
- Restarting the website signs everyone out, because sessions are held in memory.

## Keeping this page current

This is the only milestone page to update. After a piece of work:

1. Change the milestone's status and commit.
2. Tick or add items under **Remaining work**, and remove ticked items once their result is recorded.
3. Replace the matching row in **Latest checks**. Record failures too.
4. Update the date at the top.

Put test evidence in [rubric-evidence.md](rubric-evidence.md) and design choices in [decisions/](decisions/). Older detail is in the [progress log](history/progress-log.md), [evidence log](history/evidence-log.md) and [v1.2 roadmap](history/roadmap-v1.2.md). These are not updated.
