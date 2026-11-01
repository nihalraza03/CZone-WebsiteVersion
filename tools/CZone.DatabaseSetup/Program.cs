using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

// Administrator-only setup tool. It is not referenced by any running application.
var testProfile = args.Length == 1 && args[0].EndsWith("-tests", StringComparison.Ordinal);
var services = new[]
{
    new ServiceDatabase("Identity", "identity", testProfile),
    new ServiceDatabase("Inventory", "inventory", testProfile),
    new ServiceDatabase("Orders", "orders", testProfile)
};
if (args.Length != 1 || args[0] is not ("provision" or "verify" or "check-tls" or "provision-tests" or "verify-tests" or "inspect" or "inspect-tests"))
{
    Console.Error.WriteLine("Usage: dotnet run --project tools/CZone.DatabaseSetup -- provision|verify|check-tls|provision-tests|verify-tests|inspect|inspect-tests");
    return 2;
}
try
{
    if (args[0] is "inspect" or "inspect-tests")
    {
        await using var connection = new SqlConnection(AdminConnection("master"));
        await connection.OpenAsync();
        await RequireEncryptedTcp(connection);
        await using (var permission = connection.CreateCommand())
        {
            permission.CommandText = "SELECT COALESCE(IS_SRVROLEMEMBER('sysadmin'),0)";
            if (Convert.ToInt32(await permission.ExecuteScalarAsync()) != 1)
                throw new InvalidOperationException("SQL inspection requires the Windows SQL setup administrator so existing databases/logins cannot be hidden by limited metadata visibility.");
        }
        var inventory = new List<object>();
        foreach (var service in services)
        {
            await using var query = connection.CreateCommand();
            query.CommandText = "SELECT CASE WHEN DB_ID(@database) IS NULL THEN 0 ELSE 1 END, CASE WHEN EXISTS (SELECT 1 FROM sys.server_principals WHERE name=@login) THEN 1 ELSE 0 END";
            query.Parameters.AddWithValue("@database", service.Database);
            query.Parameters.AddWithValue("@login", service.Login);
            bool exists, loginExists;
            await using (var reader = await query.ExecuteReaderAsync())
            { await reader.ReadAsync(); exists = reader.GetInt32(0) == 1; loginExists = reader.GetInt32(1) == 1; }
            var owned = false;
            if (exists)
            {
                await using var database = new SqlConnection(AdminConnection(service.Database));
                await database.OpenAsync();
                await using var marker = database.CreateCommand();
                marker.CommandText = "SELECT CAST(value AS nvarchar(100)) FROM sys.extended_properties WHERE class=0 AND name=N'CZone.Service'";
                owned = string.Equals(Convert.ToString(await marker.ExecuteScalarAsync()), service.Name, StringComparison.Ordinal);
            }
            inventory.Add(new { service.Database, Exists = exists, Owned = owned, LoginExists = loginExists });
        }
        Console.WriteLine(JsonSerializer.Serialize(new { TrustedEncryptedTcp = true, Databases = inventory }));
        return 0;
    }
    if (args[0] == "check-tls")
    {
        await using var connection = new SqlConnection(AdminConnection("master"));
        await connection.OpenAsync();
        await RequireEncryptedTcp(connection);
        Console.WriteLine("PASS TCP / TRUE: Microsoft.Data.SqlClient verified the server certificate and encrypted connection.");
        return 0;
    }
    if (args[0] is "provision" or "provision-tests")
    {
        // Check every configuration before making the first database change.
        foreach (var service in services) _ = GetServiceConnection(service);
        await using var admin = new SqlConnection(AdminConnection("master"));
        await admin.OpenAsync();
        await RequireEncryptedTcp(admin);
        foreach (var service in services) await Provision(admin, service);
    }
    foreach (var service in services) await VerifyIsolation(service);
    return 0;
}
catch (Exception exception) when (exception is SqlException or InvalidOperationException or ArgumentException)
{
    // Never print configuration, password values, SQL batches or exception stack traces.
    Console.Error.WriteLine(args[0] == "check-tls" ? exception.Message : exception is SqlException sql
        ? $"SQL setup failed (number {sql.Number}). Verify trusted TLS, authentication and database permissions. No database was deleted."
        : exception.Message);
    return 1;
}

