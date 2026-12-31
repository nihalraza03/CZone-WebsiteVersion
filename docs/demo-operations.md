# Demonstration guide

A walkthrough for showing CZone to a teacher. Everything runs on one laptop: four Windows apps, with the monitoring tools in Docker.

## Before you start

1. Follow **Every time** in [Turn on Docker monitoring](monitoring-setup.md#every-time). Do not start from Visual Studio, because that does not turn monitoring on.
2. Sign in at https://localhost:7100 as `admin`. `scripts/Show-DemoAccess.ps1` shows the starting passwords; run it privately.
3. Check that **System health** shows **4 of 4**.

## 1. Place an order

1. Open **New order**, add a product and enter made-up customer details.
2. Enter **Cash received · PKR**. A smaller amount leaves a balance due.
3. Confirm once. The status page follows the order until it is **Confirmed**.
4. In **Order history**, open the order and record the remaining cash.
5. Open **Receipt**. The phone number is partly hidden.

**Shows:** separate services working together, background processing, and encrypted phone numbers.

## 2. Show who can do what

Sign in as `inventory`: this account manages products and stock but cannot place orders. `cashier` can place orders but cannot manage the catalog.

**Shows:** sign-in and role-based access.

## 3. Follow the order across services

1. As `admin`, open **System health** and find the order under **Recent checkout traces**.
2. Click its trace to open Jaeger. Each bar is one step in the website, an API or a database.

**Shows:** distributed tracing.

## 4. Show live monitoring and an alert

1. On **System health**, point out the requests, response times and errors.
2. Follow [Show an alert](monitoring-setup.md#show-an-alert-about-2-minutes): stop the Inventory API, wait for the alert email, then start it again.
3. Optional: open Grafana at http://localhost:3000 for charts over time. The dashboard is **CZone local operations**, with **Data profile** set to **development**.

**Shows:** real-time monitoring and alerting.

## 5. Finish

Follow [Turn it off](monitoring-setup.md#turn-it-off). Data, charts and emails are kept.

## Questions you may be asked

| Question | Answer |
| --- | --- |
| What is a trace? | The path of one request through every service, with the time each step took. |
| What is a metric? | A number measured over time, such as requests per second. |
| What do "typical time" and "slowest 5%" mean? | Half of requests finish within the typical time. 95% finish within the "slowest 5%" time. |
| What happens if Inventory stops during checkout? | The order stays Pending. A background worker finishes it when Inventory returns. |
| What stops two people buying the last item? | Inventory reserves stock in one database step, so only one order can succeed. |
| Why does an alert take about a minute? | The problem must last 30 seconds first, so a brief glitch does not send an email. |
| Where do the emails go? | To Mailpit on this laptop. Nothing is sent to the internet. |
| Does it run on several computers? | No. The services are separate programs, but this setup runs on one laptop. |

Do not show passwords or password-reset emails on screen.

## Automated versions

These repeat parts of the demo as tests. Stop CZone and start Docker Desktop first, and run one at a time.

| Script in `scripts/` | Tests |
| --- | --- |
| `Test-LiveOperations.ps1` | Tracing, metrics, and API and database outages with alert emails. Do not interrupt it: it takes a test database offline and must finish to bring it back. |
| `Test-RecoveryTracing.ps1` | An order that is finished after the Orders API restarts |
| `Test-SustainedAlerts.ps1` | The alerts for errors and slow responses |

They use separate test databases. For how monitoring works, see [How it works](monitoring-setup.md#how-it-works).
