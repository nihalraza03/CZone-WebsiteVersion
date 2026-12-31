# Backup and recovery

CZone's data is protected by keys tied to your Windows account. **A database backup alone is not enough:** without the matching keys, customer phone numbers cannot be read.

## What to keep together

Stop CZone before copying anything, and keep all of these from the same moment:

| Item | Where it is |
| --- | --- |
| Three databases | SQL Server: `CZoneIdentityDb`, `CZoneInventoryDb`, `CZoneOrdersDb` |
| Phone encryption keys | `%LOCALAPPDATA%\CZone\Orders\keys` |
| Sign-in protection keys | `%LOCALAPPDATA%\CZone\Identity` and `Web` |
| Product images | `%LOCALAPPDATA%\CZone\Inventory` |
| Passwords and settings | .NET user-secrets, one set per app |
| Token signing certificate | Your Windows certificate store (Current User → Personal) |

Never share these or put them in Git. If a key is missing, setup stops instead of making a new one, because a new key cannot read old data. Do not delete databases or keys to get past that message.

## Same computer and Windows account

Restore the databases and put the matching files back. On a new SQL Server, also run [SQL setup](sql-setup.md), create the restricted logins again and connect them to the restored database users. A database backup does not include logins. Everyone must sign in again after a restart.

## Another Windows account or computer

Copying the key files does not work, because Windows ties them to the original account. Export them first, **while the original account still works**:

```powershell
dotnet build tools/CZone.KeyRecovery/CZone.KeyRecovery.csproj
New-Item -ItemType Directory -Path .local -Force
dotnet .\tools\CZone.KeyRecovery\bin\Debug\net10.0\CZone.KeyRecovery.dll export-full development .local\owner-keys.czonekeys
```

Stop CZone first and type a long password when asked. If you lose the password, the file cannot be opened. It holds the phone and signing keys, sign-in protection keys and all app settings, but not databases or images.

On the new account, unpack it into a new folder:

```powershell
dotnet .\tools\CZone.KeyRecovery\bin\Debug\net10.0\CZone.KeyRecovery.dll restore-stage .local\owner-keys.czonekeys .local\recovered-owner-keys
```

This only prepares the files. It does not replace the ones in use, install the certificate or connect SQL users; those steps are manual. **A full recovery on another account or computer has not been tested** (AT-26).

To run CZone on another computer without your old data, use [START-HERE.md](../START-HERE.md). It creates new keys and sample data.

### How the export is protected

| Part | Method |
| --- | --- |
| Password to key | PBKDF2-HMAC-SHA256, 600,000 rounds, random 32-byte salt |
| Encryption | AES-256-GCM, random 12-byte nonce, 16-byte tag |
| Password rules | 16 to 1024 characters, typed only; never a command option, file or environment variable |
| Damaged or changed files | Refused, with nothing written |
| Existing files | Never overwritten |

`export` makes a smaller file with only the phone and signing keys.

## Tests

Stop CZone first and run one at a time. They use test databases only.

| Command | Checks |
| --- | --- |
| `scripts/Test-RecoverySnapshot.ps1` | Backs up and restores all three databases, keys, settings and an image |
| `scripts/Test-RecoverySnapshot.ps1 -WithRuntime` | Also starts all four apps on the restored copy (ports 7120–7123): sign-in, reading an encrypted phone number, password reset and a new order |
| `scripts/Test-PortableKeys.ps1` | Password-protected export and import, wrong passwords and damaged files, using made-up data |

All three passed on 1 November 2026 with the same Windows account and SQL Server. They keep protected files under `.local/`, and SQL Server keeps the `.bak` files in its backup folder. Keep both private.
