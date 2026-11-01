# Password-protected key and settings recovery — M4 preview

`tools/CZone.KeyRecovery` implements portable recovery staging for phone/signing keys (V1) and protected settings plus Identity/Web protection rings (V2). **M4 remains open.** Both formats passed synthetic checks under the same Windows user on 1 November 2026. A separate same-user restored-runtime check now passes with V2-staged files/settings, while retaining the original signing certificate store. A genuine different-user/machine restore and interactive successful CLI export/import remain unverified.

This is an **owner recovery tool**, excluded from the minimal friend source archive. A fresh friend installation generates its own keys through normal setup; it should not receive this owner's backups or private staging directory.

## What it preserves

Both formats contain every phone key ID/raw key from the selected ring, the active ID, the password-encrypted JWT signing PFX and its matching public validation certificate. `export` writes V1. `export-full` writes V2, additionally containing all four apps' user-secret settings (including configured SQL credentials) and the Identity/Web data-protection rings. The Web snapshot can legitimately be empty. V2 stages settings encrypted for the receiving Windows user; old machine paths and credentials are preserved for deliberate review, not automatically applied or rewritten.

Neither format contains database backups, images, reset mail or monitoring state. Those remain separate recovery inputs. Stop the selected app set before either export; the CLI refuses its occupied default ports. Export must happen while the original Windows user can still decrypt its DPAPI material and access the signing private key; this tool cannot recover keys already lost without an export.

The restore decoder obtains phone keys from the password-authenticated bundle, not from the original Windows DPAPI blob. It protects them again for the receiving Windows user, retains old/current IDs and checks the signing PFX/public certificate with an RSA/SHA-256 challenge. V2 unwraps ASP.NET master keys in memory before encryption into the bundle, then wraps them with receiving-user DPAPI during staging, preserving key IDs and revocation metadata. Only the current framework's managed authenticated-encryption descriptor and Windows DPAPI source protector are supported; unknown descriptors and XML DTDs are refused. Bundle data never selects an arbitrary type to instantiate. Existing order ciphertext/AAD formats remain unchanged. The PFX is loaded ephemerally for verification and retains the recovery password on disk; no private certificate is installed.

Restore only writes a **new staging directory**. It does not replace active files, edit configuration, import a certificate into the store, remap SQL users or start applications. A matching staged key set is not by itself a completed application restore. Promotion into an actual recovered environment remains future M4 work; do not overwrite a running installation with it.

## Format and implementation decisions

| Property | Versions 1 and 2 |
| --- | --- |
| Password handling | Interactive hidden entry, export confirmation, 16–1024 UTF-16 characters / at most 4096 UTF-8 bytes. No password argument, environment-variable, file or pipe option. Use a unique, unguessable long recovery passphrase and preserve it separately. Losing it prevents reading the bundle. |
| Derivation | .NET PBKDF2-HMAC-SHA256, **600,000 iterations**, random **32-byte salt**, 32-byte output key. Work factor is fixed by the format version, not controlled by untrusted input. |
| Encryption | .NET AES-256-GCM, fresh random **12-byte nonce**, **16-byte tag**. Magic/version, salt and nonce are authenticated as additional data; ciphertext is authenticated by GCM. |
| Envelope | 16-byte `CZONE-KEYS-V1` or `CZONE-KEYS-V2`/NUL magic, salt 32, nonce 12, tag 16, then encrypted JSON. V1 remains readable. Only ciphertext and fixed-format/random metadata are written to the bundle. |
| Bounds/validation | 1 MiB decrypted payload maximum, 1–1000 distinct 32-byte phone keys, key ID <=40 characters, present active ID, fixed profile/version and matching RSA signer/validator. Unknown JSON members/missing constructor fields are rejected. Restore requires RSA >=2048 bits. |
| V2 extras | Exactly four settings snapshots and two rings; each settings/XML item <=64 KiB, each ring 1–1000 entries with unique key IDs and at least one key. Only known XML descriptors are accepted; DTDs/resolvers are disabled. The complete encrypted payload still has the 1 MiB limit. |
| Output | New files are written through random temporary files, flushed and moved without overwrite. Restore authenticates/validates before writing fixed-name files into a generated staging directory, then moves it to the new destination without merging. No file paths come from the encrypted payload. |
| Memory | Password/derived-key/plaintext/raw-key byte buffers and console character buffers are cleared where owned. Framework objects and temporary immutable managed strings are not a secure-memory guarantee. No password/key/exception body is logged by the CLI. |

AES-GCM and PBKDF2 use the existing .NET cryptography APIs; no third-party crypto library or runtime application change was added. The new console project pins the same `System.Security.Cryptography.ProtectedData` 10.0.14 package already used by Orders. The development solution now has eight projects, while the friend package remains a derived six-project solution excluding tests and this utility.

