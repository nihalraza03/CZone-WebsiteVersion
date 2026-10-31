using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

namespace CZone.Hosting;

// Shared hosting only: no entities, business rules or database context cross service boundaries.
public static class HostingExtensions
{
    public static void AddCZoneHosting(this WebApplicationBuilder builder, bool businessApi = false)
    {
        if (Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE") == "true")
        {
            var testId = builder.Environment.ApplicationName + "-tests";
            var testSecrets = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets", testId, "secrets.json");
            if (!File.Exists(testSecrets)) throw new InvalidOperationException("Initialize the isolated test configuration first.");
            builder.Configuration.AddUserSecrets(testId);
            var testRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZoneTests");
            if (!string.Equals(builder.Configuration["LocalProfile:DataRoot"], testRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Tests must use their separate data/key/image directory.");
            if (builder.Environment.ApplicationName.EndsWith(".Api", StringComparison.Ordinal))
            {
                var connection = new System.Data.Common.DbConnectionStringBuilder
                { ConnectionString = builder.Configuration.GetConnectionString("Database") ?? "" };
                var expected = builder.Environment.ApplicationName.Replace("CZone.", "CZone", StringComparison.Ordinal).Replace(".Api", "TestDb", StringComparison.Ordinal);
                var actual = connection.TryGetValue("Database", out var name) ? name : connection.TryGetValue("Initial Catalog", out name) ? name : null;
                if (!string.Equals(actual?.ToString(), expected, StringComparison.Ordinal))
                    throw new InvalidOperationException("The test profile must use its dedicated CZone TestDb.");
            }
        }
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
        builder.Logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.UseUtcTimestamp = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        });
        builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Extensions.TryAdd("code", context.ProblemDetails.Status switch { 401 => "AUTHENTICATION_REQUIRED", 403 => "FORBIDDEN", _ => "REQUEST_FAILED" });
            context.ProblemDetails.Extensions.TryAdd("traceId", Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier);
        });
        builder.Services.AddOpenTelemetry().ConfigureResource(resource => resource.AddService(builder.Environment.ApplicationName))
            .WithTracing(traces =>
            {
                traces.AddSource("CZone.Checkout").AddAspNetCoreInstrumentation(options =>
                    // Reset links contain single-use secrets in the browser URL; omit that GET from traces.
                    options.Filter = context => !context.Request.Path.Equals("/Account/ResetPassword", StringComparison.OrdinalIgnoreCase))
                    .AddHttpClientInstrumentation().AddProcessor<TelemetryPrivacy>();
                if (Uri.TryCreate(builder.Configuration["Telemetry:OtlpEndpoint"], UriKind.Absolute, out var endpoint))
                    traces.AddOtlpExporter(options => options.Endpoint = endpoint);
            })
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddMeter("System.Runtime", "CZone.Business");
                if (Uri.TryCreate(builder.Configuration["Telemetry:OtlpEndpoint"], UriKind.Absolute, out var endpoint))
                    metrics.AddOtlpExporter(options => options.Endpoint = endpoint);
            });
        var checks = builder.Services.AddHealthChecks();
        if (businessApi)
        {
            // Fail closed until the owning service has real database/configuration checks.
            checks.AddCheck("business-persistence", () => HealthCheckResult.Unhealthy(), tags: ["ready"]);
        }
    }

    public static void UseCZoneHosting(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
            context.Response.Headers["X-Trace-Id"] = traceId;
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self'; font-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            using var scope = app.Logger.BeginScope(new Dictionary<string, object?>
            {
                ["service.name"] = app.Environment.ApplicationName,
                ["traceId"] = traceId,
                ["spanId"] = Activity.Current?.SpanId.ToString()
            });
            var started = Stopwatch.GetTimestamp();
            await next(context);
            // Do not log request bodies, query strings, tokens or personal identifiers.
            app.Logger.LogInformation(new EventId(1001, "RequestCompleted"),
                "Request completed with status {StatusCode} in {ElapsedMs} ms",
                context.Response.StatusCode, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        });
        app.UseHttpsRedirection();
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
    }
}
