using System.Diagnostics.Metrics;

namespace CZone.Hosting;

public static class BusinessMetrics
{
    private static readonly Meter Meter = new("CZone.Business");
    public static readonly Counter<long> StockAdjustments = Meter.CreateCounter<long>("czone.stock.adjustments", description: "Committed stock adjustments, excluding idempotent replays.");
    public static readonly Counter<long> StockConflicts = Meter.CreateCounter<long>("czone.stock.conflicts", description: "Rejected stock changes.");
    public static readonly Counter<long> VersionConflicts = Meter.CreateCounter<long>("czone.catalog.version_conflicts", description: "Rejected stale catalog edits.");
}
