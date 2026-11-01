# Data and key recovery — M4 first slice

The same-Windows-user snapshot and restored four-app runtime checks passed on **1 November 2026**. They cover Identity, Inventory and Orders, their required local configuration, signing material, protection-key rings and a product image. The [password-protected recovery preview](portable-key-recovery.md) also passes synthetic checks and now supplies V2-staged settings/phone/protection keys to the restored runtime. **M4 remains in progress:** this does not prove recovery after losing Windows/DPAPI credentials or a clean friend's setup; the runtime still uses the original signing certificate in the same Windows certificate store.

## What was actually demonstrated

`scripts/Test-RecoverySnapshot.ps1` verifies strict TLS and restricted test logins, acquires the existing integration lock and starts only ports 7110–7113. The harness creates a synthetic brand/category/product/image and a confirmed one-unit checkout with PKR 1 paid against PKR 10. It warms the real Web key ring and stops all four owned test apps before the snapshot. The three databases and associated files are then stable across the backup sequence; normal databases and ordinary app ownership are untouched.

| Material | Recovery performed and checked |
| --- | --- |
| Identity database | COPY_ONLY/CHECKSUM backup, VERIFYONLY and restore to a new GUID-named database. The restricted Identity login reads the restored Cashier password hash and role; the real configured password verifies with ASP.NET Core Identity's hasher. |
| Inventory database | Same backup/restore checks. The restricted Inventory login reads the fixture with OnHand=2, Reserved=0, its brand/category and exact image reference. |
| Orders database | Same backup/restore checks. The restricted Orders login reads a Confirmed/Done order, its item snapshot and one initial payment, with paid=1 and total=10. |
| Four user-secrets configurations | Each is protected into a DPAPI-encrypted snapshot. Reopening decrypts and checks the exact bytes in memory; the recovered API connection settings are used for the disposable restores. No plaintext secrets copy is written. |
| JWT signer / public validator | Exports the test signer as password-encrypted PFX, separately protects the random password with DPAPI, reopens both and loads the private key ephemerally. The recovered signer matches the copied public certificate and signs an SHA-256/RSA PKCS#1 challenge that the public key verifies. It does not import/replace a certificate in the user store or test live JWT issuance from a restored service. |
| Identity and Web protection keys | Reads existing key rings with their actual application names, creates a random protected canary, copies their encrypted XML files and decrypts with the copies. Source hashes remain unchanged. Automatic key generation is disabled for this check; an empty ring fails without creating replacement keys. This is a cryptographic ring check, not a restored password-reset or cookie/session workflow. |
| Phone key ring | Separately copies the DPAPI-protected phone ring. A new `PhoneCipher` using that copy decrypts the actual restored order envelope and validates its order-bound authentication. |
| Image | Copies the fixture's actual sanitized PNG, checks matching SHA-256 and verifies the restored product still references its name. |

All three disposable databases were removed after checking their generated names and exact mapped physical data files. Source fixture rows and the one generated source image were cleaned. SQL backups and protected proof files were retained; no existing database, key or certificate was overwritten. These checks were performed on the same SQL instance, so its existing restricted login SIDs already matched the restored database users.

The initial build failed on an asynchronous span-lifetime error and Windows/nullability analyzer warnings. Those were corrected before execution; the corrected Debug build had zero warnings/errors. The complete functional recovery check then passed on its first execution. No failed build is counted as a test pass.

## Run the disposable proof

Use the existing configured test environment, with no other integration suite running:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-RecoverySnapshot.ps1
```

`-NoBuild` reuses current Debug outputs. The setup-only Windows SQL identity must be able to back up and restore the isolated databases. Runtime applications keep restricted credentials. No initialization/reset or Docker startup occurs. The runner stops its apps in `finally`; the harness intentionally stops them earlier to take a quiescent snapshot.

SQL writes `.bak` files under its configured default backup directory. Private proof files are in ignored `.local/recovery-proof/<run-id>/`, including a safe `result.json`, protected settings/PFX password, encrypted key-ring copies, PFX/public certificate and synthetic image. **Keep the complete directory private and out of friend/source archives.** The proof deliberately retains protected material for inspection; it is not a general-purpose production backup/export command. Do not use its SQL restore statements to replace a development database.

## Restored application runtime — verified same-user extension

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Test-RecoverySnapshot.ps1 -WithRuntime
```

This opt-in mode repeats the complete quiescent snapshot/restore, exports the actual isolated test material into V2, restores it to a new private stage and starts four owned hosts on **7120–7123**. It refuses occupied recovery ports and non-generated restore database names. It copies staged phone/protection keys, public validator and the saved image into a separate data directory. Settings are decrypted in memory and supplied through child-process environment variables, with database names, service URLs and storage paths explicitly redirected to the disposable environment. No secrets appear in process arguments; no user-secrets or active key files are replaced. Docker is not needed.

The complete corrected run passed:

