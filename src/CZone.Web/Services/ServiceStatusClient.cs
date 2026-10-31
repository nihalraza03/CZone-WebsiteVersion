using CZone.Web.Models;

namespace CZone.Web.Services;

// Only operational health is available in milestone 1. No synthetic business totals.
public sealed class ServiceStatusClient(HttpClient http, IConfiguration configuration)
{
    public async Task<IReadOnlyList<ServiceStatus>> GetAsync(CancellationToken cancellationToken)
    {
        return await Task.WhenAll(new[] { "Identity", "Inventory", "Orders" }.Select(async name =>
        {
            var url = configuration[$"Services:{name}"]
                ?? throw new InvalidOperationException($"Missing Services:{name} configuration.");
            var results = await Task.WhenAll(ProbeAsync($"{url}/health/live", cancellationToken),
                ProbeAsync($"{url}/health/ready", cancellationToken));
            return new ServiceStatus(name, results[0], results[1]);
        }));
    }

    private async Task<bool> ProbeAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
    }
}
