using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CZone.Contracts;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    public async Task RunRecoveryTraceAsync()
    {
        using var tools=new HttpClient { Timeout=TimeSpan.FromSeconds(10) };
        var barrier=Path.Combine(check.Orders["LocalProfile:DataRoot"]!,"fault-barriers","after-reserve.pause");
        var armed=false;
        await CleanupAsync();
        try
        {
            admin=(await check.Login("admin",check.Identity["Seed:AdminPassword"]!)).AccessToken;
            cashier=(await check.Login("cashier",check.Identity["Seed:CashierPassword"]!)).AccessToken;
            using(var response=await check.Call(InventoryUrl,HttpMethod.Post,"/api/v1/brands",new LookupInput("M3-Brand-"+suffix),admin))
            { await Expect(response,201,"recovery trace brand");brand=(await response.Content.ReadFromJsonAsync<LookupDto>())!.Id; }
            using(var response=await check.Call(InventoryUrl,HttpMethod.Post,"/api/v1/categories",new LookupInput("M3-Category-"+suffix),admin))
            { await Expect(response,201,"recovery trace category");category=(await response.Content.ReadFromJsonAsync<LookupDto>())!.Id; }
            var product=await ProductAsync("recovery-trace",3);
            var input=Request(product,paid:1m) with { CustomerName="M3-Recovery-"+suffix };
            var originTraceId=ActivityTraceId.CreateRandom().ToHexString();
            Directory.CreateDirectory(Path.GetDirectoryName(barrier)!);
            await File.WriteAllTextAsync(barrier,"armed");armed=true;
            using var request=new HttpRequestMessage(HttpMethod.Post,OrdersUrl+"/api/v1/orders");
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",cashier);
            request.Headers.Add("Idempotency-Key",Guid.NewGuid().ToString());
            request.Headers.Add("traceparent","00-"+originTraceId+"-"+ActivitySpanId.CreateRandom().ToHexString()+"-01");
            request.Content=JsonContent.Create(input);
            using var accepted=await check.Http.SendAsync(request);
            Require((int)accepted.StatusCode is 201 or 202,"Recovery trace checkout was not durably accepted.");
            var pending=(await accepted.Content.ReadFromJsonAsync<OrderStatusDto>())!;
            Require(pending.State=="Pending","Trace fixture did not remain Pending at the isolated barrier.");
            var stored=(string)(await ScalarAsync(check.Orders,"CZoneOrdersTestDb","SELECT [OriginTraceParent] FROM [orders].[Orders] WHERE [Id]=@id",pending.Id))!;
            Require(ActivityContext.TryParse(stored,null,out var origin) && origin.TraceId.ToHexString()==originTraceId,
                "Checkout did not persist its actual acceptance context.");

            async Task<JsonNode?> ReadTrace(string id)
            {
                using var response=await tools.GetAsync("http://127.0.0.1:16686/api/v3/traces/"+id);
                if(!response.IsSuccessStatusCode) return null;
                return JsonNode.Parse(await response.Content.ReadAsStringAsync())?["result"];
            }
            static (JsonNode Span,string Service)[] Spans(JsonNode? trace)
                => trace?["resourceSpans"]?.AsArray().SelectMany(resource=>
                {
                    var service=resource!["resource"]!["attributes"]!.AsArray().Single(tag=>tag!["key"]!.GetValue<string>()=="service.name")!["value"]!["stringValue"]!.GetValue<string>();
                    return resource["scopeSpans"]!.AsArray().SelectMany(scope=>scope!["spans"]!.AsArray().Select(span=>(span!,service)));
                }).ToArray()??[];
            static bool Sql(JsonNode span)=>span["attributes"]?.AsArray().Any(tag=>tag?["key"]?.GetValue<string>() is "db.system" or "db.system.name")==true;
            JsonNode? acceptanceTrace=null;
            // Wait for export before terminating Orders: an abrupt stop must not erase the acceptance span buffer.
            await EventuallyAsync(async()=>
            {
                acceptanceTrace=await ReadTrace(originTraceId);
                return Spans(acceptanceTrace).Any(span=>span.Service=="CZone.Orders.Api" && span.Span["spanId"]?.GetValue<string>()==origin.SpanId.ToHexString());
            },"exported acceptance span before the owned Orders restart",40);
            await RestartOrdersAsync("after-reserve");armed=false;
            var confirmed=await TerminalAsync(pending.Id,35);
            Require(confirmed.State=="Confirmed" && confirmed.PaidAmount==1m,"Interrupted checkout did not recover its confirmation/payment.");
            var stock=await ReadProductAsync(product.Id);
            Require(stock.OnHand==2 && stock.Reserved==0,"Recovery duplicated or lost the stock effect.");
            Require(Convert.ToInt32(await ScalarAsync(check.Orders,"CZoneOrdersTestDb","SELECT COUNT(*) FROM [orders].[Payments] WHERE [OrderId]=@id",pending.Id))==1,
                "Recovery did not retain exactly one initial payment.");
            var recoveryTraceId=(string)(await ScalarAsync(check.Orders,"CZoneOrdersTestDb",
                "SELECT TOP (1) [TraceId] FROM [orders].[AuditEvents] WHERE [EntityId]=CONVERT(nvarchar(36),@id) AND [Action]='OrderConfirmed' ORDER BY [OccurredAtUtc] DESC",pending.Id))!;
            Require(recoveryTraceId.Length==32 && recoveryTraceId!=originTraceId,"Background recovery did not start a separate trace.");
            JsonNode? recoveryTrace=null;
            await EventuallyAsync(async()=>
            {
                recoveryTrace=await ReadTrace(recoveryTraceId);
                var spans=Spans(recoveryTrace);
                return spans.Any(item=>item.Service=="CZone.Orders.Api" && item.Span["name"]?.GetValue<string>()=="checkout.advance") &&
                    new[]{"CZone.Orders.Api","CZone.Inventory.Api"}.All(service=>spans.Any(item=>item.Service==service && Sql(item.Span)));
            },"exported recovered Orders/Inventory trace with both owned SQL paths",40);
            var recovered=Spans(recoveryTrace);
            var advance=recovered.Single(item=>item.Service=="CZone.Orders.Api" && item.Span["name"]?.GetValue<string>()=="checkout.advance").Span;
            Require(advance["links"]?.AsArray().Any(link=>link?["traceId"]?.GetValue<string>()==originTraceId &&
                link["spanId"]?.GetValue<string>()==origin.SpanId.ToHexString())==true,"Exported recovery span did not link the exact persisted acceptance span.");
            Require(recovered.Any(child=>child.Service=="CZone.Inventory.Api" && recovered.Any(parent=>parent.Service=="CZone.Orders.Api" &&
                parent.Span["spanId"]?.GetValue<string>()==child.Span["parentSpanId"]?.GetValue<string>())),"Recovered trace lost its actual Orders-to-Inventory HTTP parent chain.");
            var raw=acceptanceTrace!.ToJsonString()+recoveryTrace!.ToJsonString();
            var privateValues=new[]{input.CustomerName,input.CustomerPhone,"+923001234567",admin,cashier,check.Identity["Seed:AdminPassword"]!,check.Identity["Seed:CashierPassword"]!,check.Orders["Identity:ClientSecret"]!};
            Require(privateValues.All(value=>!raw.Contains(value,StringComparison.Ordinal)),"Recovery trace contains a private value.");
            foreach(var span in Spans(acceptanceTrace).Concat(recovered))
            foreach(var tag in span.Span["attributes"]?.AsArray()??[])
            {
                var key=tag!["key"]!.GetValue<string>();
                Require(key is not ("db.statement" or "db.query.text" or "url.query") && !key.StartsWith("db.query.parameter.",StringComparison.Ordinal),"Recovery trace exported a prohibited SQL/query field.");
            }
            var directory=Path.GetFullPath(".local/operations-evidence");Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory,"recovery-acceptance-trace.json"),acceptanceTrace.ToJsonString());
            await File.WriteAllTextAsync(Path.Combine(directory,"recovery-background-trace.json"),recoveryTrace.ToJsonString());
            await File.WriteAllTextAsync(Path.Combine(directory,"recovery-result.json"),JsonSerializer.Serialize(new
            {
                checkedAtUtc=DateTimeOffset.UtcNow,profile="test",acceptanceTraceId=originTraceId,acceptanceSpanId=origin.SpanId.ToHexString(),
                recoveryTraceId,recoverySpanId=advance["spanId"]!.GetValue<string>(),recoverySpanCount=recovered.Length,
                exactOriginLink=true,stockOnHand=stock.OnHand,stockReserved=stock.Reserved,initialPaymentCount=1,privateValuesChecked=true
            },new JsonSerializerOptions{WriteIndented=true}));
            Pass("actual Orders restart: separate exported recovery trace links the persisted acceptance span; Orders -> Inventory -> owned SQL; one stock/payment effect; private values and SQL/query fields absent");
        }
        finally
        {
            if(armed) await RestartOrdersAsync("after-reserve");
            await CleanupAsync();
        }
    }
}
