using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CZone.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Resources;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

// A disposable loopback host proves the real rule/export/SMTP pipeline without production fault endpoints or business data.
public static class SustainedAlertChecks
{
    public static async Task RunAsync()
    {
        Require(Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE")!="true","Run the standalone alert probe outside a business app test process.");
        var suffix=Guid.NewGuid().ToString("N")[..10];
        var service="CZone.AlertProbe-"+suffix;
        var folder="czone-sustained-"+suffix;
        var builder=WebApplication.CreateBuilder(new WebApplicationOptions { Args=[],EnvironmentName="Development",ApplicationName=typeof(SustainedAlertChecks).Assembly.GetName().Name });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?> { ["Telemetry:OtlpEndpoint"]="http://127.0.0.1:4317" });
        builder.AddCZoneHosting();
        builder.Logging.ClearProviders();
        builder.Services.AddOpenTelemetry().ConfigureResource(resource=>resource.AddService(service)
            .AddAttributes([new KeyValuePair<string,object>("czone.profile","test")]));
        await using var app=builder.Build();
        app.UseCZoneHosting();
        var phase=0;
        app.MapGet("/sample",async(HttpContext context,CancellationToken token)=>
        {
            var current=Volatile.Read(ref phase);
            context.Response.Headers["X-CZone-Probe-Phase"]=current.ToString(CultureInfo.InvariantCulture);
            if(current==1) { await Task.Delay(2500,token);return Results.StatusCode(500); }
            return current==2?Results.Conflict():Results.Ok();
        });
        await app.StartAsync().WaitAsync(TimeSpan.FromSeconds(15));
        var address=app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var http=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false }) { Timeout=TimeSpan.FromSeconds(10) };
        using var grafana=new HttpClient { BaseAddress=new Uri("http://127.0.0.1:3000"),Timeout=TimeSpan.FromSeconds(10) };
        var password=(await File.ReadAllTextAsync(".local/observability/grafana-password")).Trim();
        grafana.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes("czone-operator:"+password)));
        using var trafficStop=new CancellationTokenSource();
        var counts=new long[3];var durations=new long[3];
        Task traffic=Task.CompletedTask;
        var created=new List<(string Uid,string Title)>();var folderCreated=false;
        var evidence=new JsonObject { ["checkedAtUtc"]=DateTimeOffset.UtcNow.ToString("O"),["profile"]="test",["service"]=service,
            ["hostKind"]="disposable loopback HTTP probe using shared CZone hosting",["pendingDurationSeconds"]=120,["slowResponseDelayMs"]=2500,["clients"]=8 };
        async Task<double> Query(string expression)
        {
            var json=JsonNode.Parse(await http.GetStringAsync("http://127.0.0.1:9090/api/v1/query?query="+Uri.EscapeDataString(expression)))!;
            Require(json["status"]?.GetValue<string>()=="success","Prometheus sustained-probe query failed.");
            var results=json["data"]!["result"]!.AsArray();
            return results.Count==0?double.NaN:double.Parse(results[0]!["value"]![1]!.GetValue<string>(),CultureInfo.InvariantCulture);
        }
        var selector="czone_profile=\"test\",service_name=\""+service+"\"";
        var volume="sum(increase(czone_http_duration_count{"+selector+"}[1m]))";
        var errorRate="sum(rate(czone_http_duration_count{"+selector+",status_group=\"5xx\"}[1m])) / sum(rate(czone_http_duration_count{"+selector+"}[1m]))";
        var p95="histogram_quantile(0.95,sum by(le)(rate(czone_http_duration_bucket{"+selector+"}[1m])))";
        async Task<JsonNode?> Rule(string uid)
        {
            var json=JsonNode.Parse(await grafana.GetStringAsync("/api/prometheus/grafana/api/v1/rules"))!;
            return json["data"]!["groups"]!.AsArray().SelectMany(group=>group!["rules"]!.AsArray()).SingleOrDefault(rule=>rule?["uid"]?.GetValue<string>()==uid);
        }
        async Task<string?> Notification(string title,string state)
        {
            var json=JsonNode.Parse(await http.GetStringAsync("http://127.0.0.1:8025/api/v1/messages?limit=100"))!;
            return json["messages"]!.AsArray().FirstOrDefault(message=>message!["Subject"]!.GetValue<string>().Contains(title,StringComparison.Ordinal) &&
                message["Subject"]!.GetValue<string>().Contains(state,StringComparison.OrdinalIgnoreCase))?["ID"]?.GetValue<string>();
        }
        async Task Until(Func<Task<bool>> condition,string label,int seconds)
        {
            var timer=Stopwatch.StartNew();var lastProgress=TimeSpan.Zero;
            while(timer.Elapsed<TimeSpan.FromSeconds(seconds))
            {
                if(traffic.IsFaulted) await traffic;
                if(await condition()) return;
                if(timer.Elapsed-lastProgress>=TimeSpan.FromSeconds(15))
                { Console.WriteLine("Waiting: "+label+"; elapsed="+(int)timer.Elapsed.TotalSeconds+"s; HTTP counts="+string.Join(',',counts));lastProgress=timer.Elapsed; }
                await Task.Delay(1000);
            }
            throw new CheckFailure("Timed out waiting for "+label+".");
        }
        try
        {
            using(var response=await grafana.PostAsJsonAsync("/api/folders",new { uid=folder,title="CZone sustained acceptance "+suffix }))
                await Expect(response,200,"sustained test folder");
            folderCreated=true;
            var source=JsonNode.Parse(await File.ReadAllTextAsync("infra/observability/grafana/provisioning/alerting/rules.json"))!["groups"]![0]!["rules"]!.AsArray();
            foreach(var index in new[]{2,3})
            {
                var rule=source[index]!.DeepClone().AsObject();
                Require(rule["for"]!.GetValue<string>()=="2m","Sustained source rule no longer uses a two-minute pending duration.");
                var uid="sustain-"+suffix+"-"+index;var title="CZone sustained "+suffix+(index==2?" errors":" latency");
                rule["uid"]=uid;rule["title"]=title;rule["folderUID"]=folder;rule["ruleGroup"]="CZone sustained acceptance";
                rule["labels"]!["ops_run"]=suffix;
                var expression=rule["data"]![0]!["model"]!["expr"]!.GetValue<string>();
                Require(expression.Contains(">= 20",StringComparison.Ordinal),"Sustained alert sample minimum was changed.");
                rule["data"]![0]!["model"]!["expr"]=expression.Replace("czone_profile=\"development\"",selector,StringComparison.Ordinal);
                using var response=await grafana.PostAsJsonAsync("/api/v1/provisioning/alert-rules",rule);
                await Expect(response,201,"temporary sustained alert rule");created.Add((uid,title));
            }
            var groupPath="/api/v1/provisioning/folder/"+folder+"/rule-groups/CZone%20sustained%20acceptance";
            var group=JsonNode.Parse(await grafana.GetStringAsync(groupPath))!;group["interval"]=10;
            using(var response=await grafana.PutAsJsonAsync(groupPath,group)) await Expect(response,200,"sustained alert evaluation interval");
            traffic=Task.WhenAll(Enumerable.Range(0,8).Select(async _=>
            {
                while(!trafficStop.IsCancellationRequested)
                {
                    var timer=Stopwatch.StartNew();
                    using var response=await http.GetAsync(address+"/sample",trafficStop.Token);
                    Require(response.Headers.TryGetValues("X-CZone-Probe-Phase",out var values) && int.TryParse(values.Single(),out var value) && value is >=0 and <=2,"Probe response did not identify its actual server phase.");
                    var current=int.Parse(response.Headers.GetValues("X-CZone-Probe-Phase").Single(),CultureInfo.InvariantCulture);
                    await Expect(response,current==1?500:current==2?409:200,"actual sustained-probe HTTP status");
                    Interlocked.Increment(ref counts[current]);Interlocked.Add(ref durations[current],timer.ElapsedMilliseconds);
                    await Task.Delay(500,trafficStop.Token);
                }
            }));
            await Until(async()=>await Query(volume)>=20 && await Query(p95)<=2 &&
                (await Rule(created[0].Uid))?["state"]?.GetValue<string>()=="inactive" && (await Rule(created[1].Uid))?["state"]?.GetValue<string>()=="inactive",
                "adequate healthy baseline and inactive rules",60);
            evidence["baselineRequestsInRollingMinute"]=await Query(volume);
            Volatile.Write(ref phase,1);var faultTimer=Stopwatch.StartNew();
            await Until(async()=>
            {
                foreach(var rule in created)
                {
                    var state=await Rule(rule.Uid);
                    if(state?["state"]?.GetValue<string>()!="firing" || state["alerts"]?.AsArray().Any(alert=>alert?["state"]?.GetValue<string>()=="Alerting" &&
                        alert["labels"]?["service_name"]?.GetValue<string>()==service)!=true) return false;
                }
                return true;
            },"both genuine service-labelled sustained alerts Firing",240);
            Require(faultTimer.Elapsed>=TimeSpan.FromSeconds(120),"A sustained alert fired before its unchanged pending duration.");
            evidence["firingObservedAfterSeconds"]=faultTimer.Elapsed.TotalSeconds;
            evidence["firingRequestsInRollingMinute"]=await Query(volume);evidence["firing5xxFraction"]=await Query(errorRate);evidence["firingHistogramP95Seconds"]=await Query(p95);
            Require(evidence["firingRequestsInRollingMinute"]!.GetValue<double>()>=20 && evidence["firing5xxFraction"]!.GetValue<double>()>.05 && evidence["firingHistogramP95Seconds"]!.GetValue<double>()>2,
                "Firing was not backed by adequate real error/latency samples.");
            foreach(var rule in created)
            {
                string? message=null;
                await Until(async()=>(message=await Notification(rule.Title,"FIRING")) is not null,rule.Title+" local firing mail",45);
                evidence[rule.Uid+"-firing-message"]=message;
            }
            Pass("unchanged two-minute 5xx and p95 rules fired with adequate real HTTP samples; both firing notifications reached local Mailpit");
            Volatile.Write(ref phase,2);
            await Until(async()=>await Query(volume)>=20 && await Query(errorRate)<=.05 && await Query(p95)<=2 &&
                (await Rule(created[0].Uid))?["state"]?.GetValue<string>()=="inactive" && (await Rule(created[1].Uid))?["state"]?.GetValue<string>()=="inactive",
                "fast 409-only recovery and both alerts resolved",150);
            foreach(var rule in created)
            {
                string? message=null;
                await Until(async()=>(message=await Notification(rule.Title,"RESOLVED")) is not null,rule.Title+" local resolved mail",45);
                evidence[rule.Uid+"-resolved-message"]=message;
            }
            var conflicts=await Query("sum(increase(czone_http_duration_count{"+selector+",status_group=\"4xx\"}[1m]))");
            Require(conflicts>=20,"Recovery did not contain adequate actual 409 traffic.");
            evidence["recoveredRequestsInRollingMinute"]=await Query(volume);evidence["recovered5xxFraction"]=await Query(errorRate);evidence["recoveredHistogramP95Seconds"]=await Query(p95);
            evidence["recovery4xxSamplesInRollingMinute"]=conflicts;
            evidence["http200Count"]=Interlocked.Read(ref counts[0]);evidence["http500Count"]=Interlocked.Read(ref counts[1]);evidence["http409Count"]=Interlocked.Read(ref counts[2]);
            evidence["mean500ResponseMs"]=Interlocked.Read(ref durations[1])/(double)Math.Max(1,Interlocked.Read(ref counts[1]));
            Directory.CreateDirectory(".local/operations-evidence");
            await File.WriteAllTextAsync(".local/operations-evidence/sustained-alert-result.json",evidence.ToJsonString(new JsonSerializerOptions { WriteIndented=true }));
            Pass("real fast 409 recovery resolved both rules and delivered both resolved notifications; conflicts stayed outside the 5xx numerator");
        }
        finally
        {
            trafficStop.Cancel();
            try { await traffic; } catch(OperationCanceledException) when(trafficStop.IsCancellationRequested) { }
            finally
            {
                try
                {
                    foreach(var rule in created)
                    { using var response=await grafana.DeleteAsync("/api/v1/provisioning/alert-rules/"+rule.Uid);Require(response.IsSuccessStatusCode,"Could not delete an owned sustained test rule."); }
                    if(folderCreated) { using var response=await grafana.DeleteAsync("/api/folders/"+folder);Require(response.IsSuccessStatusCode,"Could not delete the owned sustained test folder."); }
                }
                finally { await app.StopAsync().WaitAsync(TimeSpan.FromSeconds(15)); }
            }
        }
    }
}
