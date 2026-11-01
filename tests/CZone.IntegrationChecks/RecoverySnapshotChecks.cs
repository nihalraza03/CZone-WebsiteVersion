using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CZone.Contracts;
using CZone.Orders.Api.Data;
using CZone.Orders.Api.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SkiaSharp;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    public async Task RunRecoverySnapshotAsync(bool withRuntime = false)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The recovery snapshot uses Windows DPAPI.");
        var runId = Guid.NewGuid().ToString("N");
        var proof = Path.GetFullPath(Path.Combine(".local", "recovery-proof", runId));
        var testRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZoneTests");
        Require(string.Equals(Path.GetFullPath(check.Orders["LocalProfile:DataRoot"]!), testRoot, StringComparison.OrdinalIgnoreCase), "Recovery requires the isolated test storage root.");
        await CleanupAsync();
        Directory.CreateDirectory(proof);
        string? imageSource = null;
        var completed = false;
        try
        {
            admin = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
            cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
            using (var response = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/brands", new LookupInput("M3-Recovery-" + suffix), admin))
            { await Expect(response, 201, "snapshot brand"); brand = (await response.Content.ReadFromJsonAsync<LookupDto>())!.Id; }
            using (var response = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/categories", new LookupInput("M3-Recovery-" + suffix), admin))
            { await Expect(response, 201, "snapshot category"); category = (await response.Content.ReadFromJsonAsync<LookupDto>())!.Id; }
            var product = await ProductAsync("recovery-snapshot", 3);
            using (var bitmap = new SKBitmap(2, 2))
            using (var image = SKImage.FromBitmap(bitmap))
            using (var png = image.Encode(SKEncodedImageFormat.Png, 100))
            using (var upload = new MultipartFormDataContent())
            {
                upload.Add(new ByteArrayContent(png.ToArray()), "file", "recovery.png");
                using var response = await check.Call(InventoryUrl, HttpMethod.Post, $"/api/v1/products/{product.Id}/image", upload, admin, product.Version);
                await Expect(response, 200, "snapshot image upload");
            }
            var order = await TerminalAsync((await SubmitAsync(Request(product, paid: 1))).Id);
            Require(order.State == "Confirmed", "Recovery fixture did not confirm.");
            Require(Convert.ToString(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT [Intent] FROM [orders].[Orders] WHERE [Id]=@id", order.Id)) == "Done", "Recovery fixture has unfinished intent.");
            var imageKey = Convert.ToString(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT [ImageKey] FROM [inventory].[Products] WHERE [Id]=@id", product.Id))!;
            Require(Regex.IsMatch(imageKey, "\\A[a-f0-9]{32}\\.png\\z"), "Unsafe fixture image name.");
            imageSource = Path.Combine(testRoot, "Inventory", "images", imageKey);
            // Exercise the real Web key ring before freezing the application set.
            using (var response = await check.Http.GetAsync(WebUrl + "/Account/SignIn")) await Expect(response, 200, "snapshot Web key warm-up");
            await StopSnapshotAppsAsync();
            Pass("all four owned test apps quiesced before multi-database/file snapshot");

            var restoredConfiguration = new Dictionary<string, IConfiguration>();
            foreach (var service in new[] { "Identity.Api", "Inventory.Api", "Orders.Api", "Web" })
            {
                var source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets", "CZone." + service + "-tests", "secrets.json");
                var clear = await File.ReadAllBytesAsync(source);
                var target = Path.Combine(proof, service + "-settings.dpapi");
                var entropy = Encoding.UTF8.GetBytes("CZone.RecoverySnapshot.v1");
                try
                {
                    var protectedBytes = ProtectedData.Protect(clear, entropy, DataProtectionScope.CurrentUser);
                    await File.WriteAllBytesAsync(target, protectedBytes);
                    var recovered = ProtectedData.Unprotect(await File.ReadAllBytesAsync(target), entropy, DataProtectionScope.CurrentUser);
                    try
                    {
                        Require(clear.AsSpan().SequenceEqual(recovered), "Protected configuration snapshot changed.");
                        using var stream = new MemoryStream(recovered);
                        restoredConfiguration[service] = new ConfigurationBuilder().AddJsonStream(stream).Build();
                    }
                    finally { CryptographicOperations.ZeroMemory(recovered); }
                }
                finally { CryptographicOperations.ZeroMemory(clear); }
            }
            Pass("all four local configurations recovered from encrypted DPAPI snapshots, never plaintext files");

            var ringProofs = new List<string>();
            foreach (var service in new[] { "Identity", "Web" })
            {
                var source = new DirectoryInfo(Path.Combine(testRoot, service, "protection-keys"));
                var destination = Directory.CreateDirectory(Path.Combine(proof, service + "-protection-keys"));
                var keys = source.GetFiles("*.xml");
                Require(keys.Length > 0, "Expected persistent protection keys are missing; recovery must not regenerate them.");
                var originalHashes = keys.ToDictionary(file => file.Name, file => SHA256.HashData(File.ReadAllBytes(file.FullName)));
                var canary = RandomNumberGenerator.GetBytes(32);
                var protectedCanary = SnapshotProtector(source, service).Protect(canary);
                foreach (var file in keys) File.Copy(file.FullName, Path.Combine(destination.FullName, file.Name));
                Require(SnapshotProtector(destination, service).Unprotect(protectedCanary).AsSpan().SequenceEqual(canary), "Restored data-protection ring cannot decrypt its prior payload.");
                Require(keys.All(file => SHA256.HashData(File.ReadAllBytes(file.FullName)).AsSpan().SequenceEqual(originalHashes[file.Name])), "Source protection key changed during snapshot.");
                ringProofs.Add(service);
            }
            var missing = Directory.CreateDirectory(Path.Combine(proof, "missing-ring"));
            var missingRejected = false;
            try { _ = SnapshotProtector(missing, "Web").Protect(RandomNumberGenerator.GetBytes(32)); }
            catch (CryptographicException) { missingRejected = true; }
            Require(missingRejected && missing.GetFiles().Length == 0, "Missing protection keys were silently regenerated.");
            Pass("Identity/Web copied key rings decrypt prior canaries; automatic generation disabled; missing ring rejected");

            var publicCopy = Path.Combine(proof, "validation.cer");
            File.Copy(restoredConfiguration["Identity.Api"]["Jwt:ValidationCertificatePath"]!, publicCopy);
            using (var store = new X509Store(StoreName.My, StoreLocation.CurrentUser))
            {
                store.Open(OpenFlags.ReadOnly);
                using var signer = store.Certificates.Find(X509FindType.FindByThumbprint, restoredConfiguration["Identity.Api"]["Signing:CertificateThumbprint"] ?? throw new CheckFailure("Signing configuration missing."), false)
                    .OfType<X509Certificate2>().Single();
                Require(signer.HasPrivateKey, "Test signing private key missing.");
                var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
                var pfx = Path.Combine(proof, "signer.pfx");
                await File.WriteAllBytesAsync(pfx, signer.Export(X509ContentType.Pfx, password));
                var passwordBytes = Encoding.UTF8.GetBytes(password);
                try
                {
                    var wrapped = ProtectedData.Protect(passwordBytes, Encoding.UTF8.GetBytes("CZone.RecoveryPfx.v1"), DataProtectionScope.CurrentUser);
                    await File.WriteAllBytesAsync(Path.Combine(proof, "signer-password.dpapi"), wrapped);
                    var recovered = ProtectedData.Unprotect(await File.ReadAllBytesAsync(Path.Combine(proof, "signer-password.dpapi")), Encoding.UTF8.GetBytes("CZone.RecoveryPfx.v1"), DataProtectionScope.CurrentUser);
                    try
                    {
                        using var imported = X509CertificateLoader.LoadPkcs12FromFile(pfx, Encoding.UTF8.GetString(recovered), X509KeyStorageFlags.EphemeralKeySet);
                        using var validation = X509CertificateLoader.LoadCertificateFromFile(publicCopy);
                        Require(imported.Thumbprint == validation.Thumbprint, "Recovered signing/validation certificate mismatch.");
                        using var privateKey = imported.GetRSAPrivateKey()!;
                        using var publicKey = validation.GetRSAPublicKey()!;
                        var challenge = RandomNumberGenerator.GetBytes(32);
                        Require(publicKey.VerifyData(challenge, privateKey.SignData(challenge, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), "Recovered RS256 key cannot sign for its public validator.");
                    }
                    finally { CryptographicOperations.ZeroMemory(recovered); }
                }
                finally { CryptographicOperations.ZeroMemory(passwordBytes); }
            }
            Pass("password-encrypted signing PFX and protected password recovered; matching public key verified; no certificate-store import");

            var phoneCopy = Path.Combine(proof, "phone-keys.json");
            File.Copy(restoredConfiguration["Orders.Api"]["Encryption:KeyFile"]!, phoneCopy);
            var imageCopy = Path.Combine(proof, imageKey);
            File.Copy(imageSource, imageCopy);
            var sourceImageBytes = await File.ReadAllBytesAsync(imageSource);
            var copiedImageBytes = await File.ReadAllBytesAsync(imageCopy);
            Require(SHA256.HashData(sourceImageBytes).AsSpan().SequenceEqual(SHA256.HashData(copiedImageBytes)), "Snapshot image differs.");

            var sources = new[] { ("Identity", check.Identity), ("Inventory", check.Inventory), ("Orders", check.Orders) };
            var restored = new Dictionary<string, string>();
            var owned = new List<(string Name, string Data, string Backup)>();
            await using var sqlAdmin = new SqlConnection("Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;Connect Timeout=5");
            await sqlAdmin.OpenAsync();
            async Task<object?> Sql(string sql, params (string Name, object Value)[] parameters)
            {
                await using var command = sqlAdmin.CreateCommand(); command.CommandText = sql; command.CommandTimeout = 90;
                foreach (var item in parameters) command.Parameters.AddWithValue(item.Name, item.Value);
                return await command.ExecuteScalarAsync();
            }
            try
            {
                foreach (var (service, configuration) in sources)
                {
                    await using (var guard = await check.OpenDatabase(configuration, "CZone" + service + "TestDb")) { }
                    var target = "CZone" + service + "RecoveryTest_" + runId;
                    Require(Regex.IsMatch(target, "\\ACZone(?:Identity|Inventory|Orders)RecoveryTest_[0-9a-f]{32}\\z") && await Sql("SELECT DB_ID(@name)", ("@name", target)) is DBNull or null, "Refusing an existing/unsafe restore database.");
                    var backup = Path.Combine(Convert.ToString(await Sql("SELECT SERVERPROPERTY('InstanceDefaultBackupPath')"))!, target + ".bak");
                    var data = Path.Combine(Convert.ToString(await Sql("SELECT SERVERPROPERTY('InstanceDefaultDataPath')"))!, target + ".mdf");
                    var log = Path.Combine(Convert.ToString(await Sql("SELECT SERVERPROPERTY('InstanceDefaultLogPath')"))!, target + ".ldf");
                    var logical = new List<(string Name, byte Type)>();
                    await using (var command = sqlAdmin.CreateCommand())
                    {
                        command.CommandText = "SELECT [name],[type] FROM sys.master_files WHERE [database_id]=DB_ID(@name) ORDER BY [type]";
                        command.Parameters.AddWithValue("@name", "CZone" + service + "TestDb");
                        await using var reader = await command.ExecuteReaderAsync();
                        while (await reader.ReadAsync()) logical.Add((reader.GetString(0), reader.GetByte(1)));
                    }
                    Require(logical.Count == 2 && logical[0].Type == 0 && logical[1].Type == 1, "Unsupported database file layout; refusing inferred mapping.");
                    await Sql($"BACKUP DATABASE [CZone{service}TestDb] TO DISK=@backup WITH COPY_ONLY,CHECKSUM", ("@backup", backup));
                    await Sql("RESTORE VERIFYONLY FROM DISK=@backup WITH CHECKSUM", ("@backup", backup));
                    owned.Add((target, data, backup));
                    await Sql($"RESTORE DATABASE [{target}] FROM DISK=@backup WITH MOVE @logicalData TO @data, MOVE @logicalLog TO @log, RECOVERY,CHECKSUM",
                        ("@backup", backup), ("@logicalData", logical[0].Name), ("@logicalLog", logical[1].Name), ("@data", data), ("@log", log));
                    restored[service] = new SqlConnectionStringBuilder(restoredConfiguration[service + ".Api"].GetConnectionString("Database")) { InitialCatalog = target, Pooling = false }.ConnectionString;
                    Pass(service + " COPY_ONLY/CHECKSUM backup, VERIFYONLY and new disposable database restore");
                }
                await using (var connection = new SqlConnection(restored["Identity"]))
                {
                    await connection.OpenAsync();
                    await using var command = connection.CreateCommand();
                    command.CommandText = "SELECT u.[PasswordHash], (SELECT COUNT(*) FROM [identity].[AspNetUserRoles] ur JOIN [identity].[AspNetRoles] r ON r.[Id]=ur.[RoleId] WHERE ur.[UserId]=u.[Id] AND r.[NormalizedName]='CASHIER') FROM [identity].[AspNetUsers] u WHERE u.[NormalizedUserName]='CASHIER'";
                    await using var reader = await command.ExecuteReaderAsync();
                    Require(await reader.ReadAsync() && reader.GetInt32(1) == 1, "Restored account/role is missing.");
                    Require(new PasswordHasher<object>().VerifyHashedPassword(new object(), reader.GetString(0), check.Identity["Seed:CashierPassword"]!) != PasswordVerificationResult.Failed, "Restored password hash does not verify.");
                }
                await using (var connection = new SqlConnection(restored["Inventory"]))
                {
                    await connection.OpenAsync();
                    await using var command = connection.CreateCommand();
                    command.CommandText = "SELECT [OnHand],[Reserved],[ImageKey],[BrandId],[CategoryId] FROM [inventory].[Products] WHERE [Id]=@id";
                    command.Parameters.AddWithValue("@id", product.Id);
                    await using var reader = await command.ExecuteReaderAsync();
                    Require(await reader.ReadAsync() && reader.GetInt32(0) == 2 && reader.GetInt32(1) == 0 && reader.GetString(2) == imageKey && reader.GetGuid(3) == brand && reader.GetGuid(4) == category, "Restored stock/catalog/image reference differs.");
                }
                await using (var database = new OrdersDbContext(new DbContextOptionsBuilder<OrdersDbContext>().UseSqlServer(restored["Orders"]).Options))
                {
                    var saved = await database.Orders.Include(item => item.Items).AsNoTracking().SingleAsync(item => item.Id == order.Id);
                    var phoneConfiguration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Encryption:KeyFile"] = phoneCopy }).Build();
                    using var phones = new PhoneCipher(phoneConfiguration);
                    Require(saved.State == "Confirmed" && saved.Intent == "Done" && saved.Items.Count == 1 && saved.PaidAmount == 1 && saved.GrandTotal == 10 && phones.Decrypt(saved) == "+923001234567", "Restored order/envelope/totals differ.");
                    Require(await database.Payments.CountAsync(payment => payment.OrderId == saved.Id && payment.Amount == 1) == 1, "Restored initial payment missing/duplicated.");
                }
                Pass("restored account/hash/role, stock/catalog/image, encrypted order/item and payment verified through restricted SQL logins");
                if (withRuntime)
                {
                    await RecoveryRuntimeChecks.RunAsync(check, proof, restoredConfiguration, restored, order.Id, product.Id, imageKey);
                    Require(Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT [OnHand] FROM [inventory].[Products] WHERE [Id]=@id", product.Id)) == 2,
                        "Restored runtime modified source stock.");
                }
                completed = true;
            }
            finally
            {
                foreach (var item in owned.AsEnumerable().Reverse())
                {
                    if (await Sql("SELECT DB_ID(@name)", ("@name", item.Name)) is DBNull or null) continue;
                    var actual = Convert.ToString(await Sql("SELECT [physical_name] FROM sys.master_files WHERE [database_id]=DB_ID(@name) AND [type]=0", ("@name", item.Name)));
                    Require(string.Equals(actual, item.Data, StringComparison.OrdinalIgnoreCase), "Refusing restore cleanup: mapped data file differs.");
                    await Sql($"ALTER DATABASE [{item.Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{item.Name}]");
                    Require(await Sql("SELECT DB_ID(@name)", ("@name", item.Name)) is DBNull or null, "Disposable restore database was not removed.");
                }
                await File.WriteAllTextAsync(Path.Combine(proof, "result.json"), JsonSerializer.Serialize(new
                {
                    VerifiedAtUtc = DateTimeOffset.UtcNow, Passed = completed,
                    Scope = withRuntime ? "same Windows user/SQL instance; V2-staged settings/keys and restored four-app runtime; original signing certificate store retained; not cross-user recovery" : "same Windows user/machine and SQL instance; not fresh-Windows disaster recovery or restored app startup",
                    RestoredRuntimeVerified = withRuntime && completed,
                    Restores = owned.Select(item => new { item.Name, item.Backup }), DataProtectionRings = ringProofs,
                    ConfigurationSnapshots = 4, SigningPfxVerified = true, ImageVerified = true,
                    DisposedRestoreDatabases = owned.Count
                }, new JsonSerializerOptions(Json) { WriteIndented = true }));
            }
        }
        finally
        {
            await CleanupAsync();
            if (imageSource is not null && File.Exists(imageSource)) File.Delete(imageSource);
        }
        Pass("same-user recovery snapshot; all owned restore databases and source fixtures removed, encrypted proof retained privately");
    }

    private static IDataProtector SnapshotProtector(DirectoryInfo directory, string service) =>
        DataProtectionProvider.Create(directory, builder =>
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The recovery snapshot uses Windows DPAPI.");
            builder.SetApplicationName("CZone." + service).ProtectKeysWithDpapi().DisableAutomaticKeyGeneration();
        }).CreateProtector("CZone.RecoverySnapshot.v1");

    private static async Task StopSnapshotAppsAsync()
    {
        var start = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { "-NoProfile", "-ExecutionPolicy", "RemoteSigned", "-File", Path.GetFullPath("scripts/Stop-CZone.ps1"), "-ForTests" }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
        Require(process.ExitCode == 0, "Could not quiesce owned test app set.");
    }
}
