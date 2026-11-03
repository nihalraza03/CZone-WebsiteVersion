# CI verification

The versioned workflow is [.github/workflows/verify.yml](../.github/workflows/verify.yml). It runs on push, pull request or manual dispatch using `windows-2025`, the SDK pinned by `global.json`, read-only repository permission and immutable action commits. Checkout does not persist Git credentials.

## Local equivalent — passed 4 November 2026

From the repository root, these are the same build/instrumentation/publish operations used by CI:

```powershell
dotnet restore CZone.sln --locked-mode
dotnet build CZone.sln --configuration Release --no-restore
dotnet tests/CZone.IntegrationChecks/bin/Release/net10.0/CZone.IntegrationChecks.dll --operations-unit
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-PublishAssets.ps1 -OutputDirectory .\artifacts\ci-publish-check
```

Use a new output folder for a new inspection so old published files cannot hide removed assets. The optional `-OutputDirectory` affects only this developer check; the hosted workflow can use its existing default on a clean checkout.

| Check executed | Result |
| --- | --- |
| Locked restore / Release solution build | Passed, zero compiler warnings/errors. Final build repeated after adapting the existing browser icon-font selector to the removed logo. |
| Actual `--operations-unit` | Passed real local HTTP spans, SQL/query redaction, request histogram/status groups, health-probe exclusion, readiness failure/recovery, heartbeat and backlog collection. This mode does not use the configured SQL databases or Docker. |
| Fresh publish / assets | Passed CSS/JS/fonts/licenses hash checks. The removed template favicon was absent from the new publish output. |
| GitHub action pins | Both exact workflow commits resolved through GitHub's public API: checkout `3d3c42e5aac5ba805825da76410c181273ba90b1`, setup-dotnet `a98b56852c35b8e3190ac28c8c2271da59106c68`. This checks that the commits exist, not a hosted job result. |
| Hosted workflow run | **Unverified.** The unauthenticated repository Actions API returned 404; no credentials were supplied. This does not distinguish private/inaccessible/missing repository state and is not a failed or successful job result. |

Safe local summary: ignored `.local/ci-proof/5b213ee83e9945c09af8562b5d62842b/result.json`. The final repeated Release build/instrumentation run also passed after the selector adjustment. No commit, push or workflow dispatch was performed.

## Complete the hosted gate

After reviewing and committing the intended changes, push the branch using your normal Git workflow. A push triggers the existing workflow. In your signed-in GitHub account, open the repository → **Actions** → **Verify source and published assets**, and inspect the run for that exact commit. Record its URL, commit SHA, runner, result and any failed/skipped steps. A result from an older commit does not verify these UI changes. Manual dispatch likewise requires the workflow to exist on the chosen/default branch; no PAT or password should be pasted into this repository or chat.

The hosted gate remains open until that real run can be inspected. The workflow's final summary explicitly lists skipped coverage. A green job does not prove SQL authentication/catalog/checkout/payment/report races, browser business flows, backup/recovery, Docker tracing/Grafana/SMTP/alerts, reference benchmarks, fresh-PC Visual Studio setup or OOAD deliverables. Those have separate local/manual evidence and remaining gates in [progress.md](progress.md). OOAD work is deferred at the owner's request.
