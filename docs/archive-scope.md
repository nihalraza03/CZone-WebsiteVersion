# Archives for sharing

Archives are in `artifacts/handover/`, in a folder named after the UTC date and time. Use the newest folder. This folder is not on GitHub.

| File | Contents | Use it for |
| --- | --- | --- |
| `CZone-full-project.zip` | Every file in the repository, including monitoring, tests and docs | Course submission |
| `CZone-Web-v1.2-source.zip` | Only what is needed to set up and run CZone in Visual Studio | Someone who only wants to run it |
| `CZone-Web-v1.2-source.rar` | Same as the small ZIP | Same |
| `package-files.json`, `SHA256SUMS.txt` | File list for the small package, and checksums for the archives | Checking the files |

None of them contain passwords, keys, databases or build output. Each computer creates its own during setup.

## Build the small package

This needs WinRAR. It creates a new folder and prints its path:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\New-SourceArchive.ps1
```

Then test it, using the printed path. Stop CZone first:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-SourceArchive.ps1 -PackageDirectory "<printed path>"
```

The test extracts the archives, compares every file, builds the project, starts all four apps, signs in and opens the main pages. It uses this computer's existing setup, so it does not prove a first-time setup on a new computer.

## Build the full ZIP

Commit your changes first, because this only includes committed files:

```powershell
git -c core.autocrlf=false archive --format=zip --prefix=CZone/ -o "<printed path>\CZone-full-project.zip" HEAD
```

Keep the `core.autocrlf=false` part. Without it, Git changes line endings and the setup check fails on the Bootstrap files.

## What the small package includes

- The website, three APIs, shared code and the database setup tool
- Visual Studio solution and **CZone local** profile
- Setup scripts, web libraries and their licences
- Its own `START-HERE.md`, made from [packaging/START-HERE.md](packaging/START-HERE.md)

It leaves out tests, Docker monitoring, course documents, start/stop scripts and the key recovery tool. The file list is in `scripts/New-SourceArchive.ps1`, which stops if it finds an unexpected file.

Records of the November 2026 archives are in the Git history of this page, up to commit `7a1875e`.
