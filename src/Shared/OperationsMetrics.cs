using System.Diagnostics.Metrics;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CZone.Hosting;

// Observable callbacks never query SQL. The bounded, asynchronous health publisher owns that work.
public sealed class OperationsMetrics : IHealthCheckPublisher, IDisposable
{
    private readonly Meter meter = new("CZone.Operations");
    private int ready = -1; // Unknown until the first real probe; never report a guessed success.

    public OperationsMetrics()
    {
        meter.CreateObservableGauge("czone.operations.heartbeat", () => DateTimeOffset.UtcNow.ToUnixTimeSeconds(), "s",
            "Last collection time; freshness proves a live telemetry path, not every HTTP route.");
        meter.CreateObservableGauge("czone.operations.ready", () => Volatile.Read(ref ready),
            description: "Own critical readiness: 1 healthy, 0 unhealthy, -1 not probed yet.");
        meter.CreateObservableGauge("czone.process.working_set", () => Environment.WorkingSet, "By");
    }

    public Task PublishAsync(HealthReport report, CancellationToken cancellationToken)
    {
        Volatile.Write(ref ready, report.Status == HealthStatus.Healthy ? 1 : 0);
        return Task.CompletedTask;
    }

    public void Dispose() => meter.Dispose();
}
