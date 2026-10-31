using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CZone.Contracts;

namespace CZone.Orders.Api.Services;

public sealed class RemoteFailure(int status, string code) : Exception("Downstream operation did not complete.")
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

public sealed class InventoryClient(IHttpClientFactory clients, IConfiguration configuration) : IDisposable
{
    private readonly SemaphoreSlim tokenLock = new(1);
    private string? token;
    private DateTimeOffset expires;
    private async Task<string> TokenAsync(CancellationToken cancellationToken)
    {
        await tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (token is not null && expires > DateTimeOffset.UtcNow.AddSeconds(30)) return token;
            using var client = clients.CreateClient("workflow");
            using var response = await client.PostAsJsonAsync((configuration["Services:Identity"] ?? "https://localhost:7101") + "/api/v1/auth/service-token",
                new ServiceTokenRequest(configuration["Identity:ClientId"] ?? "czone-orders", configuration["Identity:ClientSecret"]
                    ?? throw new InvalidOperationException("Missing Orders machine credential.")), cancellationToken);
            if (!response.IsSuccessStatusCode) throw new RemoteFailure((int)response.StatusCode, "IDENTITY_UNAVAILABLE");
            var issued = await response.Content.ReadFromJsonAsync<AccessTokenResponse>(cancellationToken)
                ?? throw new RemoteFailure(503, "IDENTITY_UNAVAILABLE");
            token = issued.AccessToken; expires = issued.ExpiresAtUtc;
            return token;
        }
        finally { tokenLock.Release(); }
    }
    public async Task<ReservationDto> CallAsync(Guid orderId, string operation, CartLine[]? items, CancellationToken cancellationToken)
    {
        var credential = await TokenAsync(cancellationToken);
        using var client = clients.CreateClient("workflow");
        var path = (configuration["Services:Inventory"] ?? "https://localhost:7102") + $"/api/v1/internal/reservations/{orderId}";
        if (operation is "commit" or "release") path += "/" + operation;
        using var request = new HttpRequestMessage(operation == "inspect" ? HttpMethod.Get : HttpMethod.Put, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        if (items is not null) request.Content = JsonContent.Create(new ReserveRequest(items));
        using var response = await client.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode) return await response.Content.ReadFromJsonAsync<ReservationDto>(cancellationToken)
            ?? throw new RemoteFailure(503, "INVENTORY_UNAVAILABLE");
        var code = "INVENTORY_UNAVAILABLE";
        try
        {
            using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var proposed = error.RootElement.TryGetProperty("code", out var property) ? property.GetString() : null;
            if (proposed is "INSUFFICIENT_STOCK" or "IDEMPOTENCY_CONFLICT" or "VALIDATION_FAILED" or "NOT_FOUND" or "RETRY_REQUIRED") code = proposed;
        }
        catch (JsonException) { }
        throw new RemoteFailure((int)response.StatusCode, code);
    }
    public void Dispose() => tokenLock.Dispose();
}