static string AdminConnection(string database) => new SqlConnectionStringBuilder
{
    DataSource = "tcp:127.0.0.1,1433", HostNameInCertificate = "localhost", InitialCatalog = database, IntegratedSecurity = true,
    Encrypt = SqlConnectionEncryptOption.Mandatory, TrustServerCertificate = false, ConnectTimeout = 5
}.ConnectionString;

static SqlConnectionStringBuilder GetServiceConnection(ServiceDatabase service)
{
    var configuration = new ConfigurationBuilder().AddUserSecrets($"CZone.{service.Name}.Api-{service.Profile}").Build();
    var value = configuration.GetConnectionString("Database")
        ?? throw new InvalidOperationException("Missing local database credentials. Run scripts/Initialize-LocalSecrets.ps1 first.");
    var builder = new SqlConnectionStringBuilder(value);
    if (builder.DataSource != "tcp:127.0.0.1,1433" || builder.HostNameInCertificate != "localhost" || builder.InitialCatalog != service.Database ||
        builder.UserID != service.Login || builder.IntegratedSecurity || builder.TrustServerCertificate ||
        builder.Encrypt != SqlConnectionEncryptOption.Mandatory || builder.Password.Length is < 20 or > 128)
        throw new InvalidOperationException($"Unexpected local connection settings for {service.Name}; no changes applied.");
    return builder;
}

static async Task RequireEncryptedTcp(SqlConnection connection, int? observedSessionId = null)
{
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT CASE WHEN net_transport = 'TCP' AND encrypt_option = 'TRUE' THEN 1 ELSE 0 END FROM sys.dm_exec_connections WHERE "
        + (observedSessionId.HasValue ? "session_id = @sessionId" : "session_id = @@SPID");
    if (observedSessionId.HasValue) command.Parameters.AddWithValue("@sessionId", observedSessionId.Value);
    if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1)
        throw new InvalidOperationException("A trusted encrypted TCP SQL connection is required.");
}

static async Task Provision(SqlConnection admin, ServiceDatabase service)
{
    var credentials = GetServiceConnection(service);
    await using (var exists = admin.CreateCommand())
    {
        exists.CommandText = "SELECT COUNT(*) FROM sys.databases WHERE name = @name";
        exists.Parameters.AddWithValue("@name", service.Database);
        if (Convert.ToInt32(await exists.ExecuteScalarAsync()) == 0)
        {
            // Database/schema identifiers come exclusively from the fixed allowlist above.
            await using var create = admin.CreateCommand();
            create.CommandText = $"CREATE DATABASE [{service.Database}]";
            await create.ExecuteNonQueryAsync();
            await using var mark = new SqlConnection(AdminConnection(service.Database));
            await mark.OpenAsync();
            await using var marker = mark.CreateCommand();
            marker.CommandText = "EXEC sys.sp_addextendedproperty @name=N'CZone.Service', @value=@service";
            marker.Parameters.AddWithValue("@service", service.Name);
            await marker.ExecuteNonQueryAsync();
            Console.WriteLine($"Created {service.Database}.");
        }
    }
    await using var database = new SqlConnection(AdminConnection(service.Database));
    await database.OpenAsync();
    await using (var marker = database.CreateCommand())
    {
        marker.CommandText = "SELECT CAST(value AS nvarchar(100)) FROM sys.extended_properties WHERE class = 0 AND name = N'CZone.Service'";
        if ((string?)await marker.ExecuteScalarAsync() != service.Name)
            throw new InvalidOperationException($"Refusing to modify unmarked existing database {service.Database}. Back up and inspect it manually.");
    }
    await using (var login = admin.CreateCommand())
    {
        login.CommandText = $"""
            IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = @login)
            BEGIN
                DECLARE @statement nvarchar(max) = N'CREATE LOGIN ' + QUOTENAME(@login)
                    + N' WITH PASSWORD = ' + QUOTENAME(@password, '''')
                    + N', DEFAULT_DATABASE = [{service.Database}], CHECK_POLICY = ON, CHECK_EXPIRATION = OFF';
                EXEC sys.sp_executesql @statement;
            END;
            IF EXISTS (SELECT 1 FROM sys.server_principals WHERE name = @login AND (type <> 'S' OR default_database_name <> @database))
                THROW 51000, 'Existing login does not match the expected service identity.', 1;
            IF IS_SRVROLEMEMBER('sysadmin', @login) = 1
                THROW 51000, 'Refusing a sysadmin service login.', 1;
            """;
        login.Parameters.AddWithValue("@login", service.Login);
        login.Parameters.AddWithValue("@password", credentials.Password);
        login.Parameters.AddWithValue("@database", service.Database);
        await login.ExecuteNonQueryAsync();
    }
    await using (var permissions = database.CreateCommand())
    {
        permissions.CommandText = $"""
            IF SCHEMA_ID(N'{service.Schema}') IS NULL EXEC(N'CREATE SCHEMA [{service.Schema}] AUTHORIZATION [dbo]');
            IF DATABASE_PRINCIPAL_ID(N'{service.Login}') IS NULL
                CREATE USER [{service.Login}] FOR LOGIN [{service.Login}] WITH DEFAULT_SCHEMA = [{service.Schema}];
            GRANT CONNECT TO [{service.Login}];
            GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::[{service.Schema}] TO [{service.Login}];
            """;
        await permissions.ExecuteNonQueryAsync();
    }
    Console.WriteLine($"Configured restricted {service.Name} credentials. No password was printed.");
}

