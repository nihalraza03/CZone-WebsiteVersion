# Security and local development limits

Identity owns accounts and supported ASP.NET Core Identity password hashes. Password policy requires at least 12 characters plus the framework's digit, uppercase, lowercase and non-alphanumeric rules. Five failed attempts lock an account for 15 minutes. Login/recovery endpoints share a limit of 30 requests per IP per minute; uploads permit 10 per user per minute. These are single-process local limits, not a distributed limiter.

Identity signs RS256 tokens using a persistent RSA certificate in the current Windows user's certificate store. APIs validate signature, issuer, audience, expiry, algorithm, key identifier and token-kind claims. Staff tokens carry roles; the Orders machine identity carries its reservation scope and no staff role. Reservation endpoints themselves arrive with checkout. Do not treat a signed JWT as encrypted data.

Tokens last 10 minutes, with 30 seconds of validation clock tolerance. Disabling an account prevents new sign-in; previously issued JWTs and the browser's existing role snapshot can remain usable until expiry. Password/role changes do not centrally revoke existing JWTs. There are no refresh tokens. This bounded window must be explained in the demo; immediate distributed revocation is not implemented.

MVC stores the bearer token in its server-side ticket cache. The browser receives a Secure, HttpOnly, SameSite=Strict `__Host-` cookie containing a protected ticket reference. All unsafe MVC actions require antiforgery validation. Logout removes that ticket, so replaying that cookie cannot recover the session; it does not revoke an independently copied bearer token. The ticket cache is in memory: restarting MVC logs users out. Protected data-protection keys persist outside the repository using Windows DPAPI.

Recovery acknowledges known and unknown addresses uniformly. Reset links are written only to the private local development `.eml` pickup directory, not returned by the API. Normal links expire after 15 minutes and become invalid after successful use. The isolated test profile shortens the same token-provider lifetime to 5 seconds. This file sink is a temporary local development default while Docker/mail infrastructure is absent; SMTP/container delivery remains operational work. Reset pages use no-referrer/no-store protections; telemetry omits their GET URLs. Never share reset links or mail files.

Stock adjustments use an atomic database condition, an actor/idempotency-key uniqueness constraint, a request fingerprint and an audit in the same transaction. A replay with the same content has one stock effect; changed content conflicts. Product/lookup edits use strong rowversion ETags. Concurrent last-Admin changes use a serializable transaction; a conflicting SQL deadlock becomes a safe retryable conflict.

Images are limited to 5 MiB and 16 megapixels. JPEG/PNG/WebP bytes are decoded and rewritten as bounded PNG files with generated names in private storage. SVG uploads and invalid/animated inputs are rejected. Browser access passes through authenticated endpoints. The stored image name cannot be supplied through the product update DTO.

SQL TLS validates chain and certificate name using explicit loopback transport. Every API has DML access only to its own schema; migrations use the owner's Windows administrator SQL identity. Runtime apps never run as sa/sysadmin/db_owner. The database setup utility refuses existing unmarked databases. The integration harness targets only the three named TestDb databases and separate test storage; its fixture cleanup must never be used against development or imported data.

## Persistent material and backup boundaries

| Material | Local location | Handling |
| --- | --- | --- |
| Runtime SQL and machine credentials; initial demo passwords | Per-project .NET user-secrets | Local development storage, not an encrypted secret vault. Keep Windows profile access private; never commit it. |
| JWT signing private certificate | CurrentUser/My Windows certificate store | Preserve separately; initialization refuses to replace a missing configured key. Only Identity needs the private key. |
| JWT public validation certificate | `%LocalAppData%\CZone\jwt` | Public material; must match the configured signer. |
| Identity and Web data-protection keys | `%LocalAppData%\CZone\Identity` and `Web` | DPAPI ties protection to Windows credentials. Copying these files alone does not prove recovery on another machine/user. |
| Images and development reset mail | `%LocalAppData%\CZone` subdirectories | Keep private and exclude from Git; mail includes single-use secrets. |
| SQL TLS private certificate | LocalMachine certificate store | Separate from JWT and ASP.NET certificates; SQL setup leaves it nonexportable. Re-establish trusted TLS separately on a replacement machine. |

Test equivalents use separate user-secrets IDs, signing certificate and `%LocalAppData%\CZoneTests`. No destructive reset command is provided. `Show-DemoAccess.ps1` reveals the initially generated passwords only; a subsequently changed password cannot be recovered from its hash. Use account recovery instead.

Milestone 3 adds AES-256-GCM phone envelopes in Orders: fresh 12-byte nonce, 16-byte tag, key ID/format version and order-bound AAD. ASCII Pakistani mobile input is normalized; customer names remain access-controlled plaintext by the baseline. Only authorized detail responses contain the full phone; status pages use masking. Ciphertext/tag/order binding and unknown keys fail securely. The phone key ring is a separate DPAPI-protected file configured by `Encryption:KeyFile`, under `%LocalAppData%\CZone\Orders\keys` (tests use CZoneTests). Initialization preserves it; a configured missing file is an error. Copying the key ring requires the same Windows DPAPI identity to decrypt it; retain old key IDs for existing records.

The initial milestone 3 SQL backup/restore check passed using a COPY_ONLY/checksummed test backup and a newly named disposable restore database. A separately copied protected phone key file decrypted the restored fixture; only the verified disposable database was dropped. That proof is limited to the same Windows identity. Full restoration after Windows-profile loss, signing/session-key disaster recovery and a clean-machine procedure remain AT-26/operational work. See [0003-durable-checkout.md](decisions/0003-durable-checkout.md) and progress.md for final run results. No production deployment/security certification is claimed. Exported telemetry privacy and monitoring delivery still need recorded verification.
