# Data and key recovery — M4 first slice

The same-Windows-user snapshot check passed on **1 November 2026**. It extends the earlier Orders-only phone restore to Identity, Inventory and Orders, their required local configuration, signing material, protection-key rings and a product image. **M4 remains in progress:** this is not recovery after losing Windows/DPAPI credentials, a restored four-app deployment, or a clean friend's setup.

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

## Recovery procedure and remaining work

For a real incident, stop writers before backing up/restoring a coordinated set. Keep all three SQL databases, all required local settings, the matching signing private certificate/public validator, every old phone key ID needed by the stored envelopes, Identity/Web protection keys and referenced images together. SQL backups alone cannot decrypt customer phones. Reset mail contains secrets and is not needed as recovery input. Monitoring configuration/password/volumes are a separate operational set.

Restoring to the same Windows identity can reuse the protected material demonstrated here. On a replacement SQL instance, recreate restricted service logins and map restored database users to their intended login SIDs; a database backup does not preserve server logins. Establish trusted SQL TLS separately; the current SQL TLS certificate is nonexportable and distinct from the JWT signer and HTTPS development certificate. Verify ownership, migrations, restricted permissions and encrypted connectivity before starting any apps. Do not silently generate new phone keys when an existing key is missing.

**Copying these DPAPI files to a different Windows user or machine is insufficient.** The current PFX password snapshot also uses DPAPI, so the proof directory is not a portable disaster-recovery package. A protected portable key-export/recovery design and an actual second-user/fresh-Windows exercise remain open. Fresh friend installs are a different workflow: generate their own local keys/configuration and synthetic databases, without copying this owner's private state.

Identity/Web protection keys have different purposes from phone keys. Restoring their cryptographic ability does not restore the MVC server's in-memory ticket cache: existing sessions are lost on restart and staff sign in again. Actual reset-token/cookie behavior, restored app readiness/API access, full cross-profile recovery and monitoring-state recovery still need explicit evidence before M4 closes.

Microsoft documents the [data-protection persistence and encryption options](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview?view=aspnetcore-10.0). This implementation continues to use the existing Windows DPAPI design; the test does not change production protection settings.
