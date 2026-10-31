using System.Text.Json;
using CZone.Orders.Api.Data;
using CZone.Orders.Api.Services;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    private async Task BackupRestoreAsync()
    {
        var product = await ProductAsync("backup", 2);
        var original = await TerminalAsync((await SubmitAsync(Request(product, paid: 1m))).Id);
        Require(original.State == "Confirmed", "Backup fixture did not confirm.");
        // Setup-only Windows identity; application runtime still has no database administration permissions.
        await using var adminConnection = new SqlConnection("Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=False");
        await adminConnection.OpenAsync();
        async Task<object?> Scalar(string sql, params (string Name, object Value)[] parameters)
        {
            await using var command = adminConnection.CreateCommand(); command.CommandText = sql; command.CommandTimeout = 90;
            foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            return await command.ExecuteScalarAsync();
        }
        var restoreId = Guid.NewGuid().ToString("N");
        var destination = "CZoneOrdersRestoreTest_" + restoreId;
        Require(System.Text.RegularExpressions.Regex.IsMatch(destination, @"\ACZoneOrdersRestoreTest_[0-9a-f]{32}\z"), "Unsafe disposable restore name.");
        Require(await Scalar("SELECT DB_ID(@name)", ("@name", destination)) is DBNull or null, "Refusing to replace an existing restore database.");
        var backupDirectory = Convert.ToString(await Scalar("SELECT SERVERPROPERTY('InstanceDefaultBackupPath')"));
        var dataDirectory = Convert.ToString(await Scalar("SELECT SERVERPROPERTY('InstanceDefaultDataPath')"));
        var logDirectory = Convert.ToString(await Scalar("SELECT SERVERPROPERTY('InstanceDefaultLogPath')"));
        Require(!string.IsNullOrWhiteSpace(backupDirectory) && !string.IsNullOrWhiteSpace(dataDirectory) && !string.IsNullOrWhiteSpace(logDirectory), "SQL default backup/data paths are unavailable.");
        var backup = Path.Combine(backupDirectory!, "CZoneOrdersTest-" + restoreId + ".bak");
        var dataPath = Path.Combine(dataDirectory!, destination + ".mdf");
        var logPath = Path.Combine(logDirectory!, destination + ".ldf");
        var files = new List<(string Name, int Type)>();
        await using (var command = adminConnection.CreateCommand())
        {
            command.CommandText = "SELECT [name],[type] FROM sys.master_files WHERE [database_id]=DB_ID('CZoneOrdersTestDb') ORDER BY [type]";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync()) files.Add((reader.GetString(0), reader.GetByte(1)));
        }
        Require(files.Count == 2 && files[0].Type == 0 && files[1].Type == 1, "Expected exactly one test data and log file; refusing an inferred restore mapping.");
        await Scalar("BACKUP DATABASE [CZoneOrdersTestDb] TO DISK=@file WITH COPY_ONLY, CHECKSUM", ("@file", backup));
        var restoreAttempted = false;
        try
        {
            restoreAttempted = true;
            // Identifier contains only our fixed prefix and a newly generated hexadecimal GUID; all file/logical values are parameters.
            await Scalar($"RESTORE DATABASE [{destination}] FROM DISK=@file WITH MOVE @logicalData TO @data, MOVE @logicalLog TO @log, RECOVERY, CHECKSUM",
                ("@file", backup), ("@logicalData", files[0].Name), ("@logicalLog", files[1].Name), ("@data", dataPath), ("@log", logPath));
            var settings = new SqlConnectionStringBuilder(check.Orders.GetConnectionString("Database")) { InitialCatalog = destination, Pooling = false };
            await using (var restored = new SqlConnection(settings.ConnectionString))
            {
                await restored.OpenAsync();
                await using var command = restored.CreateCommand();
                command.CommandText = "SELECT [Id],[PhoneCiphertext],[PhoneNonce],[PhoneTag],[PhoneKeyId],[PhoneFormatVersion] FROM [orders].[Orders] WHERE [Id]=@id";
                command.Parameters.AddWithValue("@id", original.Id);
                await using var reader = await command.ExecuteReaderAsync();
                Require(await reader.ReadAsync(), "Restored encrypted fixture is missing.");
                var envelope = new Order { Id = reader.GetGuid(0), PhoneCiphertext = (byte[])reader[1], PhoneNonce = (byte[])reader[2],
                    PhoneTag = (byte[])reader[3], PhoneKeyId = reader.GetString(4), PhoneFormatVersion = reader.GetInt32(5) };
                var proof = Path.GetFullPath(".local/backup-proof"); Directory.CreateDirectory(proof);
                var keyCopy = Path.Combine(proof, "phone-keys-" + restoreId + ".json");
                File.Copy(check.Orders["Encryption:KeyFile"]!, keyCopy);
                using var reopened = new PhoneCipher(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Encryption:KeyFile"] = keyCopy }).Build());
                Require(reopened.Decrypt(envelope) == "+923001234567", "Restored ciphertext did not decrypt with its separately preserved key file.");
                await File.WriteAllTextAsync(Path.Combine(proof, "last-result.json"), JsonSerializer.Serialize(new { backup, keyCopy, destination, verifiedAtUtc = DateTimeOffset.UtcNow }));
            }
        }
        finally
        {
            if (restoreAttempted && await Scalar("SELECT DB_ID(@name)", ("@name", destination)) is not (DBNull or null))
            {
                // Never drop an arbitrary database: its newly generated name AND own mapped physical file must match.
                var actualFile = Convert.ToString(await Scalar("SELECT [physical_name] FROM sys.master_files WHERE [database_id]=DB_ID(@name) AND [type]=0", ("@name", destination)));
                Require(string.Equals(actualFile, dataPath, StringComparison.OrdinalIgnoreCase), "Refusing disposable database cleanup: physical target does not match our restore.");
                await Scalar($"ALTER DATABASE [{destination}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{destination}]");
            }
        }
        Pass("COPY_ONLY/checksummed Orders test backup, separate disposable SQL restore and encrypted phone recovery with a separately preserved DPAPI key file; owned restore database removed");
    }
}
