using System.Diagnostics.Metrics;

namespace CZone.Hosting;

public static class BusinessMetrics
{
    private static readonly Meter Meter = new("CZone.Business");
    public static readonly Histogram<double> RequestDuration = Meter.CreateHistogram<double>("czone.http.duration", "s",
        "Completed non-health requests, including rejected requests; only bounded status-group labels.");
    public static readonly Counter<long> Reservations = Meter.CreateCounter<long>("czone.reservations", description: "Committed reservation transitions, excluding replays.");
    public static readonly Counter<long> CheckoutOutcomes = Meter.CreateCounter<long>("czone.checkout.outcomes", description: "Committed confirmed/failed checkout transitions, excluding replays.");
    private static long unresolved = -1;
    private static readonly ObservableGauge<long> Unresolved = Meter.CreateObservableGauge("czone.checkout.unresolved", () => Volatile.Read(ref unresolved),
        description: "Persisted checkout work awaiting recovery, including terminal release intent; -1 when the scan is unavailable.");
    public static void SetUnresolved(long value) => Volatile.Write(ref unresolved, value);
    public static readonly Counter<long> StockAdjustments = Meter.CreateCounter<long>("czone.stock.adjustments", description: "Committed stock adjustments, excluding idempotent replays.");
    public static readonly Counter<long> StockConflicts = Meter.CreateCounter<long>("czone.stock.conflicts", description: "Rejected stock changes.");
    public static readonly Counter<long> VersionConflicts = Meter.CreateCounter<long>("czone.catalog.version_conflicts", description: "Rejected stale catalog edits.");
}