static async Task VerifyIsolation(ServiceDatabase service)
{
    var credentials = GetServiceConnection(service);
    await using var connection = new SqlConnection(credentials.ConnectionString);
    await connection.OpenAsync();
    // Inspect through the setup administrator, without granting server diagnostic permissions to apps.
    await using var inspector = new SqlConnection(AdminConnection("master"));
    await inspector.OpenAsync();
    await using var session = connection.CreateCommand();
    session.CommandText = "SELECT @@SPID";
    await RequireEncryptedTcp(inspector, Convert.ToInt32(await session.ExecuteScalarAsync()));
    await using (var permissions = connection.CreateCommand())
    {
        permissions.CommandText = $"""
            SELECT CASE WHEN COALESCE(IS_SRVROLEMEMBER('sysadmin'), 0) = 0
                AND COALESCE(IS_MEMBER('db_owner'), 0) = 0
                AND HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'CREATE TABLE') = 0
                AND HAS_PERMS_BY_NAME(N'{service.Schema}', 'SCHEMA', 'SELECT') = 1
                AND HAS_PERMS_BY_NAME(N'{service.Schema}', 'SCHEMA', 'INSERT') = 1
                AND HAS_PERMS_BY_NAME(N'{service.Schema}', 'SCHEMA', 'UPDATE') = 1
                AND HAS_PERMS_BY_NAME(N'{service.Schema}', 'SCHEMA', 'DELETE') = 1 THEN 1 ELSE 0 END
            """;
        if (Convert.ToInt32(await permissions.ExecuteScalarAsync()) != 1)
            throw new InvalidOperationException($"Unexpected permissions for {service.Name}.");
    }
    foreach (var other in new[] { "Identity", "Inventory", "Orders" }.Where(name => name != service.Name))
    {
        await using var denied = connection.CreateCommand();
        denied.CommandText = $"USE [{new ServiceDatabase(other, other.ToLowerInvariant(), service.Tests).Database}]";
        try { await denied.ExecuteNonQueryAsync(); }
        catch (SqlException exception) when (exception.Number is 916 or 229) { continue; }
        throw new InvalidOperationException($"Cross-database access was not denied for {service.Name} → {other}.");
    }
    Console.WriteLine($"PASS {service.Name}: trusted encrypted TCP, own-schema DML, no DDL/db_owner/sysadmin, other service databases denied.");
}

internal sealed record ServiceDatabase(string Name, string Schema, bool Tests = false)
{
    public string Profile => Tests ? "tests" : "development";
    public string Database => $"CZone{Name}{(Tests ? "Test" : "")}Db";
    public string Login => $"czone_{Name.ToLowerInvariant()}{(Tests ? "_test" : "")}_app";
}
