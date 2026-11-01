# Minimal Visual Studio handover archive

Owner requirement, 1 November 2026: the friend archive contains **only what is necessary to set up, restore/build, run/debug and stop CZone in Visual Studio**, with clear instructions. It is not a copy of this development repository. Minimal RAR/ZIP archives are now prepared and locally checked; actual clean-friend Visual Studio acceptance remains pending. The owner requested packaging now so their friend can supply that evidence; this does not close M4/M5's outstanding gates.

## Current package — ready for the friend's check

Output directory: `artifacts/handover/20261101-184009-59c212d0/`.

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `CZone-Web-v1.2-source.rar` | 610553 | `C2690E264F00185CB963CE4D96C0971806FC8A0F862D6FE809489E2E93A37CBC` |
| `CZone-Web-v1.2-source.zip` | 628333 | `C36F6F268F73B4302BAD521EADCF7EA6AE1362CBF06F1EF873313EA586339740` |

Share **either original archive**. Each has one `CZone-Web-v1.2` folder and the same **168 necessary files**, including a self-contained `START-HERE.md`. The adjacent `package-files.json` and `SHA256SUMS.txt` are owner verification metadata, outside the recipient archive. No developer/course/test/monitoring/recovery material or private/generated files are included.

Both exact artifacts passed integrity/entry checks and were extracted to separate directories containing spaces; all 168 extracted file hashes matched. The exact ZIP then passed locked restore, Debug/Release builds with zero warnings/errors, EF-only tool restore, Visual Studio MSBuild build, the packaged setup doctor against existing owner configuration/strict SQL TLS/isolation, and a four-app smoke using existing isolated TestDb state: readiness, real MVC antiforgery sign-in, Order history and local CSS/font over trusted HTTPS. Its owned apps were stopped afterward. The byte-identical RAR contents were verified by extraction/hashes; a separate duplicate RAR build was not run.

This proves package dependency closure and local execution, **not fresh configuration generation or actual GUI F5/debug/stop on a friend's PC**. Have the recipient follow the included guide and return its short acceptance checklist, without credentials. Their computer needs VS 2026/web workload, SDK 10.0.403 and supported native default SQL Server 2025; Docker/WSL/Git are unnecessary for this package. The owner recovery/machine-loss gate is separate from a friend's fresh installation.

