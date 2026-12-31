# Minimal Visual Studio handover archive

**Current package, 1 January 2027:** use `artifacts/handover/20261231-205441-2bd68f72/` (the folder name uses UTC). It holds:

- `CZone-full-project.zip`: every file in the repository, including monitoring, tests and docs. Use this for the course submission. Extracted and built with 0 warnings; its apps were not started from the extracted copy.
- `CZone-Web-v1.2-source.zip` and `.rar`: the smaller package for running CZone in Visual Studio only. Passed `Test-SourceArchive.ps1`.

The packages described below are older.

**Update, 6 November:** the redesigned UI is now included in new, locally verified minimal Visual Studio archives. Use the current package below. Earlier artifacts remain preserved as historical versions. The new package includes uncommitted working-tree changes; the older hosted CI pass does not cover it.

Owner requirement, 1 November 2026: the friend archive contains **only what is necessary to set up, restore/build, run/debug and stop CZone in Visual Studio**, with clear instructions. It is not a copy of this development repository. Minimal RAR/ZIP archives are now prepared and locally checked; actual clean-friend Visual Studio acceptance remains pending. The owner requested packaging now so their friend can supply that evidence; this does not close M4/M5's outstanding gates.

## Current redesigned package — 6 November 2026

Directory: `artifacts/handover/20261106-155921-5eef06e8/` (UTC directory timestamp; created 6 November in Karachi).

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `CZone-Web-v1.2-source.rar` | 613816 | `46927FD4948013BB48FF0C790BB5DCCF43341CA43A92FB635815EA21D459179D` |
| `CZone-Web-v1.2-source.zip` | 631371 | `B85D51A9F451A81B78270A55E858B3AEA782F3F2F1B4F2A3B40DB8DA3B25DBBA` |

Share **either** archive. Both contain the same **167 necessary files** in one `CZone-Web-v1.2` folder: six-project Visual Studio solution, four-app profile, required source/assets/licenses/migrations/setup helpers and one self-contained START-HERE guide. The new focused account layout is included; the unused, disabled M1 `Views/Home/NewOrder.cshtml` preview is excluded (it was later removed from the repository too, on 31 December 2026). Its active action redirects to Checkout, verified in the extracted app. No tests, developer/course/monitoring/recovery files, Git/IDE metadata, generated outputs, runtime data or secrets are bundled. Owner-only manifests/checksums/provenance sit beside the archives, outside them.

Exact ZIP and RAR integrity, safe entry boundaries and all 167 extracted file hashes passed in separate paths containing spaces. The exact ZIP passed locked restore, zero-warning/error Debug and Release builds, EF-only tool restore and Visual Studio MSBuild build. The packaged inspection-only doctor passed existing-owner configuration, trusted SQL TLS, ownership and restricted-service isolation. Four extracted-ZIP test-profile apps returned ready=200; actual antiforgery sign-in and Orders/Products/Checkout/Sales report reads passed over trusted HTTPS. Served custom CSS/JS matched the archive manifest, local Bootstrap/font loaded, and the former preview route redirected correctly. The RAR's extracted content is identical; a duplicate RAR build was not repeated.

Safe result: `.local/archive-checks/da2282cc75a643238f8be4217d17fdbd/result.json`. Adjacent `source-provenance.json` ties **165 source/template hashes** to the working tree; the other two files are the generated six-project solution and EF-only manifest. Base commit is `c2dafee8aebec299155d7747804a005f1cf773eb`, **with uncommitted UI/guide changes**. Do not label this archive as that commit's contents or as covered by its hosted CI run.

Compared with the prior checked package, **68 API/setup/launch-profile files are unchanged**, including database migrations. This is a UI/source update, not a reason to reset a working installation. The included guide explains extracting into a new folder on the same PC/Windows user, keeping databases/keys/credentials and using restore/build/inspection before the normal Visual Studio launch. A fresh machine or different Windows identity still needs the complete fresh-setup procedure. Existing encrypted data recovery across users is separate.

The initial 168-file candidate `20261106-155659-b4b6abc0` was also locally checked but is superseded by this revision's removal of the unused preview; share the **155921-5eef06e8** revision above. Previous artifacts were not overwritten. Archive-owned apps were stopped, their ownership file removed and all CZone ports were free; SQL was left Running. No migration, normal business-data edit, server-setting change, commit/push or deployment occurred.

