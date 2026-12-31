using System.Globalization;
using System.Text.Json;
using CZone.Web.Models;

namespace CZone.Web.Services;

// Reads the local monitoring tools for the Admin page. Every source is optional: the page must still work when Docker is off.
public sealed class MonitoringClient(HttpClient http, ServiceStatusClient services, IConfiguration configuration, ILogger<MonitoringClient> logger)
{
    // These match infra/observability/grafana/provisioning/alerting/rules.json, which sends the actual emails.
    private const double StaleAfterSeconds = 20, MaxErrorFraction = 0.05, MaxSlowSeconds = 2, MinimumRequests = 20;
    private const string AlertSender = "monitoring@czone.example.invalid";
    private static readonly string[] Apps = ["CZone.Web", "CZone.Identity.Api", "CZone.Inventory.Api", "CZone.Orders.Api"];

    // Test and development apps share the same tools, so every query is limited to one profile.
    private readonly string profile = Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE") == "true" ? "test" : "development";

    public async Task<SystemHealthViewModel> GetAsync(CancellationToken cancellationToken)
    {
        var filter = $"czone_profile=\"{profile}\"";
        var perMinute = $"sum by(service_name,le) (rate(czone_http_duration_bucket{{{filter}}}[1m]))";
        var status = services.GetAsync(cancellationToken);
        var age = MetricAsync($"time() - max by(service_name) (czone_operations_heartbeat{{{filter}}})", cancellationToken);
        var rate = MetricAsync($"sum by(service_name) (rate(czone_http_duration_count{{{filter}}}[1m]))", cancellationToken);
        var count = MetricAsync($"sum by(service_name) (increase(czone_http_duration_count{{{filter}}}[1m]))", cancellationToken);
        var errors = MetricAsync($"sum by(service_name) (rate(czone_http_duration_count{{{filter},status_group=\"5xx\"}}[1m]))", cancellationToken);
        var typical = MetricAsync($"histogram_quantile(0.50, {perMinute})", cancellationToken);
        var slow = MetricAsync($"histogram_quantile(0.95, {perMinute})", cancellationToken);
        var unfinished = MetricAsync($"max by(service_name) (czone_checkout_unresolved{{{filter},service_name=\"CZone.Orders.Api\"}})", cancellationToken);
        var traces = TracesAsync(cancellationToken);
        var emails = AlertEmailsAsync(cancellationToken);
        await Task.WhenAll(status, age, rate, count, errors, typical, slow, unfinished, traces, emails);

        var metricsAvailable = age.Result is not null;
        var rows = Apps.Select(app =>
        {
            var api = status.Result.FirstOrDefault(item => app == $"CZone.{item.Name}.Api");
            var requests = Value(rate.Result, app);
            return new ServiceHealth(api is null ? "Website" : api.Name + " API",
                // This page is being served by the website, so the website is running.
                api?.Live ?? true, api?.Ready, metricsAvailable ? Value(age.Result, app) < StaleAfterSeconds : null,
                requests, Value(typical.Result, app), Value(slow.Result, app),
                requests > 0 ? (Value(errors.Result, app) ?? 0) / requests : null, Value(count.Result, app));
        }).ToArray();
        // The worker publishes -1 when it could not read its own backlog.
        var waiting = Value(unfinished.Result, "CZone.Orders.Api");
        return new SystemHealthViewModel(DateTimeOffset.UtcNow, rows, metricsAvailable, waiting >= 0 ? waiting : null,
            Alerts(rows, metricsAvailable), emails.Result, traces.Result, Address("GrafanaUrl"), Address("JaegerUrl"), Address("MailUrl"));
    }

    public static IReadOnlyList<AlertCheck> Alerts(IReadOnlyList<ServiceHealth> services, bool metricsAvailable)
    {
        AlertCheck Check(string name, string rule, bool known, Func<ServiceHealth, bool> breached)
        {
            var affected = services.Where(breached).Select(service => service.Name).ToArray();
            return new(name, rule, affected.Length > 0 ? AlertState.Breached : known ? AlertState.Ok : AlertState.Unknown,
                affected.Length > 0 ? string.Join(", ", affected) : known ? "No services affected" : "No data from the monitoring tools");
        }
        var reporting = services.Any(service => service.Reporting == true); // Without data, "OK" would be a guess.
        bool Busy(ServiceHealth service) => service.RecentRequests >= MinimumRequests;
        return
        [
            Check("Service not reporting", "No fresh signal for 20 seconds", metricsAvailable, service => service.Reporting == false),
            Check("Database not ready", "An API cannot use its database", true, service => service.Ready == false),
            Check("Too many errors", "Over 5% server errors, with 20 or more requests a minute", reporting, service => Busy(service) && service.ErrorFraction > MaxErrorFraction),
            Check("Slow responses", "Slowest 5% take over 2 seconds, with 20 or more requests a minute", reporting, service => Busy(service) && service.SlowSeconds > MaxSlowSeconds)
        ];
    }

    private static double? Value(IReadOnlyDictionary<string, double>? values, string app)
        => values is not null && values.TryGetValue(app, out var value) ? value : null;

