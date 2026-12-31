using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CZone.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    public async Task RunLiveOperationsAsync()
    {
        using var tools = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        using var grafana = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:3000"), Timeout = TimeSpan.FromSeconds(10) };
        var password = (await File.ReadAllTextAsync(".local/observability/grafana-password")).Trim();
        grafana.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("czone-operator:" + password)));
        var evidence = new JsonObject { ["checkedAtUtc"] = DateTimeOffset.UtcNow.ToString("O"), ["profile"] = "test" };
        await CleanupAsync();
        try
        {
            admin = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
            cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
            using var b = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/brands", new LookupInput("M3-Brand-" + suffix), admin);
            await Expect(b, 201, "operations brand"); brand = (await b.Content.ReadFromJsonAsync<LookupDto>())!.Id;
            using var c = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/categories", new LookupInput("M3-Category-" + suffix), admin);
            await Expect(c, 201, "operations category"); category = (await c.Content.ReadFromJsonAsync<LookupDto>())!.Id;
            var product = await ProductAsync("operations", 10, 10m);
            Require((await TerminalAsync((await SubmitAsync(Request(product))).Id, 35)).State == "Confirmed", "Operational warm-up checkout did not confirm.");

            using var browser = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false })
                { BaseAddress = new Uri(WebUrl), Timeout = TimeSpan.FromSeconds(10) };
            var signIn = await browser.GetStringAsync("/Account/SignIn");
            static string Antiforgery(string html)
            {
                var value = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
                Require(value.Length > 20, "Could not read the real MVC antiforgery field.");
                return WebUtility.HtmlDecode(value);
            }
            using (var login = await browser.PostAsync("/Account/SignIn", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Username"] = "cashier", ["Password"] = check.Identity["Seed:CashierPassword"]!, ["__RequestVerificationToken"] = Antiforgery(signIn) })))
                await Expect(login, 302, "operational MVC sign-in");
            var checkout = await browser.GetStringAsync("/Checkout");
            var traceId = ActivityTraceId.CreateRandom().ToHexString();
            using var submit = new HttpRequestMessage(HttpMethod.Post, "/Checkout/Submit");
            submit.Headers.Add("traceparent", "00-" + traceId + "-" + ActivitySpanId.CreateRandom().ToHexString() + "-01");
            submit.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = Antiforgery(checkout), ["IdempotencyKey"] = Guid.NewGuid().ToString(),
                ["CustomerName"] = "M3-Operations-" + suffix, ["CustomerPhone"] = "03001234567", ["Items[0].ProductId"] = product.Id.ToString(),
                ["Items[0].Quantity"] = "1", ["DiscountAmount"] = "0", ["InitialPaidAmount"] = "1", ["ExpectedGrandTotal"] = "10"
            });
            using var accepted = await browser.SendAsync(submit);
            await Expect(accepted, 302, "operational MVC checkout redirect");
            var location = accepted.Headers.Location?.OriginalString ?? "";
            Require(location.StartsWith("/Checkout/Status/", StringComparison.Ordinal) && Guid.TryParse(location.Split('/').Last(), out _), "MVC did not return its stable order status route.");
            var orderId = Guid.Parse(location.Split('/').Last());
            Require((await TerminalAsync(orderId, 35)).State == "Confirmed", "Operational checkout did not confirm.");

            JsonNode? trace = null;
            await EventuallyAsync(async () =>
            {
                using var response = await tools.GetAsync("http://127.0.0.1:16686/api/v3/traces/" + traceId);
                if (!response.IsSuccessStatusCode) return false;
                var body = JsonNode.Parse(await response.Content.ReadAsStringAsync());
                trace = body?["result"];
                if (trace is null) return false;
                var names = trace["resourceSpans"]!.AsArray().Select(resource => ResourceService(resource!)).ToHashSet();
                return new[] { "CZone.Web", "CZone.Orders.Api", "CZone.Inventory.Api" }.All(names.Contains);
            }, "actual exported MVC/Orders/Inventory checkout trace", 40);
            static string ResourceService(JsonNode resource) => resource["resource"]!["attributes"]!.AsArray()
                .Single(attribute => attribute!["key"]!.GetValue<string>() == "service.name")!["value"]!["stringValue"]!.GetValue<string>();
            var spans = trace!["resourceSpans"]!.AsArray().SelectMany(resource => resource!["scopeSpans"]!.AsArray()
                .SelectMany(scope => scope!["spans"]!.AsArray().Select(span => (Span: span!, Service: ResourceService(resource))))).ToArray();
            static bool Sql(JsonNode span) => span["attributes"]?.AsArray().Any(tag => tag?["key"]?.GetValue<string>() is "db.system" or "db.system.name") == true;
            foreach (var owner in new[] { "CZone.Orders.Api", "CZone.Inventory.Api" })
                Require(spans.Any(span => span.Service == owner && Sql(span.Span)), "Checkout trace is missing owned SQL spans: " + owner);
            foreach (var hop in new[] { ("CZone.Web", "CZone.Orders.Api"), ("CZone.Orders.Api", "CZone.Inventory.Api") })
                Require(spans.Any(child => child.Service == hop.Item2 && spans.Any(parent => parent.Service == hop.Item1 &&
                    parent.Span["spanId"]!.GetValue<string>() == child.Span["parentSpanId"]?.GetValue<string>())),
                    "Exported trace did not preserve the actual HTTP parent chain: " + hop.Item1 + " to " + hop.Item2);
            var raw = trace.ToJsonString();
            var privateValues = new[] { "M3-Operations-" + suffix, "03001234567", "+923001234567", admin, cashier,
                check.Identity["Seed:AdminPassword"]!, check.Identity["Seed:CashierPassword"]!, check.Orders["Identity:ClientSecret"]! };
            Require(privateValues.All(value => !raw.Contains(value, StringComparison.Ordinal)), "Exported checkout trace includes a private value.");
            foreach (var span in spans)
            foreach (var tag in span.Span["attributes"]?.AsArray() ?? [])
            {
                var key = tag!["key"]!.GetValue<string>();
                Require(key is not ("db.statement" or "db.query.text" or "url.query") && !key.StartsWith("db.query.parameter.", StringComparison.Ordinal), "Exported SQL/query field was not redacted.");
            }
            static IEnumerable<string> ReadLiveLog(string path)
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                while (reader.ReadLine() is { } line) yield return line;
            }
            var correlatedLogs = Directory.GetFiles(".local", "tests-CZone.*.log").SelectMany(ReadLiveLog).Where(line => line.Contains(traceId, StringComparison.Ordinal)).ToArray();
            Require(correlatedLogs.Length >= 3 && privateValues.All(value => correlatedLogs.All(line => !line.Contains(value, StringComparison.Ordinal))), "Checkout trace/log correlation or privacy failed.");
            evidence["traceId"] = traceId; evidence["checkoutSpanCount"] = spans.Length; evidence["correlatedLogEvents"] = correlatedLogs.Length;
            var directory = Path.GetFullPath(".local/operations-evidence"); Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, "checkout-trace.json"), raw);
            Pass("real MVC antiforgery checkout exported to Jaeger with Web -> Orders -> Inventory HTTP parent chain, both owned SQL spans and private-value-free correlated logs");

            async Task<JsonArray> Query(string expression)
            {
                using var response = await tools.GetAsync("http://127.0.0.1:9090/api/v1/query?query=" + Uri.EscapeDataString(expression));
                await Expect(response, 200, "Prometheus query");
                var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
                Require(json["status"]!.GetValue<string>() == "success", "Prometheus rejected a versioned metric expression.");
                return json["data"]!["result"]!.AsArray();
            }
            static double Value(JsonNode row) => double.Parse(row["value"]![1]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture);
            await EventuallyAsync(async () => (await Query("czone_operations_ready{czone_profile=\"test\"}")).Count(row => Value(row!) == 1) == 4,
                "four real readiness series delivered through OTLP and scraped by Prometheus", 40);
            // Operational counters are best-effort after commit; include warmed traffic rather than treating a cold request's cancelled response as a metric guarantee.
            Require((await TerminalAsync((await SubmitAsync(Request(product))).Id, 35)).State == "Confirmed", "Warmed operational checkout did not confirm.");
            await EventuallyAsync(async () => (await Query("czone_checkout_outcomes{czone_profile=\"test\",outcome=\"Confirmed\"}")).Any(row => Value(row!) >= 1), "real confirmed checkout metric", 30);
            var before = await Query("sum(czone_http_duration_count{czone_profile=\"test\",service_name=\"CZone.Inventory.Api\"})");
            var initial = before.Count == 0 ? 0 : Value(before[0]!);
            await Parallel.ForEachAsync(Enumerable.Range(0, 40), new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (_, token) =>
            {
                using var response = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products?pageSize=20", token: cashier);
                await Expect(response, 200, "real operational read traffic");
            });
            await EventuallyAsync(async () => (await Query("sum(czone_http_duration_count{czone_profile=\"test\",service_name=\"CZone.Inventory.Api\"})")).Any(row => Value(row!) >= initial + 40), "request counter changed under real traffic", 30);
            using (var dashboard = await grafana.GetAsync("/api/dashboards/uid/czone-operations"))
            {
                await Expect(dashboard, 200, "provisioned operational dashboard");
                var loaded = JsonNode.Parse(await dashboard.Content.ReadAsStringAsync())!["dashboard"]!;
                Require(loaded["panels"]!.AsArray().Count == 12 && loaded["templating"]!["list"]![0]!["query"]!.GetValue<string>() == "development,test", "Dashboard panels/profile selector were not loaded from source.");
                var queries = new JsonArray();
                foreach (var panel in loaded["panels"]!.AsArray())
                foreach (var target in panel!["targets"]!.AsArray())
                    queries.Add(new JsonObject
                    {
                        ["refId"] = "panel" + panel["id"]!.GetValue<int>() + target!["refId"]!.GetValue<string>(),
                        ["expr"] = target["expr"]!.GetValue<string>().Replace("$profile", "test", StringComparison.Ordinal),
                        ["datasource"] = new JsonObject { ["type"] = "prometheus", ["uid"] = "czone-prometheus" },
                        ["range"] = true, ["instant"] = false, ["intervalMs"] = 5000, ["maxDataPoints"] = 120
                    });
                using var response = await grafana.PostAsJsonAsync("/api/ds/query", new JsonObject
                { ["from"] = DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeMilliseconds().ToString(), ["to"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(), ["queries"] = queries });
                await Expect(response, 200, "Grafana actual dashboard data queries");
                var results = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["results"]!.AsObject();
                Require(results.All(pair => pair.Value?["error"] is null), "A provisioned dashboard query failed in Grafana.");
                foreach (var required in new[] { "panel3A", "panel4A", "panel11A", "panel12A" })
                    Require(results[required]?["frames"]?.AsArray().Count > 0, "Live rate/latency/runtime panel returned no data: " + required);
                evidence["grafanaQueriesChecked"] = queries.Count;
            }
            using (var rules = await grafana.GetAsync("/api/v1/provisioning/alert-rules"))
            { await Expect(rules, 200, "provisioned operational alerts"); Require(JsonNode.Parse(await rules.Content.ReadAsStringAsync())!.AsArray().Count >= 4, "Four versioned alert rules were not provisioned."); }
            Pass("actual readiness/confirmed/request metrics through Collector and Prometheus; real concurrent reads changed counters; Grafana dashboard and four rules provisioned");

            using var adminBrowser = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false })
                { BaseAddress = new Uri(WebUrl), Timeout = TimeSpan.FromSeconds(15) };
            using (var login = await adminBrowser.PostAsync("/Account/SignIn", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Username"] = "admin", ["Password"] = check.Identity["Seed:AdminPassword"]!, ["__RequestVerificationToken"] = Antiforgery(await adminBrowser.GetStringAsync("/Account/SignIn")) })))
                await Expect(login, 302, "system health Admin sign-in");
            var health = WebUtility.HtmlDecode(await adminBrowser.GetStringAsync("/SystemHealth"));
            await File.WriteAllTextAsync(Path.Combine(directory, "system-health.html"), health);
            Require(health.Contains("/trace/" + traceId, StringComparison.Ordinal) && health.Contains("Web → Orders → Inventory", StringComparison.Ordinal), "System health did not list the real checkout trace across all three services.");
            Require(health.Contains("4 of 4", StringComparison.Ordinal) && !health.Contains("not running", StringComparison.Ordinal) && !health.Contains("not sending data", StringComparison.Ordinal), "System health did not read the running services and tools.");
            Require(Regex.IsMatch(health, @"Inventory API</strong>.*?>[\d.,]+</td>\s*<td[^>]*>[\d.,]+ m?s</td>\s*<td[^>]*>[\d.,]+ m?s</td>\s*<td[^>]*>0\.0\s?%", RegexOptions.Singleline), "System health did not show real request rate, latency and errors.");
            Require(privateValues.All(value => !health.Contains(value, StringComparison.Ordinal)), "System health exposed a private value.");
            Pass("System health page shows the actual checkout trace, four live services and measured request speed/errors from the running tools");

            await LiveAlertProofAsync(grafana, tools, evidence, adminBrowser);
            await File.WriteAllTextAsync(Path.Combine(directory, "last-result.json"), evidence.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        finally { await CleanupAsync(); }
    }

    private static async Task EventuallyAsync(Func<Task<bool>> check, string label, int seconds)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(seconds);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await check()) return;
            await Task.Delay(1000);
        }
        throw new CheckFailure("Timed out waiting for " + label + ".");
    }

    private async Task LiveAlertProofAsync(HttpClient grafana, HttpClient tools, JsonObject evidence, HttpClient adminBrowser)
    {
        var folder = "czone-ops-" + suffix;
        var created = new List<string>();
        using (var response = await grafana.PostAsJsonAsync("/api/folders", new { uid = folder, title = "CZone acceptance " + suffix }))
            await Expect(response, 200, "isolated Grafana test folder");
        try
        {
            var source = JsonNode.Parse(await File.ReadAllTextAsync("infra/observability/grafana/provisioning/alerting/rules.json"))!["groups"]![0]!["rules"]!.AsArray();
            for (var index = 0; index < 2; index++)
            {
                var rule = source[index]!.DeepClone().AsObject();
                var uid = "ops-" + suffix + "-" + index;
                rule["uid"] = uid; rule["folderUID"] = folder; rule["ruleGroup"] = "CZone acceptance";
                rule["title"] = "CZone acceptance " + suffix + (index == 0 ? " API" : " database");
                rule["data"]![0]!["model"]!["expr"] = rule["data"]![0]!["model"]!["expr"]!.GetValue<string>().Replace("development", "test", StringComparison.Ordinal);
                rule["labels"]!["ops_run"] = suffix;
                using var response = await grafana.PostAsJsonAsync("/api/v1/provisioning/alert-rules", rule);
                await Expect(response, 201, "isolated Grafana alert copy"); created.Add(uid);
            }
            var groupPath = "/api/v1/provisioning/folder/" + folder + "/rule-groups/CZone%20acceptance";
            var group = JsonNode.Parse(await grafana.GetStringAsync(groupPath))!; group["interval"] = 10;
            using (var response = await grafana.PutAsJsonAsync(groupPath, group)) await Expect(response, 200, "10-second test alert evaluation");

            async Task<bool> RuleState(string uid, bool firing)
            {
                var json = JsonNode.Parse(await grafana.GetStringAsync("/api/prometheus/grafana/api/v1/rules"))!;
                var rule = json["data"]!["groups"]!.AsArray().SelectMany(item => item!["rules"]!.AsArray()).Single(item => item!["uid"]!.GetValue<string>() == uid)!;
                return firing ? rule["state"]!.GetValue<string>() == "firing" && rule["alerts"]?.AsArray().Any(alert =>
                    alert!["state"]!.GetValue<string>() == "Alerting" && alert["labels"]!["service_name"]?.GetValue<string>() == "CZone.Inventory.Api") == true
                    : rule["state"]!.GetValue<string>() == "inactive";
            }
            async Task<string?> Notification(string title, string state)
            {
                var json = JsonNode.Parse(await tools.GetStringAsync("http://127.0.0.1:8025/api/v1/messages?limit=100"))!;
                var found = json["messages"]!.AsArray().FirstOrDefault(message =>
                    message!["Subject"]!.GetValue<string>().Contains(title, StringComparison.Ordinal) && message["Subject"]!.GetValue<string>().Contains(state, StringComparison.OrdinalIgnoreCase));
                return found?["ID"]?.GetValue<string>();
            }
            async Task Proof(string uid, string title, Func<Task> fail, Func<Task> restore)
            {
                try
                {
                    await fail();
                    await EventuallyAsync(() => RuleState(uid, true), title + " Firing on Inventory", 150);
                    string? message = null;
                    await EventuallyAsync(async () => (message = await Notification(title, "FIRING")) is not null, title + " firing notification delivery", 45);
                    evidence[uid + "-firing-message"] = message;
                    var health = WebUtility.HtmlDecode(await adminBrowser.GetStringAsync("/SystemHealth/Latest"));
                    Require(health.Contains("Needs attention", StringComparison.Ordinal) && health.Contains(title, StringComparison.Ordinal) &&
                        health.Contains(uid.EndsWith("-0", StringComparison.Ordinal) ? "Unreachable" : "Not ready", StringComparison.Ordinal), "System health did not show the real outage and its alert email.");
                }
                finally { await restore(); }
                await EventuallyAsync(() => RuleState(uid, false), title + " resolved", 90);
                string? resolved = null;
                await EventuallyAsync(async () => (resolved = await Notification(title, "RESOLVED")) is not null, title + " resolved notification delivery", 45);
                evidence[uid + "-resolved-message"] = resolved;
            }
            await Proof(created[0], "CZone acceptance " + suffix + " API", () => RestartOrdersAsync(service: "Inventory.Api", stopOnly: true), () => RestartOrdersAsync(service: "Inventory.Api"));
            Pass("real owned Inventory API stop -> Grafana Firing -> SMTP delivery to Mailpit -> restart -> Resolved delivery");

            // Validate the exact test DB/marker through its restricted login before any administrative fault.
            Require(new SqlConnectionStringBuilder(check.Inventory.GetConnectionString("Database")).InitialCatalog == "CZoneInventoryTestDb", "Refusing a non-test database outage.");
            Require((string?)await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT CAST(value AS nvarchar(100)) FROM sys.extended_properties WHERE class=0 AND name=N'CZone.Service'") == "Inventory", "Test database ownership marker is missing.");
            async Task DatabaseState(bool online)
            {
                await using var connection = new SqlConnection("Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Initial Catalog=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;Connect Timeout=5");
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandTimeout = 15;
                command.CommandText = online ? "ALTER DATABASE [CZoneInventoryTestDb] SET ONLINE" : "ALTER DATABASE [CZoneInventoryTestDb] SET OFFLINE WITH ROLLBACK IMMEDIATE";
                await command.ExecuteNonQueryAsync();
            }
            await Proof(created[1], "CZone acceptance " + suffix + " database", async () =>
            {
                await DatabaseState(false);
                using var live = await tools.GetAsync(InventoryUrl + "/health/live"); await Expect(live, 200, "API liveness during owned test DB outage");
                using var ready = await tools.GetAsync(InventoryUrl + "/health/ready"); await Expect(ready, 503, "API readiness during owned test DB outage");
            }, () => DatabaseState(true));
            Pass("only Inventory TestDb offline -> live=200/ready=503 -> Grafana database Firing/SMTP notification -> online -> Resolved delivery");
        }
        finally
        {
            foreach (var uid in created)
            {
                using var response = await grafana.DeleteAsync("/api/v1/provisioning/alert-rules/" + uid);
                Require(response.IsSuccessStatusCode, "Could not remove an owned temporary alert rule.");
            }
            using var folderResponse = await grafana.DeleteAsync("/api/folders/" + folder);
            Require(folderResponse.IsSuccessStatusCode, "Could not remove the owned empty test folder.");
        }

        var email = "m3-ops-" + suffix + "@czone.example.invalid";
        using (var response = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/users",
            new CreateStaffRequest("m3-ops-" + suffix, email, Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)) + "Aa1!", ["Cashier"]), admin))
            await Expect(response, 201, "local SMTP fixture user");
        using (var response = await check.Call(IdentityUrl, HttpMethod.Post, "/api/v1/auth/forgot-password", new ForgotPasswordRequest(email)))
        {
            await Expect(response, 202, "local SMTP reset acknowledgement");
            Require(!(await response.Content.ReadAsStringAsync()).Contains("ResetPassword", StringComparison.Ordinal), "Reset acknowledgement disclosed a link.");
        }
        await EventuallyAsync(async () =>
        {
            var json = JsonNode.Parse(await tools.GetStringAsync("http://127.0.0.1:8025/api/v1/search?query=" + Uri.EscapeDataString("to:" + email)))!;
            return json["messages"]!.AsArray().Count == 1;
        }, "real reset SMTP message captured by Mailpit", 20);
        Pass("actual Identity reset SMTP delivery to the private local sink; API did not disclose its link; token expiry/reuse remain covered by the separate account suite");
    }
}
