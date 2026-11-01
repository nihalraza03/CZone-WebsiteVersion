using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    public async Task RunSetupRepeatAsync()
    {
        var before = await SetupSnapshotAsync();
        for (var pass = 1; pass <= 2; pass++)
        {
            var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() };
            foreach (var argument in new[] { "-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-File", Path.GetFullPath("scripts/Setup-CZone.ps1"), "-Initialize", "-ForTests", "-NoBuild" }) start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(3));
            Require(process.ExitCode == 0, "Explicit test setup failed; inspect the preceding safe setup checks.");
            var after = await SetupSnapshotAsync();
            Require(before.Count == after.Count && before.All(item => after.TryGetValue(item.Key, out var digest) && item.Value == digest),
                "Repeat setup changed existing SQL rows, credentials, certificates, images or key material.");
            Pass($"repeat setup pass {pass}: logical SQL rows, semantic configuration and private file hashes unchanged; called from outside the repository");
        }
        Directory.CreateDirectory(".local/setup-checks");
        await File.WriteAllTextAsync(".local/setup-checks/repeat-result.json", JsonSerializer.Serialize(new
        { VerifiedAtUtc = DateTimeOffset.UtcNow, Passes = 2, SnapshotsCompared = before.Count, Scope = "existing isolated test setup, same Windows user; not fresh-machine proof" }));
    }

    private async Task<Dictionary<string, string>> SetupSnapshotAsync()
    {
        var result = new Dictionary<string, string>();
        foreach (var service in new[] { "Identity.Api", "Inventory.Api", "Orders.Api", "Web" })
        {
            var configuration = new ConfigurationBuilder().AddUserSecrets("CZone." + service + "-tests").Build();
            var values = configuration.AsEnumerable().Where(item => item.Value is not null).OrderBy(item => item.Key, StringComparer.Ordinal).ToArray();
            result[service + " configuration"] = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values)));
        }
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZoneTests");
        Require(string.Equals(check.Orders["LocalProfile:DataRoot"], root, StringComparison.OrdinalIgnoreCase), "Setup repeat check requires the isolated test root.");
        foreach (var path in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            result["file " + Path.GetRelativePath(root, path)] = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path)));
        var tables = new[]
        {
            (check.Identity,"CZoneIdentityTestDb","identity","AspNetUsers","[Id]"),
            (check.Identity,"CZoneIdentityTestDb","identity","AspNetRoles","[Id]"),
            (check.Identity,"CZoneIdentityTestDb","identity","AspNetUserRoles","[UserId],[RoleId]"),
            (check.Identity,"CZoneIdentityTestDb","identity","ServiceClients","[ClientId]"),
            (check.Identity,"CZoneIdentityTestDb","identity","AuditEvents","[Id]"),
            (check.Inventory,"CZoneInventoryTestDb","inventory","Products","[Id]"),
            (check.Inventory,"CZoneInventoryTestDb","inventory","Brands","[Id]"),
            (check.Inventory,"CZoneInventoryTestDb","inventory","Categories","[Id]"),
            (check.Inventory,"CZoneInventoryTestDb","inventory","AuditEvents","[Id]"),
            (check.Orders,"CZoneOrdersTestDb","orders","Orders","[Id]"),
            (check.Orders,"CZoneOrdersTestDb","orders","OrderItems","[OrderId],[ProductId]"),
            (check.Orders,"CZoneOrdersTestDb","orders","Payments","[Id]"),
            (check.Orders,"CZoneOrdersTestDb","orders","AuditEvents","[Id]")
        };
        foreach (var (configuration, database, schema, table, order) in tables)
        {
            await using var connection = await check.OpenDatabase(configuration, database);
            await using var command = connection.CreateCommand();
            // Identifiers are the fixed test-table allowlist above. No SQL content or hashes are printed/persisted.
            command.CommandText = $"SELECT * FROM [{schema}].[{table}] ORDER BY {order} FOR JSON PATH";
            await using var reader = await command.ExecuteReaderAsync();
            var json = new StringBuilder();
            while (await reader.ReadAsync()) json.Append(reader.GetString(0));
            result[schema + "." + table] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json.ToString())));
        }
        return result;
    }
}
