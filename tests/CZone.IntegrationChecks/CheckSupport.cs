using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CZone.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CZone.IntegrationChecks;

public sealed class CheckFailure(string message) : Exception(message);

public sealed class CheckSupport : IDisposable
{
    public readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20) };
    public readonly IConfiguration Identity = new ConfigurationBuilder().AddUserSecrets("CZone.Identity.Api-tests").Build();
    public readonly IConfiguration Inventory = new ConfigurationBuilder().AddUserSecrets("CZone.Inventory.Api-tests").Build();
    public readonly IConfiguration Orders = new ConfigurationBuilder().AddUserSecrets("CZone.Orders.Api-tests").Build();
    public const string IdentityUrl = "https://localhost:7111";
    public const string InventoryUrl = "https://localhost:7112";
    public const string WebUrl = "https://localhost:7110";

    public static void Require(bool condition, string label)
    {
        if (!condition) throw new CheckFailure(label);
    }
    public static void Pass(string label) => Console.WriteLine("PASS " + label);
    public static async Task Expect(HttpResponseMessage response, int status, string label)
    {
        if ((int)response.StatusCode == status) return;
        string? code = null;
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (json.RootElement.TryGetProperty("code", out var property)) code = property.GetString();
        }
        catch (JsonException) { }
        throw new CheckFailure($"{label}: expected {status}, got {(int)response.StatusCode}" + (code is null ? "." : $" ({code})."));
    }
    public async Task<HttpResponseMessage> Call(string baseUrl, HttpMethod method, string path, object? body = null,
        string? token = null, string? version = null, Guid? key = null)
    {
        using var request = new HttpRequestMessage(method, baseUrl + path);
        if (body is HttpContent content) request.Content = content;
        else if (body is not null) request.Content = JsonContent.Create(body);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (version is not null) request.Headers.TryAddWithoutValidation("If-Match", '"' + version + '"');
        if (key.HasValue) request.Headers.Add("Idempotency-Key", key.Value.ToString());
        return await Http.SendAsync(request);
    }
    public async Task<AccessTokenResponse> Login(string username, string password)
    {
        using var response = await Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/login", new LoginRequest(username, password));
        await Expect(response, 200, "valid login");
        return (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!;
    }
    public async Task<SqlConnection> OpenDatabase(IConfiguration configuration, string expectedDatabase)
    {
        var settings = new SqlConnectionStringBuilder(configuration.GetConnectionString("Database"));
        Require(settings.InitialCatalog == expectedDatabase && expectedDatabase.EndsWith("TestDb", StringComparison.Ordinal), "Refusing non-test SQL target.");
        Require(settings.DataSource == "tcp:127.0.0.1,1433" && settings.HostNameInCertificate == "localhost" && !settings.TrustServerCertificate,
            "Test SQL must use the verified loopback/TLS settings.");
        var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }
    public void Dispose() => Http.Dispose();
}
