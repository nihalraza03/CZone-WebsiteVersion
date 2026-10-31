using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace CZone.Web.Services;

public sealed record ApiResponse<T>(T? Value, int Status, string? Error = null, string? TraceId = null)
{
    public bool Success => Status is >= 200 and < 300;
}

public sealed class CZoneApiClient(HttpClient http, IConfiguration configuration, IHttpContextAccessor contexts)
{
    public async Task<ApiResponse<T>> SendAsync<T>(string service, HttpMethod method, string path, object? body = null,
        bool authenticated = true, string? version = null, Guid? key = null, CancellationToken cancellationToken = default)
    {
        var token = authenticated && contexts.HttpContext is not null ? await contexts.HttpContext.GetTokenAsync("access_token") : null;
        if (authenticated && token is null) return new ApiResponse<T>(default, 401, "Your session expired. Sign in again.");
        var url = configuration[$"Services:{service}"] ?? throw new InvalidOperationException($"Missing Services:{service} URL.");
        using var request = new HttpRequestMessage(method, url + path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (version is not null) request.Headers.TryAddWithoutValidation("If-Match", '"' + version + '"');
        if (key.HasValue) request.Headers.Add("Idempotency-Key", key.Value.ToString());
        if (body is HttpContent content) request.Content = content;
        else if (body is not null) request.Content = JsonContent.Create(body);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return new ApiResponse<T>(response.StatusCode == System.Net.HttpStatusCode.NoContent
                    ? default : await response.Content.ReadFromJsonAsync<T>(cancellationToken), (int)response.StatusCode);
            var trace = response.Headers.TryGetValues("X-Trace-Id", out var values) ? values.FirstOrDefault() : null;
            var title = response.StatusCode == System.Net.HttpStatusCode.TooManyRequests ? "Too many attempts. Please wait a minute and try again." : "The service could not complete this request.";
            T? resource = default;
            try
            {
                using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                if (error.RootElement.TryGetProperty("title", out var property)) title = property.GetString() ?? title;
                if (error.RootElement.TryGetProperty("order", out var order)) resource = order.Deserialize<T>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException) { }
            return new ApiResponse<T>(resource, (int)response.StatusCode, title, trace);
        }
        catch (HttpRequestException) { return new ApiResponse<T>(default, 503, "The service is unreachable. Keep your entered values and retry. If this was a stock change, retry with the same values to avoid a duplicate effect."); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { return new ApiResponse<T>(default, 503, "The service took too long to respond. Keep this page and retry the same request."); }
    }

    public async Task<ApiResponse<byte[]>> ImageAsync(Guid id, CancellationToken cancellationToken)
    {
        var token = contexts.HttpContext is not null ? await contexts.HttpContext.GetTokenAsync("access_token") : null;
        if (token is null) return new ApiResponse<byte[]>(null, 401);
        using var request = new HttpRequestMessage(HttpMethod.Get, configuration["Services:Inventory"] + $"/api/v1/products/{id}/image");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode) return new ApiResponse<byte[]>(null, (int)response.StatusCode);
            return new ApiResponse<byte[]>(await response.Content.ReadAsByteArrayAsync(cancellationToken), response.Content.Headers.ContentType?.MediaType == "image/png" ? 200 : 204);
        }
        catch (HttpRequestException) { return new ApiResponse<byte[]>(null, 503); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { return new ApiResponse<byte[]>(null, 503); }
    }

    public async Task<ApiResponse<byte[]>> DownloadAsync(string service,string path,CancellationToken cancellationToken)
    {
        var token=contexts.HttpContext is not null?await contexts.HttpContext.GetTokenAsync("access_token"):null;
        if(token is null) return new(null,401,"Sign in again.");
        using var request=new HttpRequestMessage(HttpMethod.Get,configuration[$"Services:{service}"]+path);
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        try {
            using var response=await http.SendAsync(request,cancellationToken);
            if(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType=="text/csv")
                return new(await response.Content.ReadAsByteArrayAsync(cancellationToken),200);
            var title="Export unavailable. Narrow filters to at most 5000 rows and try again.";
            try { using var error=JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken)); if(error.RootElement.TryGetProperty("title",out var value)) title=value.GetString()??title; } catch(JsonException) { }
            return new(null,response.IsSuccessStatusCode?502:(int)response.StatusCode,title);
        }
        catch(HttpRequestException) { return new(null,503,"The export service is unreachable. Keep these filters and retry."); }
        catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested) { return new(null,503,"The export timed out. Narrow the filters and retry."); }
    }
}
