using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CZone.Contracts;
using CZone.KeyRecovery;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

// Disposable restore hosts only; never modifies user-secrets or installs certificates.
[SupportedOSPlatform("windows")]
public static class RecoveryRuntimeChecks
{
    public static async Task RunAsync(CheckSupport check, string proof, Dictionary<string, IConfiguration> snapshots,
        Dictionary<string, string> databases, Guid orderId, Guid productId, string imageKey)
    {
        const string web = "https://localhost:7120", identity = "https://localhost:7121", inventory = "https://localhost:7122", orders = "https://localhost:7123";
        Require(!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(item => item.Port is >= 7120 and <= 7123), "Recovery ports are occupied; refusing to replace another app set.");
        foreach (var (service, connection) in databases)
        {
            var sql = new SqlConnectionStringBuilder(connection);
            Require(Regex.IsMatch(sql.InitialCatalog, "\\ACZone" + Regex.Escape(service) + "RecoveryTest_[0-9a-f]{32}\\z") &&
                sql.DataSource == "tcp:127.0.0.1,1433" && sql.HostNameInCertificate == "localhost" && !sql.TrustServerCertificate,
                "Runtime recovery requires generated restore databases with strict loopback TLS.");
        }
        var folder = Directory.CreateDirectory(Path.Combine(proof, "runtime")).FullName;
        var data = Directory.CreateDirectory(Path.Combine(folder, "data")).FullName;
        var password = Encoding.UTF8.GetBytes(Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        var settings = snapshots.ToDictionary(item => item.Key, item => JsonSerializer.SerializeToUtf8Bytes(item.Value.AsEnumerable().Where(entry => entry.Value is not null).ToDictionary(entry => entry.Key, entry => entry.Value)));
        try
        {
            var pfxPassword = ProtectedData.Unprotect(await File.ReadAllBytesAsync(Path.Combine(proof, "signer-password.dpapi")), "CZone.RecoveryPfx.v1"u8.ToArray(), DataProtectionScope.CurrentUser);
            try
            {
                using var signer = X509CertificateLoader.LoadPkcs12FromFile(Path.Combine(proof, "signer.pfx"), Encoding.UTF8.GetString(pfxPassword), X509KeyStorageFlags.EphemeralKeySet | X509KeyStorageFlags.Exportable);
                using var extras = RecoveryExtras.Read(snapshots["Orders.Api"]["LocalProfile:DataRoot"]!, settings);
                PortableKeys.Export("tests", snapshots["Orders.Api"]["Encryption:KeyFile"]!, signer, await File.ReadAllBytesAsync(Path.Combine(proof, "validation.cer")), password, Path.Combine(folder, "runtime.czonekeys"), extras);
            }
            finally { CryptographicOperations.ZeroMemory(pfxPassword); }
            PortableKeys.RestoreToNewDirectory(Path.Combine(folder, "runtime.czonekeys"), password, Path.Combine(folder, "staged"));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
            foreach (var bytes in settings.Values) CryptographicOperations.ZeroMemory(bytes);
        }
        var stage = Path.Combine(folder, "staged");
        Pass("existing TestDb material exported to V2 and reprotected into a new private stage");
        foreach (var service in new[] { "Identity", "Web" })
        {
            var target = Directory.CreateDirectory(Path.Combine(data, service, "protection-keys"));
            foreach (var file in Directory.GetFiles(Path.Combine(stage, service + "-protection-keys"), "*.xml")) File.Copy(file, Path.Combine(target.FullName, Path.GetFileName(file)));
        }
        Directory.CreateDirectory(Path.Combine(data, "Orders", "keys"));
        Directory.CreateDirectory(Path.Combine(data, "jwt"));
        Directory.CreateDirectory(Path.Combine(data, "Inventory", "images"));
        File.Copy(Path.Combine(stage, "phone-keys.json"), Path.Combine(data, "Orders", "keys", "phone-keys.json"));
        File.Copy(Path.Combine(stage, "validation.cer"), Path.Combine(data, "jwt", "validation.cer"));
        File.Copy(Path.Combine(proof, imageKey), Path.Combine(data, "Inventory", "images", imageKey));
        var owned = new Dictionary<string, (Process Process, Task Logs)>();
        var launches = 0;
        async Task CopyLog(StreamReader reader, string path)
        {
            await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            await reader.BaseStream.CopyToAsync(file);
        }
        void Start(string service, int port)
        {
            var project = Path.GetFullPath(Path.Combine("src", "CZone." + service));
            var start = new ProcessStartInfo("dotnet") { WorkingDirectory = project, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add(Path.Combine(project, "bin", "Debug", "net10.0", "CZone." + service + ".dll"));
            start.ArgumentList.Add("--urls"); start.ArgumentList.Add("https://localhost:" + port);
            var clear = RecoveryExtras.ReadStagedSettings(stage, service);
            try
            {
                using var stream = new MemoryStream(clear);
                var configuration = new ConfigurationBuilder().AddJsonStream(stream).Build();
                foreach (var entry in configuration.AsEnumerable().Where(entry => entry.Value is not null)) start.Environment[entry.Key.Replace(":", "__", StringComparison.Ordinal)] = entry.Value;
            }
            finally { CryptographicOperations.ZeroMemory(clear); }
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["DOTNET_ENVIRONMENT"] = "Development";
            // Restores have generated database names/isolated storage, so they cannot use the dedicated TestDb profile.
            start.Environment["CZONE_TEST_PROFILE"] = "false";
            start.Environment["LocalProfile__DataRoot"] = data;
            start.Environment["Services__Identity"] = identity; start.Environment["Services__Inventory"] = inventory; start.Environment["Services__Orders"] = orders;
            start.Environment["Web__BaseUrl"] = web;
            start.Environment["Jwt__ValidationCertificatePath"] = Path.Combine(data, "jwt", "validation.cer");
            start.Environment["Encryption__KeyFile"] = Path.Combine(data, "Orders", "keys", "phone-keys.json");
            start.Environment["Mail__Transport"] = "Pickup";
            start.Environment["Telemetry__OtlpEndpoint"] = "";
            if (service != "Web") start.Environment["ConnectionStrings__Database"] = databases[service.Replace(".Api", "", StringComparison.Ordinal)];
            var process = Process.Start(start) ?? throw new CheckFailure("Could not start owned restore app.");
            var logName = service + "-" + ++launches;
            owned.Add(service, (process, Task.WhenAll(CopyLog(process.StandardOutput, Path.Combine(folder, logName + ".log")), CopyLog(process.StandardError, Path.Combine(folder, logName + ".error.log")))));
            File.WriteAllText(Path.Combine(folder, "apps.json"), JsonSerializer.Serialize(owned.Select(item => new { Service = item.Key, Pid = item.Value.Process.Id, StartedUtcTicks = item.Value.Process.StartTime.ToUniversalTime().Ticks })));
        }
        async Task Stop(string service)
        {
            var item = owned[service];
            if (!item.Process.HasExited) item.Process.Kill(entireProcessTree: true);
            await item.Process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
            await item.Logs;
            item.Process.Dispose(); owned.Remove(service);
        }
        async Task Ready(string service, string url)
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(45);
            while (DateTimeOffset.UtcNow < deadline && !owned[service].Process.HasExited)
            {
                try
                {
                    using var response = await check.Http.GetAsync(url + "/health/ready");
                    if (response.IsSuccessStatusCode) return;
                }
                catch (HttpRequestException) { }
                await Task.Delay(250);
            }
            throw new CheckFailure("Restored " + service + " readiness failed; inspect private runtime logs.");
        }
        try
        {
            Start("Identity.Api", 7121); Start("Inventory.Api", 7122); Start("Orders.Api", 7123); Start("Web", 7120);
            await Ready("Identity.Api", identity); await Ready("Inventory.Api", inventory); await Ready("Orders.Api", orders); await Ready("Web", web);
            Pass("all four restored apps ready on isolated ports 7120-7123");
            async Task<string> Login(string name, string secret)
            {
                using var response = await check.Call(identity, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest(name, secret));
                await Expect(response, 200, "restored login");
                return (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
            }
            var admin = await Login("admin", snapshots["Identity.Api"]["Seed:AdminPassword"]!);
            var cashier = await Login("cashier", snapshots["Identity.Api"]["Seed:CashierPassword"]!);
            string? restoredNumber = null;
            using (var response = await check.Call(orders, HttpMethod.Get, $"/api/v1/orders/{orderId}", token: cashier))
            {
                await Expect(response, 200, "restored order detail");
                var detail = (await response.Content.ReadFromJsonAsync<OrderDetailDto>())!;
                restoredNumber = detail.Order.OrderNumber;
                Require(detail.CustomerPhone == "+923001234567" && detail.Order.State == "Confirmed" && detail.Order.PaidAmount == 1 && detail.Order.GrandTotal == 10, "Restored HTTP order/encrypted phone differs.");
            }
            using (var response = await check.Call(inventory, HttpMethod.Get, $"/api/v1/products/{productId}/image", token: admin))
            {
                await Expect(response, 200, "restored image HTTP");
                var servedImage = await response.Content.ReadAsByteArrayAsync();
                var savedImage = await File.ReadAllBytesAsync(Path.Combine(proof, imageKey));
                Require(servedImage.AsSpan().SequenceEqual(savedImage), "Restored HTTP image differs.");
            }
            using var browser = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false }) { BaseAddress = new Uri(web), Timeout = TimeSpan.FromSeconds(20) };
            async Task SignIn()
            {
                var html = await browser.GetStringAsync("/Account/SignIn");
                var antiforgery = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
                Require(antiforgery.Length > 20, "Restored MVC antiforgery missing.");
                using var response = await browser.PostAsync("/Account/SignIn", new FormUrlEncodedContent(new Dictionary<string, string> { ["Username"] = "cashier", ["Password"] = snapshots["Identity.Api"]["Seed:CashierPassword"]!, ["__RequestVerificationToken"] = antiforgery }));
                await Expect(response, 302, "restored MVC sign-in");
                using var detail = await browser.GetAsync("/Orders/Details?id=" + orderId);
                await Expect(detail, 200, "restored MVC order page");
                Require(!string.IsNullOrEmpty(restoredNumber) && (await detail.Content.ReadAsStringAsync()).Contains(restoredNumber, StringComparison.Ordinal), "Restored MVC page did not render the existing order.");
            }
            await SignIn();
            var name = "recovery-" + Guid.NewGuid().ToString("N")[..12];
            var oldPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "Aa1!";
            using var created = await check.Call(identity, HttpMethod.Post, "/api/v1/users", new CreateStaffRequest(name, name + "@czone.example.invalid", oldPassword, ["Cashier"]), admin);
            await Expect(created, 201, "restored disposable reset account");
            var user = (await created.Content.ReadFromJsonAsync<StaffProfile>())!;
            using (var response = await check.Call(identity, HttpMethod.Post, "/api/v1/auth/forgot-password", new ForgotPasswordRequest(user.Email))) await Expect(response, 202, "restored reset acknowledgement");
            var message = await File.ReadAllTextAsync(Directory.GetFiles(Path.Combine(data, "mail-sink"), "*.eml").Single());
            message = message.Replace("=\r\n", "", StringComparison.Ordinal);
            if (message.Contains("Content-Transfer-Encoding: base64", StringComparison.OrdinalIgnoreCase)) message = Encoding.UTF8.GetString(Convert.FromBase64String(message[(message.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4)..]));
            else message = Regex.Replace(message, "=([0-9A-Fa-f]{2})", match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());
            var match = Regex.Match(message, @"https://localhost:7120/Account/ResetPassword\?[^\s]+");
            Require(match.Success, "Restored reset link missing from private pickup mail.");
            var query = QueryHelpers.ParseQuery(new Uri(match.Value).Query);
            Require(Guid.TryParse(query["userId"].ToString(), out var resetUser) && resetUser == user.Id, "Pickup link does not match the disposable account.");
            await Stop("Web"); await Stop("Identity.Api");
            Start("Identity.Api", 7121); Start("Web", 7120);
            await Ready("Identity.Api", identity); await Ready("Web", web);
            using (var response = await browser.GetAsync("/Orders/Details?id=" + orderId))
            {
                await Expect(response, 302, "MVC session requires fresh sign-in after restart");
                var redirect = response.Headers.Location is { } location ? new Uri(new Uri(web), location) : null;
                Require(redirect?.GetLeftPart(UriPartial.Authority) == web && redirect.AbsolutePath == "/Account/SignIn", "MVC restart redirected somewhere unexpected.");
            }
            await SignIn();
            var reset = new ResetPasswordRequest(user.Id, query["token"].ToString(), oldPassword + "Z9!");
            using (var response = await check.Call(identity, HttpMethod.Post, "/api/v1/auth/reset-password", reset)) await Expect(response, 204, "reset token survives recovered Identity restart");
            using (var response = await check.Call(identity, HttpMethod.Post, "/api/v1/auth/reset-password", reset)) await Expect(response, 400, "recovered reset token cannot be reused");
            _ = await Login(name, reset.NewPassword);
            using (var response = await check.Call(identity, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest(name, oldPassword))) await Expect(response, 401, "old restored password rejected after reset");
            using (var response = await check.Call(orders, HttpMethod.Post, "/api/v1/orders", new CheckoutRequest("Recovery runtime fixture", "+923001234567", [new CartLine(productId, 1)], 0, 1, 10), cashier, key: Guid.NewGuid()))
            {
                Require((int)response.StatusCode is 201 or 202, "Restored checkout was not accepted.");
                var status = (await response.Content.ReadFromJsonAsync<OrderStatusDto>())!;
                var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
                while (status.State is "Pending" or "Confirming" && DateTimeOffset.UtcNow < deadline)
                {
                    await Task.Delay(250);
                    using var poll = await check.Call(orders, HttpMethod.Get, $"/api/v1/orders/{status.Id}/status", token: cashier);
                    await Expect(poll, 200, "restored checkout status"); status = (await poll.Content.ReadFromJsonAsync<OrderStatusDto>())!;
                }
                Require(status.State == "Confirmed" && status.PaidAmount == 1, "Restored checkout did not confirm; final state: " + status.State + ".");
                await using var database = new SqlConnection(databases["Inventory"]);
                await database.OpenAsync();
                await using var command = database.CreateCommand();
                command.CommandText = "SELECT [OnHand],[Reserved] FROM [inventory].[Products] WHERE [Id]=@id";
                command.Parameters.AddWithValue("@id", productId);
                await using var reader = await command.ExecuteReaderAsync();
                Require(await reader.ReadAsync() && reader.GetInt32(0) == 1 && reader.GetInt32(1) == 0, "Restored checkout did not commit the expected stock effect.");
            }
            await File.WriteAllTextAsync(Path.Combine(folder, "result.json"), JsonSerializer.Serialize(new { VerifiedAtUtc = DateTimeOffset.UtcNow, Passed = true, Scope = "same Windows user/SQL instance; original signer remains in certificate store; V2 staged settings/phone/protection rings", Ports = new[] { 7120, 7121, 7122, 7123 }, ResetTokenSurvivedRestart = true, OldMvcSessionRejected = true, FreshMvcSignIn = true, RestoredOrderAndImage = true, RestoredCheckout = true }));
            Pass("restored four-app runtime: V2 settings/keys, order/phone/image, MVC fresh sign-in, restart-safe single-use reset and new checkout");
        }
        finally
        {
            foreach (var service in owned.Keys.Reverse().ToArray()) await Stop(service);
            File.Delete(Path.Combine(folder, "apps.json"));
        }
    }
}
