using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CZone.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SkiaSharp;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone2Checks : IDisposable
{
    private readonly CheckSupport check = new();
    private string admin = "", inventory = "", cashier = "", machine = "";
    private Guid adminId;
    private Guid xssProductId;
    private readonly string suffix = Guid.NewGuid().ToString("N")[..12];
    private readonly string fixturePassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "aA1!";

    public async Task RunAsync()
    {
        await CleanupFixtures();
        try
        {
            await HealthAndTokens();
            await AuthorizationAndAccounts();
            await CatalogAndConcurrency();
            await BrowserChecks.RunAsync(check.Identity, Path.GetFullPath(".local/milestone2-browser"), xssProductId);
            await Throttling();
        }
        finally { await CleanupFixtures(); }
    }

    private async Task HealthAndTokens()
    {
        foreach (var port in new[] { 7110, 7111, 7112, 7113 })
        {
            using var live = await check.Http.GetAsync($"https://localhost:{port}/health/live");
            await Expect(live, 200, "process liveness");
            using var ready = await check.Http.GetAsync($"https://localhost:{port}/health/ready");
            await Expect(ready, port == 7113 ? 503 : 200, "actual readiness");
        }
        var login = await check.Login("admin", check.Identity["Seed:AdminPassword"]!);
        admin = login.AccessToken; adminId = login.User!.Id;
        inventory = (await check.Login("inventory", check.Identity["Seed:InventoryPassword"]!)).AccessToken;
        cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
        Require(login.ExpiresAtUtc > DateTimeOffset.UtcNow.AddMinutes(9) && login.ExpiresAtUtc <= DateTimeOffset.UtcNow.AddMinutes(10), "Access token lifetime differs from 10 minutes.");
        using var service = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/service-token",
            new ServiceTokenRequest("czone-orders", check.Orders["Identity:ClientSecret"]!));
        await Expect(service, 200, "Orders machine login");
        machine = (await service.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
        using var anonymous = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products");
        await Expect(anonymous, 401, "missing JWT");
        using var valid = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products", token: admin);
        await Expect(valid, 200, "valid signed JWT");

        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        var thumbprint = check.Identity["Signing:CertificateThumbprint"]
            ?? throw new CheckFailure("Missing isolated test signing certificate configuration.");
        using var certificate = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false)[0];
        string Token(string issuer = "https://czone.tests.invalid", string audience = "czone-tests-api", bool expired = false,
            string kind = "user", string? algorithm = null, string? keyId = null)
        {
            var claims = new[] { new Claim("sub", adminId.ToString()), new Claim("jti", Guid.NewGuid().ToString()), new Claim("role", "Admin"), new Claim("token_kind", kind) };
            SecurityKey key = algorithm == SecurityAlgorithms.HmacSha256 ? new SymmetricSecurityKey(certificate.RawData) : new X509SecurityKey(certificate);
            if (keyId is not null) key.KeyId = keyId;
            var credential = new SigningCredentials(key, algorithm ?? SecurityAlgorithms.RsaSha256);
            return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer, audience, claims, DateTime.UtcNow.AddMinutes(-10), expired ? DateTime.UtcNow.AddMinutes(-2) : DateTime.UtcNow.AddMinutes(2), credential));
        }
        var parts = admin.Split('.');
        parts[2] = (parts[2][0] == 'A' ? 'B' : 'A') + parts[2][1..];
        foreach (var invalid in new[] { Token(issuer: "https://wrong.invalid"), Token(audience: "wrong"), Token(expired: true),
                     Token(kind: "unexpected"), Token(algorithm: SecurityAlgorithms.HmacSha256), Token(keyId: "unknown"), string.Join('.', parts) })
        {
            using var rejected = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products", token: invalid);
            await Expect(rejected, 401, "invalid JWT rejected");
        }
        Pass("HTTPS health; real staff/machine issuance; missing, expired, wrong issuer/audience/kind/algorithm/key and tampered JWT rejection");
    }

    private async Task AuthorizationAndAccounts()
    {
        using var cashierDenied = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/products", new { }, cashier);
        await Expect(cashierDenied, 403, "Cashier catalog mutation");
        using var inventoryDenied = await check.Call(IdentityUrl, HttpMethod.Get, "/api/v1/users", token: inventory);
        await Expect(inventoryDenied, 403, "InventoryManager user administration");
        using var machineDenied = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products", token: machine);
        await Expect(machineDenied, 403, "machine token on staff API");
        using var machineAdminDenied = await check.Call(IdentityUrl, HttpMethod.Get, "/api/v1/users", token: machine);
        await Expect(machineAdminDenied, 403, "machine token on Admin API");
        using var lastAdmin = await check.Call(IdentityUrl, HttpMethod.Patch, $"/api/v1/users/{adminId}", new UpdateStaffRequest(false, ["Cashier"]), admin);
        await Expect(lastAdmin, 409, "last active Admin protection");

        var user = await CreateUser("cashier", ["Cashier"]);
        var samePasswordUser = await CreateUser("salt", ["Cashier"]);
        await using (var database = await check.OpenDatabase(check.Identity, "CZoneIdentityTestDb"))
        {
            await using var hashes = database.CreateCommand();
            hashes.CommandText = "SELECT [PasswordHash] FROM [identity].[AspNetUsers] WHERE [Id] IN (@first, @second)";
            hashes.Parameters.AddWithValue("@first", user.Id); hashes.Parameters.AddWithValue("@second", samePasswordUser.Id);
            await using var reader = await hashes.ExecuteReaderAsync();
            var values = new List<string>(); while (await reader.ReadAsync()) values.Add(reader.GetString(0));
            Require(values.Count == 2 && values[0] != values[1] && values.All(hash => hash != fixturePassword), "Passwords were not independently salted/hashed.");
            Require(values.All(hash => new PasswordHasher<object>().VerifyHashedPassword(new object(), hash, fixturePassword) != PasswordVerificationResult.Failed), "Supported Identity password verification failed.");
        }
        using var unknown = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest("check-missing-" + suffix, fixturePassword));
        using var wrong = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest(user.Username, "Wrong" + fixturePassword));
        await Expect(unknown, 401, "unknown login"); await Expect(wrong, 401, "wrong login");
        using var unknownJson = JsonDocument.Parse(await unknown.Content.ReadAsStringAsync());
        using var wrongJson = JsonDocument.Parse(await wrong.Content.ReadAsStringAsync());
        Require(unknownJson.RootElement.GetProperty("title").GetString() == wrongJson.RootElement.GetProperty("title").GetString(), "Login disclosed account existence.");

        var lockUser = await CreateUser("lock", ["Cashier"]);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failure = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest(lockUser.Username, "Wrong" + fixturePassword));
            await Expect(failure, 401, "failed login before lockout");
        }
        using var locked = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest(lockUser.Username, fixturePassword));
        await Expect(locked, 401, "correct password while locked out");
        await using (var database = await check.OpenDatabase(check.Identity, "CZoneIdentityTestDb"))
        {
            await using var command = database.CreateCommand(); command.CommandText = "SELECT [LockoutEnd] FROM [identity].[AspNetUsers] WHERE [Id]=@id"; command.Parameters.AddWithValue("@id", lockUser.Id);
            Require(await command.ExecuteScalarAsync() is DateTimeOffset end && end > DateTimeOffset.UtcNow.AddMinutes(14), "Persistent 15-minute lockout was not recorded.");
        }
        await PasswordResets(user);
        var changer = await CreateUser("change", ["Cashier"]);
        var changeToken = (await check.Login(changer.Username, fixturePassword)).AccessToken;
        var changedPassword = fixturePassword + "Z9!";
        using var changed = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/change-password", new ChangePasswordRequest(fixturePassword, changedPassword), changeToken);
        await Expect(changed, 204, "change own password");
        _ = await check.Login(changer.Username, changedPassword);
        using var disabled = await check.Call(IdentityUrl, HttpMethod.Patch, $"/api/v1/users/{changer.Id}", new UpdateStaffRequest(false, ["Cashier"]), admin);
        await Expect(disabled, 200, "disable account");
        using var newIssuance = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest(changer.Username, changedPassword));
        await Expect(newIssuance, 401, "disabled account new issuance");
        await LastAdminRace();
        Pass("RBAC and token-kind restrictions; salted Identity hashes; generic login errors; persistent lockout; reset/change/disable; last-Admin race");
    }

    private async Task<StaffProfile> CreateUser(string label, string[] roles)
    {
        using var response = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/users",
            new CreateStaffRequest($"check-{label}-{suffix}", $"check-{label}-{suffix}@czone.example.invalid", fixturePassword, roles), admin);
        await Expect(response, 201, "Admin creates staff account");
        return (await response.Content.ReadFromJsonAsync<StaffProfile>())!;
    }

    private async Task PasswordResets(StaffProfile user)
    {
        var sink = Path.Combine(check.Identity["LocalProfile:DataRoot"]!, "mail-sink");
        async Task<ResetPasswordRequest> RequestReset()
        {
            var previous = Directory.Exists(sink) ? Directory.GetFiles(sink).ToHashSet() : [];
            using var known = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/forgot-password", new ForgotPasswordRequest(user.Email));
            using var unknown = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/forgot-password", new ForgotPasswordRequest($"missing-{suffix}@czone.example.invalid"));
            await Expect(known, 202, "known reset acknowledgement"); await Expect(unknown, 202, "unknown reset acknowledgement");
            var body = await known.Content.ReadAsStringAsync();
            Require(body == await unknown.Content.ReadAsStringAsync() && !body.Contains("https://", StringComparison.Ordinal), "Reset API exposed a link or account existence.");
            var messageFile = Directory.GetFiles(sink).Except(previous).Single();
            var message = await File.ReadAllTextAsync(messageFile);
            message = message.Replace("=\r\n", "", StringComparison.Ordinal);
            if (message.Contains("Content-Transfer-Encoding: base64", StringComparison.OrdinalIgnoreCase))
                message = Encoding.UTF8.GetString(Convert.FromBase64String(message[(message.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4)..]));
            else message = Regex.Replace(message, "=([0-9A-Fa-f]{2})", match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());
            var link = Regex.Match(message, @"https://localhost:7110/Account/ResetPassword\?[^\s]+").Value;
            Require(link.Length > 0, "Private development mail sink did not receive the reset link.");
            var query = QueryHelpers.ParseQuery(new Uri(link).Query);
            return new ResetPasswordRequest(Guid.Parse(query["userId"].ToString()), query["token"].ToString(), fixturePassword + "Reset9!");
        }
        var reset = await RequestReset();
        using var accepted = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/reset-password", reset);
        await Expect(accepted, 204, "single-use reset success");
        using var reused = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/reset-password", reset);
        await Expect(reused, 400, "used reset rejected");
        _ = await check.Login(user.Username, reset.NewPassword);
        var expiring = await RequestReset();
        // Test profile uses a five-second reset lifetime; development keeps the required 15 minutes.
        await Task.Delay(TimeSpan.FromSeconds(6));
        using var expired = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/reset-password", expiring);
        await Expect(expired, 400, "expired reset rejected");
    }

    private async Task LastAdminRace()
    {
        var other = await CreateUser("admin", ["Admin"]);
        var results = await Task.WhenAll(
            check.Call(IdentityUrl, HttpMethod.Patch, $"/api/v1/users/{adminId}", new UpdateStaffRequest(false, ["Cashier"]), admin),
            check.Call(IdentityUrl, HttpMethod.Patch, $"/api/v1/users/{other.Id}", new UpdateStaffRequest(false, ["Cashier"]), admin));
        try
        {
            Require(results.Count(response => response.StatusCode == HttpStatusCode.OK) == 1 && results.Count(response => response.StatusCode == HttpStatusCode.Conflict) == 1,
                "Concurrent removals did not preserve exactly one active Admin.");
            await using var database = await check.OpenDatabase(check.Identity, "CZoneIdentityTestDb");
            await using var count = database.CreateCommand();
            count.CommandText = "SELECT COUNT(*) FROM [identity].[AspNetUsers] u JOIN [identity].[AspNetUserRoles] ur ON ur.[UserId]=u.[Id] JOIN [identity].[AspNetRoles] r ON r.[Id]=ur.[RoleId] WHERE u.[IsActive]=1 AND r.[NormalizedName]='ADMIN'";
            Require(Convert.ToInt32(await count.ExecuteScalarAsync()) == 1, "Database does not contain exactly one active Admin after the race.");
        }
        finally
        {
            foreach (var result in results) result.Dispose();
            using var restored = await check.Call(IdentityUrl, HttpMethod.Patch, $"/api/v1/users/{adminId}", new UpdateStaffRequest(true, ["Admin"]), admin);
            await Expect(restored, 200, "restore test seed Admin");
        }
    }

    private async Task CleanupFixtures()
    {
        await using (var connection = await check.OpenDatabase(check.Identity, "CZoneIdentityTestDb"))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                DELETE FROM [identity].[AspNetUsers] WHERE [NormalizedUserName] LIKE 'CHECK-%';
                UPDATE [identity].[AspNetUsers] SET [IsActive]=1 WHERE [NormalizedUserName]='ADMIN';
                INSERT INTO [identity].[AspNetUserRoles] ([UserId],[RoleId])
                SELECT u.[Id],r.[Id] FROM [identity].[AspNetUsers] u CROSS JOIN [identity].[AspNetRoles] r
                WHERE u.[NormalizedUserName]='ADMIN' AND r.[NormalizedName]='ADMIN'
                AND NOT EXISTS (SELECT 1 FROM [identity].[AspNetUserRoles] ur WHERE ur.[UserId]=u.[Id] AND ur.[RoleId]=r.[Id]);
                """;
            await command.ExecuteNonQueryAsync();
        }
        await using (var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb"))
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                DELETE a FROM [inventory].[StockAdjustments] a JOIN [inventory].[Products] p ON p.[Id]=a.[ProductId] WHERE p.[NormalizedSku] LIKE 'CHECK-%';
                DELETE FROM [inventory].[Products] WHERE [NormalizedSku] LIKE 'CHECK-%';
                DELETE FROM [inventory].[Brands] WHERE [NormalizedName] LIKE 'CHECK-%';
                DELETE FROM [inventory].[Categories] WHERE [NormalizedName] LIKE 'CHECK-%';
                """;
            await command.ExecuteNonQueryAsync();
        }
    }

    private async Task Throttling()
    {
        for (var attempt = 0; attempt < 65; attempt++)
        {
            using var response = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest("check-missing-" + suffix, fixturePassword));
            if (response.StatusCode == HttpStatusCode.TooManyRequests) { Pass("per-IP login throttling returns 429"); return; }
            await Expect(response, 401, "generic invalid login before throttle");
        }
        throw new CheckFailure("Login throttling did not trigger.");
    }
    public void Dispose() => check.Dispose();
}
