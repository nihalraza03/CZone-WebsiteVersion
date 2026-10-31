using System.Diagnostics;
using OpenTelemetry;

namespace CZone.Hosting;

public sealed class TelemetryPrivacy : BaseProcessor<Activity>
{
    public override void OnEnd(Activity activity)
    {
        foreach (var tag in activity.TagObjects.ToArray())
        {
            if (tag.Key is "db.query.text" or "db.statement" or "url.query" || tag.Key.StartsWith("db.query.parameter.", StringComparison.Ordinal))
                activity.SetTag(tag.Key, null);
            if (tag.Key is "url.full" or "http.url" && tag.Value is string value && Uri.TryCreate(value, UriKind.Absolute, out var url))
                activity.SetTag(tag.Key, url.GetLeftPart(UriPartial.Path));
        }
    }
}
