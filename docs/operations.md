# Local tracing, metrics and alert setup — V1.2-M3 scoped proof complete

The digest-pinned stack and final live operations suite passed after reboot: real MVC/API/SQL checkout tracing, private-value checks, live metrics/Grafana queries, API/database outage alerts with Firing/Resolved SMTP delivery and Identity reset mail. Exported recovery links, sustained 5xx/latency alerts and the [reference-data API benchmark](reference-benchmark.md) subsequently passed within their documented profiles, completing V1.2-M3. See progress.md for exact scope and corrected failures. Full recovery, fresh setup, Visual Studio/friend handover, hosted CI and OOAD remain M4/M5.

For the short version, follow [Turn on Docker monitoring](monitoring-setup.md).

## One-time Docker setup

The initial 31 October check found neither Docker Desktop nor an installed WSL runtime; installation and post-reboot readiness were subsequently verified. The recovery-trace run on 1 November used the installed Engine 29.9.2 and Compose 5.6.1 successfully. For a fresh machine, follow [Docker's Windows instructions](https://docs.docker.com/desktop/setup/install/windows-install/) and [WSL backend requirements](https://docs.docker.com/desktop/features/wsl/) for current prerequisites. Use the WSL 2 backend and Linux containers; a separate Ubuntu distribution is unnecessary. Keep the repository in Windows.

In **Administrator PowerShell**:

```powershell
wsl --install --no-distribution
```

Restart Windows if requested, then:

```powershell
wsl --update
wsl --version
```

Install/start Docker Desktop, reopen VS Code's terminal and verify:

```powershell
docker version
docker compose version
```

`docker version` must report both Client and Server. An installed CLI without a responding server is insufficient. No Windows feature, installer, reboot or saved execution-policy change is performed by the repository's startup scripts.

## Start and stop

From the repository's PowerShell terminal, after the existing database setup:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-Observability.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Start-CZone.ps1 -WithObservability
```

Stop an existing app set before switching its mode or building. The infrastructure script generates a private random Grafana password, checks Compose syntax plus Collector/Prometheus configuration, then starts the containers. First startup needs internet to pull the pinned images. `-ValidateOnly` checks Compose syntax without starting containers. `-Profile mail` starts just Mailpit for a lower-resource mail demonstration. The app switch opts into OTLP and local SMTP; ordinary app/test startup retains pickup mail and optional telemetry configuration. Restart-CZoneService preserves the recorded observability switch.

For deterministic isolated failure tests, `Restart-CZoneService.ps1 -Service Orders.Api -ForTests -StopOnly` stops only that recorded test process and retains its ownership record. Calling the same helper without `-StopOnly` starts it again; app-set shutdown still works with a stopped entry. `-StopOnly` is rejected for the development profile. This replaces a timed outage in the browser harness: the API remains stopped until the retry page has actually been inspected.

| Tool | Local URL / access |
| --- | --- |
| Grafana | http://localhost:3000 — `czone-operator`; password in ignored `.local/observability/grafana-password` |
| Jaeger | http://localhost:16686 — local trace inspection |
| Prometheus | http://localhost:9090 — local queries and target health |
| Mailpit | http://localhost:8025 — local reset mail and alert notifications |

Read the password privately in your own terminal if needed; do not paste it into Git, screenshots or chat. The generated password does not replace app Admin/Cashier credentials. Grafana's persistent database retains its password; recover a missing password file rather than silently generating a new one against an existing volume.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-CZone.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Stop-Observability.ps1
```

The commands stop separate sets: native CZone apps and this Compose project's containers. They preserve databases, keys, product images, telemetry volumes, mail and the operator password. No volume-delete/reset command is part of normal shutdown. Docker Desktop itself and unrelated containers remain running.

## What to inspect

Grafana provisions **CZone / CZone local operations** and four alert rules. The **Data profile** selector defaults to **development**; select **test** to inspect isolated acceptance traffic. Permanent alerts remain development-only. A blank rate panel before traffic is honest. Generate real page/API requests and wait for at least two collections. Latency panels show completed HTTP requests; they do not establish end-to-end checkout completion latency. See [decision 0005](decisions/0005-local-observability.md) for metrics, sampling thresholds, transport and detection limits.

The first service-availability signal is telemetry freshness; a missing app/exporter/collector can all trigger it. It is not an independent HTTP probe. The Collector scrape panel and API readiness panel help distinguish failures. API readiness continues to use real SQL checks, while MVC readiness certifies its own host. No app or SQL listener is opened to Docker, the LAN or the internet. All published operations ports bind only to `127.0.0.1`. These tools assume a trusted local machine/user and have no public-hosting configuration.

Only Mailpit receives Grafana's notification mail; `alerts@czone.example.invalid` is an intentionally non-deliverable local recipient. The sink has no outgoing relay. Ordinary startup keeps password reset `.eml` pickup delivery; `-WithObservability` sends resets to Mailpit on loopback port 1025. Reset links are private credentials; exclude mail bodies from evidence artifacts.

## Verification and remaining proof

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-OperationsInstrumentation.ps1
docker compose -f .\infra\compose.yaml --profile observability ps
docker compose -f .\infra\compose.yaml --profile observability logs --tail 50
```

The instrumentation command uses a short-lived local HTTP test host with no business databases or containers. It checks actual server spans, SQL/query redaction, bounded request metrics, 409-versus-500 grouping, health-probe exclusion and readiness failure/recovery. It does **not** prove a real checkout export, Docker connectivity, image compatibility, dashboards, notifications, SMTP reset delivery or the operational acceptance tests.

`.github/workflows/verify.yml` provides the corresponding Windows CI build/instrumentation/publish checks, with exact action commit pins and read-only repository permissions. It explicitly reports SQL/browser/operations/load acceptance as not run. The hosted workflow has not been executed by this local change; a green status must come from an actual GitHub run after the owner pushes it.

The additional live command runs real SQL and controlled isolated outages:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-LiveOperations.ps1
```

It uses separate test data/profile/rules, restores dependencies in `finally`, removes its temporary rules and stops its native apps. It leaves the operations containers available for historical evidence inspection; use `Stop-Observability.ps1` afterward. At the current handoff all apps and these containers were stopped, with volumes/password preserved. The final summary and checked trace are ignored under `.local/operations-evidence`. See [demo-operations.md](demo-operations.md) for exact behavior and limitations.

## Focused background-recovery tracing proof

With Docker Desktop running:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-RecoveryTracing.ps1
```

This verifies the dedicated test SQL profile, starts the existing pinned operations stack and isolated apps, and submits an authenticated checkout with a known W3C trace context. The existing test-only after-reserve barrier keeps it Pending. The check reads the owning database's persisted acceptance context, waits for that acceptance span to export, restarts the owned Orders test process and clears the barrier. It uses the confirmation audit's trace ID to retrieve the actual background trace from Jaeger.

The final run passed: a separate **21-span** recovery trace linked the exact persisted acceptance trace/span, preserved the Orders-to-Inventory HTTP parent chain and both services' SQL spans, and produced one stock/payment effect (3 units to 2, reserved 0, one initial payment). Both trace bodies passed the scoped private-value and prohibited SQL/query-field checks. The source already emitted the correct link; this slice adds verification rather than changing business behavior.

Evidence is ignored under `.local/operations-evidence`: `recovery-acceptance-trace.json`, `recovery-background-trace.json` and `recovery-result.json`. These are local checked artifacts, not files to publish automatically. No Grafana credential or reset-mail body is read/exported by this focused harness. It stops its native apps and this project's containers in `finally`, preserving volumes; Docker Desktop itself is left to the caller. The agent also shut Desktop/WSL down at handoff.

Limit: the test deliberately waits for the acceptance span to reach Jaeger before killing the process. It proves persisted context and exported recovery linkage, not lossless in-memory telemetry delivery if a process is killed before its exporter flushes. Previous MVC checkout/log evidence remains separate. This is not a performance benchmark or an error/latency alert test.

## Sustained error-rate and latency rule check

With Docker Desktop running, `scripts/Test-SustainedAlerts.ps1` runs a disposable HTTP host on a dynamically assigned loopback port. It uses the same CZone request histogram/export path and a unique test-profile service name. No business app, database, production fault endpoint or sales/inventory mutation is needed.

The harness copies the source error/latency rules into an owned temporary Grafana folder. It changes only their test/service selection and identifiers; the >5% unexpected 5xx threshold, >2-second p95 threshold, >=20 completed requests per rolling minute and two-minute pending duration remain. Eight clients first establish a healthy baseline, then receive actual 500 responses delayed by 2.5 seconds. The test checks matching service-labelled Firing states, adequate Prometheus samples and local Mailpit firing delivery for both rules. It then serves fast 409 responses and checks metric recovery, inactive rules and both resolved notifications. Source development rules are not edited.

The final live run passed: both alerts fired after **147.69 seconds**, with about **161.47** completed requests in the rolling minute, 5xx fraction **1.00** and histogram p95 **4.85 seconds**. The observed mean 500 response took **2508.03 ms**. Fast 409 recovery produced 5xx fraction **0**, histogram p95 **0.00475 seconds** and about **951.32** 4xx samples in the rolling minute; both rules resolved and both resolved notifications arrived. Both firing notifications had also arrived. Fractional rolling counts are Prometheus increase estimates; actual HTTP proof-snapshot counts are 184/400/1110 for 200/500/409.

The safe result summary is ignored under `.local/operations-evidence/sustained-alert-result.json`. The script stopped the probe, deleted its owned rules/folder and stopped the CZone containers while preserving volumes. It leaves Docker Desktop shutdown to the caller; the agent shut Desktop/WSL down at handoff. This proves the real rule/export/notification pipeline with controlled HTTP faults, not actual business endpoint latency or the reference-load benchmark. Prometheus p95 is a bucket-based estimate, distinct from client response timing.

The reference-data benchmark now has its own [report and reproduction command](reference-benchmark.md); it runs with Docker/WSL off and is separate from this alert probe. Remaining acceptance work is tracked in progress.md: complete all-key/fresh-Windows recovery, clean setup/hosted CI, Visual Studio/friend handover, remaining API/screenshots/demo evidence and editable OOAD artifacts. SMTP delivery is proven; reset token expiry/reuse remain earlier account-suite evidence and are not repeated by this rule probe.
