namespace CZone.Web.Models;

public enum AlertState { Unknown, Ok, Breached }

// Null numbers mean "no data", which is different from zero.
public sealed record ServiceHealth(string Name, bool Live, bool? Ready, bool? Reporting,
    double? RequestsPerSecond, double? TypicalSeconds, double? SlowSeconds, double? ErrorFraction, double? RecentRequests);

public sealed record AlertCheck(string Name, string Rule, AlertState State, string Detail);

public sealed record AlertEmail(string Subject, DateTimeOffset ReceivedAt);

public sealed record CheckoutTrace(string Id, DateTimeOffset StartedAt, double Milliseconds, IReadOnlyList<string> Services, int Steps, bool Failed);

// Traces and AlertEmails are null when the tool that supplies them did not answer.
public sealed record SystemHealthViewModel(DateTimeOffset CheckedAt, IReadOnlyList<ServiceHealth> Services, bool MetricsAvailable,
    double? UnfinishedCheckouts, IReadOnlyList<AlertCheck> Alerts, IReadOnlyList<AlertEmail>? AlertEmails,
    IReadOnlyList<CheckoutTrace>? Traces, string GrafanaUrl, string JaegerUrl, string MailUrl)
{
    public bool AppsReporting => Services.Any(service => service.Reporting == true);
}