This is exact-artifact **local** evidence against existing configuration/test databases. It does not claim another fresh initialization, actual recipient F5/Ctrl+F5/debug/stop on this revision, or owner visual approval. Earlier fresh-PC evidence below remains valid for its earlier ZIP. Return the included short acceptance checklist after trying the updated package; never send private local material.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-SourceArchive.ps1 -PackageDirectory .\artifacts\handover\20261106-155921-5eef06e8
```

## Earlier package — 4 November 2026

The following section preserves the earlier artifact's evidence; use the redesigned package above for a new handover.

**Recipient evidence update, 4 November:** the owner followed START-HERE from the earlier `20261101-184009-59c212d0` ZIP on a different PC with fresh CZone setup, and confirms sign-in, a Confirmed order, stopping all four services and restart with the same credentials/data all passed. This is owner-reported functional/persistence/shutdown evidence for that 168-file archive. Exact tool versions, breakpoint/no-debug details and the updated 167-file UI revision's recipient launch remain unrecorded. Manifest comparison shows only generated solution metadata, layout/CSS and removed favicon differ; the setup/dependency/service/migration files are identical. The working installation does not need a data/credential reset to use this UI update. Fresh installation is separate from recovery of previous encrypted data.

Output directory: `artifacts/handover/20261103-202245-b2ada7f6/` (created 4 November in Karachi; directory timestamps use UTC).

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `CZone-Web-v1.2-source.rar` | 608001 | `EB12B5885297C0FF92A098761285CC57CBBDEC059C5FBA8E175B07C8C5BB816E` |
| `CZone-Web-v1.2-source.zip` | 625539 | `03E865A907FF2BECC739428CFC046B12BF470848301DE800849E86752F74F771` |

Share **either updated archive**. Each has one `CZone-Web-v1.2` folder and the same **167 necessary files**, including a self-contained `START-HERE.md`. This revision includes the requested removal of course/milestone sidebar text, cube brand mark and default favicon; text CZone branding remains. It supersedes the previous 168-file package for these UI changes. The adjacent `package-files.json` and `SHA256SUMS.txt` are owner verification metadata, outside the recipient archive. No developer/course/test/monitoring/recovery material or private/generated files are included.

Both exact updated artifacts passed integrity/entry checks and were extracted to separate directories containing spaces; all 167 extracted file hashes matched. The exact ZIP then passed locked restore, Debug/Release builds with zero warnings/errors, EF-only tool restore, Visual Studio MSBuild build, the packaged setup doctor against existing owner configuration/strict SQL TLS/isolation, and a four-app smoke using existing isolated TestDb state: readiness, real MVC antiforgery sign-in, Order history and local CSS/font over trusted HTTPS. Its owned apps were stopped afterward. The byte-identical RAR contents were verified by extraction/hashes; a separate duplicate RAR build was not run.

The package source was subsequently tied to implementation commit **`c2dafee8aebec299155d7747804a005f1cf773eb`**, whose [hosted CI run passed](ci.md). All 165 source/template file hashes matched; the EF-only manifest matches its source version and the derived six-project solution has the recorded build/closure checks. Adjacent owner-only `source-provenance.json` records this without modifying the RAR/ZIP.

This proves package dependency closure and local execution, **not fresh configuration generation or actual GUI F5/debug/stop on a friend's PC**. Have the recipient follow the included guide and return its short acceptance checklist, without credentials. Their computer needs VS 2026/web workload, SDK 10.0.403 and supported native default SQL Server 2025; Docker/WSL/Git are unnecessary for this package. The owner recovery/machine-loss gate is separate from a friend's fresh installation.

Rebuild/check commands (development repository only):

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\New-SourceArchive.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-SourceArchive.ps1 -PackageDirectory .\artifacts\handover\20261103-202245-b2ada7f6
```

The packager writes a new unique directory and prints it; use that new path for subsequent checks. It uses installed WinRAR **7.23** for a real RAR and .NET ZIP APIs for ZIP, without overwriting earlier artifacts or changing the development solution. The recipient-guide template is [packaging/START-HERE.md](packaging/START-HERE.md). Current safe result: `.local/archive-checks/fcd1250eceab4a49ae9bd6f3bf8fe10e/result.json`. Earlier checked artifacts remain preserved as historical versions. The recipient still needs to test the exact updated archive in Visual Studio; local extraction/smoke does not close that gate.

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
- The obsolete disabled `src/CZone.Web/Views/Home/NewOrder.cshtml` M1 preview, since removed from the repository. Its controller action redirects to the real checkout, so the preview is not a runtime/build/setup requirement.
- `tests/`, regression/benchmark/recovery-proof scripts and their integration project, screenshots, results and fixtures used only by those suites. Exclude the owner-only `tools/CZone.KeyRecovery` project, its tests/runner/documentation and every encrypted bundle/staging directory. Remove both integration and KeyRecovery references from the packaged solution; retain the six required projects only.
- `.vscode`, `.github`/CI configuration, Git metadata, developer progress/roadmaps/decision history, OOAD/course documents and other development-only material. Keep these in the full development repository; course evidence can be delivered separately when needed.
- Optional monitoring infrastructure, Docker Compose/Grafana/Prometheus/Jaeger/mail-sink files and operations-only scripts. The minimal friend package uses ordinary native app mode; a full operations/course demonstration is a separate deliverable.
- Script-based app launch/restart/stop helpers and their dependencies when they are not used by the package's Visual Studio workflow. Package instructions must not refer to omitted helpers.
- `.local`, `.vs`, bin/obj, publish/build outputs, user-specific IDE state, caches, logs, mail, databases/backups, real uploads, credentials, private certificates/keys and owner-specific user-secrets. Friends generate their own local state; no runtime data is prepacked.

## Instruction and verification gate

The packaged guide must cover Windows/Visual Studio workload/exact SDK and tested default SQL prerequisites; trust and setup steps; the inspection-only versus explicit initialization commands; opening the packaged solution; selecting **CZone local**; four-service readiness; retrieving that friend's demo credentials; F5/breakpoint/Continue behavior; Shift+F5 and tested Ctrl+F5 shutdown; repeat startup; common TLS/port/configuration failures and where private local logs/state go. Keep it focused on the recipient's tasks.

M5 must verify the final allowlist/dependency closure, regenerate the smaller solution/tool manifest/guide, reject private/generated/unnecessary files and check that all included project/source/script/doc references resolve. Then hash and extract the **exact RAR and equivalent ZIP**, restore/build and perform the documented setup/run/debug/stop journey in Visual Studio on the clean recipient environment. Removal of test/developer files must not produce broken solution references or an unverified bootstrap. No installed binaries or this owner's private state may be needed.

If a file is proposed for inclusion, identify the recipient build/setup/runtime/instruction/license need it satisfies. Material without such a need stays in the development repository. Do not rename ZIP to RAR or claim current same-machine tests establish this packaging gate.