Rebuild/check commands (development repository only):

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\New-SourceArchive.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-SourceArchive.ps1 -PackageDirectory .\artifacts\handover\20261101-184009-59c212d0
```

The packager writes a new unique directory and prints it; use that new path for subsequent checks. It uses installed WinRAR **7.23** (discovered after the earlier planning check) for a real RAR and .NET ZIP APIs for ZIP, without overwriting earlier artifacts or changing the development solution. The recipient-guide template is [packaging/START-HERE.md](packaging/START-HERE.md). Safe final local result: `.local/archive-checks/58fb6bdd763b41fdb9ec0ab028ae22aa/result.json`. An earlier package also passed; the final one was regenerated/rechecked after changing the doctor's IDE message to identify 18.11 as the owner's baseline rather than claiming it is installed on every recipient.

## Include by explicit allowlist

| Included files | Reason |
| --- | --- |
| Package-specific `CZone.sln` and `CZone.slnLaunch` | Six necessary projects: Web, Identity API, Inventory API, Orders API, Contracts and DatabaseSetup. Only the four business apps start. Remove the integration-check project/folder references from the packaged solution; preserve the repository solution. |
| `global.json`, `Directory.Build.props`, `src/Directory.Build.targets`, required `.csproj` and package locks | Exact SDK selection, shared build/linked-source configuration and reproducible restore. |
| Source/runtime configuration under the four application folders, `src/CZone.Contracts` and `src/Shared` | Complete dependency closure, including Razor views, C#/JS/CSS, configuration defaults, launch settings, migrations and required local frontend assets. Exclude generated bin/obj and private/local configuration. |
| `tools/CZone.DatabaseSetup` source/project/lock | Necessary first-run SQL inspection/provisioning. This console tool is not a startup service. |
| Package-specific `dotnet-tools.json` with the pinned `dotnet-ef` entry | The setup workflow requires EF migrations. Omit the legacy-inspection-only `ilspycmd` entry from the package manifest; leave the development manifest intact. |
| Required setup scripts: `Setup-CZone.ps1`, `Test-CZoneEnvironment.ps1`, `Initialize-Databases.ps1`, `Initialize-LocalSecrets.ps1`, `Configure-LocalSql.ps1`, `Show-DemoAccess.ps1` | Prerequisite diagnosis, fresh local SQL/key/credential setup and private demo-account retrieval. `Test-CZoneEnvironment` is the setup doctor, not a regression-test suite. Include any subsequently proven necessary dependencies explicitly. |
| `docs/frontend-assets.json` and required third-party licenses/notices | The doctor checks asset hashes; notices/licenses accompany their dependencies. Retain existing required Bootstrap/Popper/Icons and SkiaSharp notices. |
| One concise, package-specific `START-HERE.md` | Self-contained prerequisite/setup, Visual Studio run/debug/stop and troubleshooting instructions. Do not require excluded repository documents or broken relative links. |

Initial PowerShell setup is still necessary to prepare this four-service SQL-backed application; routine application launch remains inside Visual Studio. Minimize the files, without omitting required migrations, shared sources, configuration, assets, licenses or setup dependencies.

## Exclude

- The legacy extraction and binaries, `Computer.dll`, original archives and legacy-inspection tools.
- `tests/`, regression/benchmark/recovery-proof scripts and their integration project, screenshots, results and fixtures used only by those suites. Exclude the owner-only `tools/CZone.KeyRecovery` project, its tests/runner/documentation and every encrypted bundle/staging directory. Remove both integration and KeyRecovery references from the packaged solution; retain the six required projects only.
- `.vscode`, `.github`/CI configuration, Git metadata, developer progress/roadmaps/decision history, OOAD/course documents and other development-only material. Keep these in the full development repository; course evidence can be delivered separately when needed.
- Optional monitoring infrastructure, Docker Compose/Grafana/Prometheus/Jaeger/mail-sink files and operations-only scripts. The minimal friend package uses ordinary native app mode; a full operations/course demonstration is a separate deliverable.
- Script-based app launch/restart/stop helpers and their dependencies when they are not used by the package's Visual Studio workflow. Package instructions must not refer to omitted helpers.
- `.local`, `.vs`, bin/obj, publish/build outputs, user-specific IDE state, caches, logs, mail, databases/backups, real uploads, credentials, private certificates/keys and owner-specific user-secrets. Friends generate their own local state; no runtime data is prepacked.

## Instruction and verification gate

The packaged guide must cover Windows/Visual Studio workload/exact SDK and tested default SQL prerequisites; trust and setup steps; the inspection-only versus explicit initialization commands; opening the packaged solution; selecting **CZone local**; four-service readiness; retrieving that friend's demo credentials; F5/breakpoint/Continue behavior; Shift+F5 and tested Ctrl+F5 shutdown; repeat startup; common TLS/port/configuration failures and where private local logs/state go. Keep it focused on the recipient's tasks.

M5 must verify the final allowlist/dependency closure, regenerate the smaller solution/tool manifest/guide, reject private/generated/unnecessary files and check that all included project/source/script/doc references resolve. Then hash and extract the **exact RAR and equivalent ZIP**, restore/build and perform the documented setup/run/debug/stop journey in Visual Studio on the clean recipient environment. Removal of test/developer files must not produce broken solution references or an unverified bootstrap. No installed binaries or this owner's private state may be needed.

If a file is proposed for inclusion, identify the recipient build/setup/runtime/instruction/license need it satisfies. Material without such a need stays in the development repository. Do not rename ZIP to RAR or claim current same-machine tests establish this packaging gate.
