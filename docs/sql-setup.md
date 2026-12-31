# SQL Server setup

`scripts/Configure-LocalSql.ps1` prepares SQL Server for CZone. Run it once per computer, as described in [START-HERE.md](../START-HERE.md#3-prepare-sql-server). If CZone already works, you do not need it.

## What it changes

It needs an Administrator PowerShell and only supports the default local instance, `MSSQLSERVER`.

| Change | Why |
| --- | --- |
| Creates and trusts a local certificate, valid for one year | Encrypts the connection to SQL Server |
| Requires encryption | Refuses unencrypted connections |
| Turns on TCP port 1433 for this computer only | Lets the APIs connect; other computers cannot |
| Allows SQL logins (`-EnableSqlLogins`) | Gives each API its own restricted login |
| Restarts SQL Server | Applies the changes and disconnects anything using it |

It does not open the firewall, use the `sa` account, or create or delete databases. Without `-Apply` it only shows the plan.

Before changing anything, it saves the old settings in `%ProgramData%\CZone\sql-setup`. If a step fails, it tries to restore them.

## How CZone connects

```text
Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Encrypt=True;TrustServerCertificate=False
```

Use `127.0.0.1`, not `localhost`. Some SQL clients turn `localhost` into the computer's network address, where SQL Server is not listening, and time out ([details](https://github.com/dotnet/SqlClient/issues/2075)). The certificate is still checked against the name `localhost`.

Each API can only read and write its own tables. Your Windows account is used only to create and update the databases.

## If it fails

- **"Build the setup connection checker first":** run `dotnet build tools/CZone.DatabaseSetup`, then try again.
- **"SQL has no loopback IP configuration":** nothing was changed. Check TCP/IP in SQL Server Configuration Manager.
- **Do not** turn off certificate checking, open the firewall or let SQL Server accept outside connections to get past an error.

The website's HTTPS certificate is separate. See Microsoft's pages on [SQL Server encryption](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/configure-sql-server-encryption?view=sql-server-ver17) and [certificate requirements](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/certificate-requirements?view=sql-server-ver17).