References: [.NET AES-GCM](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aesgcm?view=net-10.0), [.NET PBKDF2](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.rfc2898derivebytes.pbkdf2?view=net-10.0), [OWASP's PBKDF2-HMAC-SHA256 work-factor guidance](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html#pbkdf2). The work factor is an implementation choice informed by that guidance; it is not a certification, security audit or password-strength guarantee.

V2 uses the framework's [DPAPI XML decryptor](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/DataProtection/DataProtection/src/XmlEncryption/DpapiXmlDecryptor.cs) and [DPAPI XML encryptor](https://github.com/dotnet/aspnetcore/blob/v10.0.0/src/DataProtection/DataProtection/src/XmlEncryption/DpapiXmlEncryptor.cs). Plaintext settings/master-key XML remain in memory only; owned byte buffers are cleared, but managed strings/framework internals cannot be reliably erased.

## Owner commands — preview, not full disaster recovery

Build with the pinned SDK and restored lockfiles:

```powershell
dotnet restore CZone.sln --locked-mode
dotnet build tools/CZone.KeyRecovery/CZone.KeyRecovery.csproj --no-restore
```

Use a private existing parent directory. The following examples keep local material under ignored `.local`; **never include these outputs in source/friend/course archives**. Keep the backup and its passphrase available outside a lost Windows profile through an appropriate private backup arrangement.

```powershell
# Create the private parent if needed. Use NEW names for each backup/stage.
New-Item -ItemType Directory -Path .local -Force

# Stop the apps first. Run interactively; type the passphrase when prompted.
dotnet .\tools\CZone.KeyRecovery\bin\Debug\net10.0\CZone.KeyRecovery.dll export-full development .local\owner-keys.czonekeys

# On the intended receiving Windows user, decrypt/reprotect into a NEW directory.
dotnet .\tools\CZone.KeyRecovery\bin\Debug\net10.0\CZone.KeyRecovery.dll restore-stage .local\owner-keys.czonekeys .local\recovered-owner-keys
```

Nothing is displayed while typing the passphrase. Use `tests` instead of `development` only for that separate profile. Do not pass a password on the command line or pipe it. Existing output files/directories cause refusal. Wrong password, damaged/unsupported input or source mismatch cause failure without replacing active material. Some rejected filesystem writes may require inspection of protected temporary files after an I/O failure; no rollback of external configuration is needed because it is never changed.

The new directory contains `phone-keys.json` (DPAPI-wrapped for its receiving user), `signer.pfx` (still recovery-password encrypted), `validation.cer`, `recovery-info.json` and a `.gitignore` excluding its private contents. V2 adds `Identity.Api-settings.dpapi`, `Inventory.Api-settings.dpapi`, `Orders.Api-settings.dpapi`, `Web-settings.dpapi`, and the directories `Identity-protection-keys` and `Web-protection-keys`. Settings snapshots use a recovery-specific DPAPI purpose; they are not application-readable user-secrets files. No plaintext settings file is written. V1 does not include these extra components; use `export` instead of `export-full` only when that smaller scope is intended.

The repository also ignores `.czonekeys` and generated temporary recovery names. Git ignore rules are a safeguard, not permission to share encrypted private backups. Normal startup and the setup doctor continue to use their original files until a separate deliberate recovery procedure is completed.

## Evidence actually run

Run the isolated synthetic proof without SQL, app processes or active key access:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-PortableKeys.ps1
```

Final locked restore/Debug solution build passed with zero warnings/errors. The initial build had Windows platform-analyzer warnings in test lambdas; explicit Windows annotations/call guards fixed them without suppression. The focused proof passed after implementation and again after final validation/private-output changes:

- Three synthetic old/current IDs and key bytes survived export/restore; actual application `PhoneCipher` decrypted valid order-bound envelopes for each restored key.
- Recovered ephemeral PFX matched the original public certificate and signed/verifiably validated a challenge. A mismatched source validator was refused.
- Repeated exports produced different encrypted output. The check found neither the test key ID nor raw key bytes in the encrypted file; this is a scoped check, not universal information-flow proof.
- Wrong password, modified salt/nonce/tag/ciphertext, unknown magic/version, truncated/oversized input, short password and existing output/destination were rejected. Rejected authentication/input wrote no destination. Original source ring and bundle hashes were unchanged, and generated temporary output was absent after the checks.
- CLI usage returned 2; redirected password input returned 1 before source key access or output creation. Successful hidden-console entry was not automated, so no end-to-end interactive CLI success is claimed.
- V2 round trip preserved four synthetic settings snapshots and reprotected both ASP.NET rings. Actual framework protectors, with automatic key generation disabled during restore checks, decrypted both original canaries. Staged settings were DPAPI encrypted, staged XML contained encrypted master keys, and source XML hashes were unchanged.
- V2 wrong-password/ciphertext modification, untrusted descriptor and XML DTD cases were rejected without creating output. V1 regression checks still passed. This does not establish actual reset-token/session behavior, historical revocation behavior or another Windows user's execution.

Safe V2 result summary: ignored `.local/portable-key-proof/3ec5720eb4ed44ec8a5657ffe6affa44/result.json`; the solution build and focused proof passed with zero compiler warnings/errors. Earlier V1 result: `.local/portable-key-proof/837d55a84b5948f2afd8f494c0b4d025/result.json`. Other proof files are synthetic encrypted material, not recipient deliverables. No real customer envelope, active signing/phone key, SQL database, user-secret configuration or certificate-store entry was read/modified by the synthetic proof. No application API/SQL/visual suite was rerun in this crypto-only slice.

The follow-up [restored-runtime proof](recovery.md#restored-application-runtime--verified-same-user-extension) also passed using actual isolated TestDb settings/keys and the three restored databases. It found and fixed BOM handling when reading the existing PowerShell-written phone ring. The updated synthetic proof passed with a BOM-prefixed source; result `.local/portable-key-proof/700874c9cf184814b97f1c75dbdef19e/result.json`. The runtime proof verifies recovered phone/image/order access, reset across Identity restart, single-use behavior, fresh MVC sign-in and new checkout. Its signing certificate remains in the original store, so it does not prove full private-key installation after machine loss.

Next M4 work: actual new-user/machine execution, controlled certificate/key/configuration promotion and SQL-user remapping on the recovered environment, genuine clean setup and remaining IDE acceptance. Existing MVC sessions cannot survive loss of their in-memory ticket cache; the runtime proof correctly required fresh sign-in. The owner has no second account/PC available yet. M4 cannot close on this preview alone.