- All four readiness probes, restored Admin/Cashier sign-in, authorized HTTP order detail with decrypted phone/totals, and byte-for-byte image retrieval.
- Real MVC cookie/antiforgery sign-in and a detail page rendering the restored order number.
- A new account created only in the restored Identity database; pickup reset mail, followed by Identity/Web restart. The pre-restart reset token still worked once, reuse failed, the new password signed in and the old password failed.
- Replaying the old MVC session after restart redirected to sign-in because its server-side cache was lost. A fresh antiforgery-protected sign-in worked with the recovered Web ring.
- A new checkout through restored Orders → Identity → Inventory reached Confirmed; the expected one-unit stock change committed with Reserved=0. Source fixture OnHand remained 2 before source cleanup.
- Owned restore hosts stopped before all three generated, physical-file-verified restore databases were dropped; source fixtures were cleaned by the existing guarded cleanup.

Safe evidence: ignored `.local/recovery-proof/d3204cb48507472d84b0c46ce32fdb07/result.json` and `runtime/result.json`. The latter records workflow results; the outer summary also records completed database cleanup. Backups/private proof material remain retained, including failed attempts, and must not enter a friend archive.

Limits: **same Windows identity and SQL instance**. Existing restricted login SIDs still match restored users. Live JWT issuance uses the original signing certificate store entry; the recovered encrypted PFX is verified/exported ephemerally, not installed. Recovery hosts use the ordinary Development profile with a 15-minute reset lifetime; dedicated TestDb host guards/5-second token lifetime are not used for the generated restore names. Paths/URLs/databases are deliberately remapped only for this proof. This is not an interactive owner export, cross-user recovery, full machine loss, monitoring restore, recipient archive test or performance benchmark. No runtime timeout was increased.

Failures retained honestly: the initial build caught an asynchronous span lifetime error. Early runs exposed a real UTF-8 BOM compatibility bug in the key exporter, then harness issues with ephemeral PFX re-export permission, absolute cookie-auth redirect URLs, incomplete MIME quoted-printable decoding and stopping checkout polling at Confirming. The exporter now accepts the existing PowerShell-written BOM; the focused synthetic regression passed. Harness corrections reuse the existing expected behavior. Each failed restore attempt cleaned its three generated databases; only the final corrected complete run is counted as passed. The ephemeral PFX flags follow [.NET's documented key-storage options](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.x509certificates.x509keystorageflags?view=net-10.0).

## Recovery procedure and remaining work

The new [setup doctor/wrapper](../START-HERE.md) refuses initialization when local configuration/keys are partial or existing SQL lacks matching private material. This protects the recovery boundary; it is not a replacement for restoring that material. Two repeat setups preserved the sampled existing TestDb data/configuration/key files, and simulated missing-state refusals passed. No genuine fresh-user initialization or cross-profile key recovery is claimed.

For a real incident, stop writers before backing up/restoring a coordinated set. Keep all three SQL databases, all required local settings, the matching signing private certificate/public validator, every old phone key ID needed by the stored envelopes, Identity/Web protection keys and referenced images together. SQL backups alone cannot decrypt customer phones. Reset mail contains secrets and is not needed as recovery input. Monitoring configuration/password/volumes are a separate operational set.

Restoring to the same Windows identity can reuse the protected material demonstrated here. On a replacement SQL instance, recreate restricted service logins and map restored database users to their intended login SIDs; a database backup does not preserve server logins. Establish trusted SQL TLS separately; the current SQL TLS certificate is nonexportable and distinct from the JWT signer and HTTPS development certificate. Verify ownership, migrations, restricted permissions and encrypted connectivity before starting any apps. Do not silently generate new phone keys when an existing key is missing.

**Copying these DPAPI files to a different Windows user or machine is insufficient.** The PFX password in this snapshot also uses DPAPI, so that proof directory is not a portable disaster-recovery package. The separate `.czonekeys` V2 preview password-protects phone/signing material, four-app settings and Identity/Web master keys, then stages newly receiving-user-DPAPI-protected files, with synthetic checks passing. It does not promote active storage, rewrite original machine paths or remap SQL users. A genuine second-user/fresh-Windows exercise remains open. Fresh friend installs are a different workflow: generate their own local keys/configuration and synthetic databases, without copying this owner's private state.

Identity/Web protection keys have different purposes from phone keys. Restoring their cryptographic ability does not restore the MVC server's in-memory ticket cache: existing sessions are lost on restart and staff sign in again. The same-user runtime extension now verifies reset-token continuity across a recovered Identity restart, fresh MVC sign-in, lost-session rejection, readiness and API workflows. Cross-profile/machine recovery, certificate installation, SQL-user remapping and monitoring-state recovery remain separate gates. The owner currently has neither another Windows account nor a friend's PC available; that prerequisite is pending without modifying Windows accounts to simulate a result.

Microsoft documents the [data-protection persistence and encryption options](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0). This implementation continues to use the existing Windows DPAPI design; the test does not change production protection settings.
