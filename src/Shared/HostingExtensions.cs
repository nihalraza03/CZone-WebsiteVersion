using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using OpenTelemetry.Exporter;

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
        var endpointValue = builder.Configuration["Telemetry:OtlpEndpoint"];
        Uri? endpoint = null;
        if (!string.IsNullOrWhiteSpace(endpointValue) &&
            (!Uri.TryCreate(endpointValue, UriKind.Absolute, out endpoint) || endpoint.Scheme is not ("http" or "https")))
            throw new InvalidOperationException("Telemetry:OtlpEndpoint must be an absolute HTTP(S) OTLP gRPC address.");
        // Distinct profiles prevent isolated test traffic from entering development panels/alerts.
        var profile = Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE") == "true" ? "test" : "development";
        builder.Services.AddSingleton<OperationsMetrics>();
        builder.Services.AddSingleton<IHealthCheckPublisher>(services => services.GetRequiredService<OperationsMetrics>());
        builder.Services.Configure<HealthCheckPublisherOptions>(options =>
        {
            options.Delay = TimeSpan.FromSeconds(1);
            options.Period = TimeSpan.FromSeconds(5);
            options.Timeout = TimeSpan.FromSeconds(3);
            options.Predicate = check => check.Tags.Contains("ready");
        });
        builder.Services.AddOpenTelemetry().ConfigureResource(resource => resource.AddService(builder.Environment.ApplicationName)
            .AddAttributes([new KeyValuePair<string, object>("czone.profile", profile)]))
            .WithTracing(traces =>
            {
                traces.AddSource("CZone.Checkout").AddAspNetCoreInstrumentation(options =>
                    // Reset links contain single-use secrets in the browser URL; omit that GET from traces.
                    // The System health page refreshes itself; leaving it out stops monitoring from measuring its own requests.
                    options.Filter = context => !context.Request.Path.Equals("/Account/ResetPassword", StringComparison.OrdinalIgnoreCase)
                        && !context.Request.Path.StartsWithSegments("/SystemHealth"))
                    .AddHttpClientInstrumentation().AddProcessor<TelemetryPrivacy>();
                if (endpoint is not null)
                    traces.AddOtlpExporter(options => { options.Endpoint = endpoint; options.Protocol = OtlpExportProtocol.Grpc; options.TimeoutMilliseconds = 2000; });
            })
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddMeter("System.Runtime", "CZone.Business", "CZone.Operations")
                    .AddView("czone.http.duration", new ExplicitBucketHistogramConfiguration
                    { Boundaries = [.005, .01, .025, .05, .1, .25, .5, 1, 2, 5, 10], TagKeys = ["status_group"] });
                if (endpoint is not null)
                    metrics.AddOtlpExporter((options, reader) =>
                    {
                        options.Endpoint = endpoint; options.Protocol = OtlpExportProtocol.Grpc; options.TimeoutMilliseconds = 2000;
                        reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = 5000;
                        reader.PeriodicExportingMetricReaderOptions.ExportTimeoutMilliseconds = 2500;
                    });
            });
        var checks = builder.Services.AddHealthChecks();
        // MVC has no database check. Register its existing host-readiness meaning so the publisher also runs there.
        checks.AddCheck("host", () => HealthCheckResult.Healthy(), tags: ["ready"]);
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
            // ExceptionHandler can re-execute this pipeline for the same physical request.
            var firstPass = context.Items.TryAdd(typeof(HostingExtensions), true);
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
            var failed = false;
            try { await next(context); }
            catch { failed = true; throw; }
            finally
            {
                var status = failed ? 500 : context.Response.StatusCode;
                var elapsed = Stopwatch.GetElapsedTime(started);
                if (firstPass && !context.Request.Path.StartsWithSegments("/health") && !context.Request.Path.StartsWithSegments("/SystemHealth"))
                    BusinessMetrics.RequestDuration.Record(elapsed.TotalSeconds, new KeyValuePair<string, object?>("status_group", (status / 100) + "xx"));
                // No request bodies, query strings, tokens or personal identifiers.
                if (firstPass) app.Logger.LogInformation(new EventId(1001, "RequestCompleted"),
                    "Request completed with status {StatusCode} in {ElapsedMs} ms", status, elapsed.TotalMilliseconds);
            }
        });
        app.UseHttpsRedirection();
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
    }
}
