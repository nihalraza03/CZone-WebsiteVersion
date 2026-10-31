# Local SQL setup for milestone 2

The legacy database is missing. We will create three fresh development databases from service-owned EF Core migrations and seed synthetic data. There is no need to reconstruct CSMS byte-for-byte or run the incomplete legacy SQL. No historical customer/order data is being recovered or claimed.

## One administrator action

Inspection found the default SQL 2025 instance running as `NT Service\MSSQLSERVER`, with no certificate explicitly bound, TCP disabled and Windows-only authentication. The agent can administer SQL through your existing Windows SQL login, but its Windows process is not elevated. Installing a machine certificate, granting the service private-key access, changing network/authentication settings and restarting the Windows service require an Administrator PowerShell.

Read [Configure-LocalSql.ps1](../scripts/Configure-LocalSql.ps1) first. It targets only the local default instance. It creates/reuses a one-year RSA exchange/server-auth certificate, trusts its public certificate locally, grants the SQL service read access to the private key, binds it, requires encryption and enables TCP 1433 on loopback addresses only. No firewall rule or public listener is added. The private key remains nonexportable in the Windows machine certificate store.

The `-EnableSqlLogins` option deliberately enables mixed authentication so each API can use a different restricted SQL login. It does not enable or use `sa`. Your Windows administrator SQL connection remains available for provisioning/migrations only. App logins will receive DML rights only on their own service schema, without database-owner/sysadmin or cross-database access.

Close any work using this local SQL instance before applying: the service restart disconnects existing connections. The script saves the old SQL registry settings under `%ProgramData%\CZone\sql-setup\<timestamp>` and attempts rollback/restart if setup fails. It leaves existing certificates and databases intact. A new certificate left after a failed setup is not used; the previous registry binding is restored.

Open Windows PowerShell **as Administrator**, then run:

```powershell
Set-Location D:\Dev\CZone-WebsiteVersion
# Preview:
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Configure-LocalSql.ps1 -EnableSqlLogins
# Apply the reviewed plan:
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\scripts\Configure-LocalSql.ps1 -Apply -EnableSqlLogins
```

Build `tools/CZone.DatabaseSetup` before applying; the helper uses that pinned Microsoft.Data.SqlClient connection checker. Report errors without passwords. Verification prints `PASS TCP / TRUE`; it does not bypass certificate validation. If applying reports a missing loopback configuration, leave it unchanged and share that message.

This is a local development certificate, not a public production certificate. Keep the normal ASP.NET HTTPS development certificate; it is separate from SQL's server certificate.

## Verified resolution on this machine

The helper was executed successfully as Administrator through Windows UAC. Both the original ODBC 17 check and a first .NET check timed out when using `tcp:localhost`, despite SQL logging that its certificate and loopback listeners loaded correctly. Retrying after listener startup did not solve this. A documented native-client behavior can translate `localhost` into the machine's LAN addresses; those are intentionally not listening.

The verified connection uses `Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Encrypt=True;TrustServerCertificate=False`. The transport is fixed to loopback, while certificate chain/name validation remains enabled. Microsoft.Data.SqlClient confirmed `TCP / TRUE`. This is the connection used by setup, migrations and service credentials. Do not broaden SQL's listener or disable the firewall to make `localhost` work.

The three fresh databases, migrations and synthetic roles/products now exist. No legacy data was imported. App credentials passed isolation checks; keep their passwords in user-secrets. The JWT signing certificate is a separate user-store certificate and is unrelated to SQL TLS.

Sources: [Microsoft SQL certificate setup and PowerShell example](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/configure-sql-server-encryption?view=sql-server-ver17), [certificate requirements](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/certificate-requirements?view=sql-server-ver17), [native-client localhost behavior](https://github.com/dotnet/SqlClient/issues/2075), [certificate hostname validation](https://learn.microsoft.com/en-us/sql/connect/ado-net/connection-strings?view=sql-server-ver17).