    private async Task<IReadOnlyDictionary<string, double>?> MetricAsync(string query, CancellationToken cancellationToken)
        => await ReadAsync<IReadOnlyDictionary<string, double>>("Prometheus", $"{Address("PrometheusUrl")}/api/v1/query?query={Uri.EscapeDataString(query)}", root =>
        {
            var values = new Dictionary<string, double>();
            foreach (var row in root.GetProperty("data").GetProperty("result").EnumerateArray())
            {
                var value = double.Parse(row.GetProperty("value")[1].GetString()!, CultureInfo.InvariantCulture);
                // Prometheus returns NaN for percentiles when there was no traffic.
                if (double.IsFinite(value) && row.GetProperty("metric").TryGetProperty("service_name", out var name)) values[name.GetString()!] = value;
            }
            return values;
        }, cancellationToken);

    private async Task<IReadOnlyList<AlertEmail>?> AlertEmailsAsync(CancellationToken cancellationToken)
        // The sender filter matters: the same inbox holds private password-reset links.
        => await ReadAsync<IReadOnlyList<AlertEmail>>("Mailpit", $"{Address("MailUrl")}/api/v1/search?limit=5&query={Uri.EscapeDataString("from:" + AlertSender)}", root =>
            root.GetProperty("messages").EnumerateArray()
                .Where(message => message.GetProperty("From").GetProperty("Address").GetString() == AlertSender)
                .Select(message => new AlertEmail(message.GetProperty("Subject").GetString() ?? "Alert", message.GetProperty("Created").GetDateTimeOffset())).ToArray(), cancellationToken);

    private async Task<IReadOnlyList<CheckoutTrace>?> TracesAsync(CancellationToken cancellationToken)
    {
        static string Time(DateTimeOffset value) => Uri.EscapeDataString(value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        var now = DateTimeOffset.UtcNow;
        // Checkout is the request that crosses every service; its Orders step has this fixed name.
        var query = $"query.service_name=CZone.Orders.Api&query.operation_name={Uri.EscapeDataString("POST api/v1/orders")}" +
            $"&query.start_time_min={Time(now.AddHours(-24))}&query.start_time_max={Time(now)}&query.search_depth=20";
        return await ReadAsync("Jaeger", $"{Address("JaegerUrl")}/api/v3/traces?{query}", root => ReadTraces(root, profile), cancellationToken, emptyOnNotFound: []);
    }

    public static IReadOnlyList<CheckoutTrace> ReadTraces(JsonElement root, string profile)
    {
        if (root.TryGetProperty("result", out var result)) root = result;
        if (!root.TryGetProperty("resourceSpans", out var resources)) return [];
        var spans = new List<(string Trace, string Service, long Start, long End, bool Failed)>();
        foreach (var resource in resources.EnumerateArray())
        {
            var tags = resource.GetProperty("resource").GetProperty("attributes").EnumerateArray()
                .Where(tag => tag.GetProperty("value").TryGetProperty("stringValue", out _))
                .ToDictionary(tag => tag.GetProperty("key").GetString()!, tag => tag.GetProperty("value").GetProperty("stringValue").GetString()!);
            if (tags.GetValueOrDefault("czone.profile") != profile || !tags.TryGetValue("service.name", out var service)) continue;
            foreach (var span in resource.GetProperty("scopeSpans").EnumerateArray().SelectMany(scope => scope.GetProperty("spans").EnumerateArray()))
                spans.Add((span.GetProperty("traceId").GetString()!, service, Nanoseconds(span, "startTimeUnixNano"), Nanoseconds(span, "endTimeUnixNano"),
                    // OpenTelemetry status code 2 means error.
                    span.TryGetProperty("status", out var state) && state.TryGetProperty("code", out var code) && code.ToString() is "2" or "STATUS_CODE_ERROR"));
        }
        return spans.GroupBy(span => span.Trace).Select(trace =>
        {
            var start = trace.Min(span => span.Start);
            return new CheckoutTrace(trace.Key, DateTimeOffset.UnixEpoch.AddTicks(start / 100), (trace.Max(span => span.End) - start) / 1_000_000d,
                trace.OrderBy(span => span.Start).Select(span => span.Service.Replace("CZone.", "").Replace(".Api", "")).Distinct().ToArray(),
                trace.Count(), trace.Any(span => span.Failed));
        }).OrderByDescending(trace => trace.StartedAt).Take(8).ToArray();

        static long Nanoseconds(JsonElement span, string name) => long.Parse(span.GetProperty(name).ToString(), CultureInfo.InvariantCulture);
    }

    private async Task<T?> ReadAsync<T>(string tool, string url, Func<JsonElement, T> read, CancellationToken cancellationToken, T? emptyOnNotFound = null) where T : class
    {
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            // Jaeger answers 404 when a search has no matches.
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound && emptyOnNotFound is not null) return emptyOnNotFound;
            response.EnsureSuccessStatusCode();
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return read(json.RootElement);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        // Expected whenever Docker is off, so this is not a warning.
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            logger.LogDebug("{Tool} did not answer.", tool);
            return null;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            logger.LogWarning("{Tool} returned an unexpected response ({Reason}).", tool, exception.GetType().Name);
            return null;
        }
    }

    private string Address(string name)
        => Uri.TryCreate(configuration["Monitoring:" + name], UriKind.Absolute, out var address) && address.Scheme is "http" or "https"
            ? address!.AbsoluteUri.TrimEnd('/')
            : throw new InvalidOperationException($"Monitoring:{name} must be an absolute HTTP(S) address.");
}
