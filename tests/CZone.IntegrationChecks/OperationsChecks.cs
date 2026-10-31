using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using CZone.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

// No secrets, business databases, fixed ports, containers or third-party test framework required.
public static class OperationsChecks
{
    public static async Task RunAsync()
    {
        var spans = new SpanCapture();
        var metrics = new MetricCapture();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], EnvironmentName = "Development" });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.AddCZoneHosting();
        builder.Logging.ClearProviders();
        builder.Services.AddOpenTelemetry()
            .WithTracing(tracing => tracing.AddSource("CZone.OperationsChecks").AddProcessor(new SimpleActivityExportProcessor(spans)))
            .WithMetrics(meter => meter.AddReader(new PeriodicExportingMetricReader(metrics, 60_000)));
        await using var app = builder.Build();
        app.UseExceptionHandler("/error");
        app.UseCZoneHosting();
        app.MapGet("/ok", () => "ok");
        app.MapGet("/conflict", () => Microsoft.AspNetCore.Http.Results.Conflict());
        app.MapGet("/crash", () => { throw new InvalidOperationException("synthetic failure"); });
        app.MapGet("/error", () => Microsoft.AspNetCore.Http.Results.Problem(statusCode: 500));
        await app.StartAsync().WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using (var response = await http.GetAsync(address + "/ok?token=do-not-export-this"))
                Require(response.StatusCode == HttpStatusCode.OK, "Operations test host did not serve a real request.");
            using (var response = await http.GetAsync(address + "/conflict"))
                Require((int)response.StatusCode == 409, "Synthetic stock-style conflict failed.");
            using (var response = await http.GetAsync(address + "/crash"))
                Require((int)response.StatusCode == 500, "Unhandled failure was not observed as 500.");
            using (var response = await http.GetAsync(address + "/health/live"))
                Require(response.StatusCode == HttpStatusCode.OK, "Liveness failed.");

            using var source = new ActivitySource("CZone.OperationsChecks");
            using (var activity = source.StartActivity("privacy-fixture"))
            {
                Require(activity is not null, "Tracing did not start an instrumented activity.");
                activity!.SetTag("db.query.text", "secret-sql");
                activity.SetTag("db.statement", "secret-statement");
                activity.SetTag("db.query.parameter.phone", "secret-phone");
                activity.SetTag("url.full", "https://localhost/api/v1/products?token=secret-query");
                activity.SetTag("url.query", "token=secret-query");
            }
            Require(app.Services.GetRequiredService<TracerProvider>().ForceFlush(5000), "Trace collection timed out.");
            var fixture = spans.Spans.Single(span => span.DisplayName == "privacy-fixture");
            Require(fixture.GetTagItem("db.query.text") is null && fixture.GetTagItem("db.statement") is null &&
                fixture.GetTagItem("db.query.parameter.phone") is null && fixture.GetTagItem("url.query") is null &&
                Equals(fixture.GetTagItem("url.full"), "https://localhost/api/v1/products"), "Trace privacy processor leaked a protected field.");
            Require(spans.Spans.Any(span => span.Kind == ActivityKind.Server), "Real ASP.NET server span was not exported.");
            Require(spans.Spans.All(span => span.TagObjects.All(tag => tag.Value?.ToString()?.Contains("do-not-export-this", StringComparison.Ordinal) != true)),
                "Incoming query was exported.");

            var readiness = app.Services.GetRequiredService<OperationsMetrics>();
            var provider = app.Services.GetRequiredService<MeterProvider>();
            var healthDeadline = DateTimeOffset.UtcNow.AddSeconds(6);
            while (DateTimeOffset.UtcNow < healthDeadline)
            {
                Require(provider.ForceFlush(5000), "Automatic host-readiness collection timed out.");
                if (metrics.Points.TryGetValue("czone.operations.ready|", out var current) && current == 1) break;
                await Task.Delay(100);
            }
            Require(metrics.Points["czone.operations.ready|"] == 1, "The real readiness publisher did not run for a host with no business database.");
            // Freeze the actual publisher first, so timer scheduling cannot overwrite controlled assertions.
            foreach (var service in app.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>())
                if (service.GetType().Name == "HealthCheckPublisherHostedService") await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
            await readiness.PublishAsync(new HealthReport(new Dictionary<string, HealthReportEntry>(), HealthStatus.Unhealthy, TimeSpan.Zero), default);
            BusinessMetrics.SetUnresolved(7);
            Require(provider.ForceFlush(5000), "Metric collection timed out.");
            Require(metrics.Points["czone.operations.ready|"] == 0 && metrics.Points["czone.checkout.unresolved|"] == 7,
                "Unhealthy readiness or persisted-backlog measurement was lost.");
            await readiness.PublishAsync(new HealthReport(new Dictionary<string, HealthReportEntry>(), HealthStatus.Healthy, TimeSpan.Zero), default);
            Require(provider.ForceFlush(5000), "Metric recovery collection timed out.");
            Require(metrics.Points["czone.operations.ready|"] == 1 && metrics.Points["czone.operations.heartbeat|"] > 0,
                "Readiness recovery or heartbeat was not collected.");
            Require(metrics.Points["czone.http.duration|2xx"] == 1 && metrics.Points["czone.http.duration|4xx"] == 1 &&
                metrics.Points["czone.http.duration|5xx"] == 1, "Request buckets counted probes or misclassified conflicts/failures.");
            Require(metrics.BoundedRequestLabels, "Request metric contains a route, URL, ID or unbounded label.");
            Pass("real HTTP traces; SQL/query redaction; request histogram/status groups; health-probe exclusion; readiness failure/recovery; heartbeat and backlog collection");
        }
        finally { await app.StopAsync().WaitAsync(TimeSpan.FromSeconds(10)); }
        Pass("instrumentation checks only: Docker dashboards, actual checkout trace and alert delivery are NOT covered by this command");
    }

    private sealed class SpanCapture : BaseExporter<Activity>
    {
        public readonly ConcurrentQueue<Activity> Spans = new();
        public override ExportResult Export(in Batch<Activity> batch)
        { foreach (var span in batch) Spans.Enqueue(span); return ExportResult.Success; }
    }

    private sealed class MetricCapture : BaseExporter<Metric>
    {
        public readonly Dictionary<string, double> Points = new();
        public bool BoundedRequestLabels = true;
        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            foreach (ref readonly var point in metric.GetMetricPoints())
            {
                var group = "";
                foreach (var tag in point.Tags)
                {
                    if (tag.Key == "status_group") group = tag.Value?.ToString() ?? "";
                    if (metric.Name == "czone.http.duration" && (tag.Key != "status_group" || group is not ("1xx" or "2xx" or "3xx" or "4xx" or "5xx")))
                        BoundedRequestLabels = false;
                }
                if (metric.Name == "czone.http.duration") Points[metric.Name + "|" + group] = point.GetHistogramCount();
                else if (metric.MetricType == MetricType.LongGauge) Points[metric.Name + "|"] = point.GetGaugeLastValueLong();
            }
            return ExportResult.Success;
        }
    }
}
