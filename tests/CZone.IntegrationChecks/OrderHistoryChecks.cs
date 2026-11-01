using System.Net;
using System.Net.Http.Json;
using CZone.Contracts;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    public async Task RunPart4Async(bool reports=false, bool usability=false)
    {
        await CleanupAsync();
        try
        {
            admin=(await check.Login("admin",check.Identity["Seed:AdminPassword"]!)).AccessToken;
            cashier=(await check.Login("cashier",check.Identity["Seed:CashierPassword"]!)).AccessToken;
            inventory=(await check.Login("inventory",check.Identity["Seed:InventoryPassword"]!)).AccessToken;
            using var b=await check.Call(InventoryUrl,HttpMethod.Post,"/api/v1/brands",new LookupInput("M3-Brand-"+suffix),admin);
            await Expect(b,201,"fixture brand"); brand=(await b.Content.ReadFromJsonAsync<LookupDto>())!.Id;
            using var c=await check.Call(InventoryUrl,HttpMethod.Post,"/api/v1/categories",new LookupInput("M3-Category-"+suffix),admin);
            await Expect(c,201,"fixture category"); category=(await c.Content.ReadFromJsonAsync<LookupDto>())!.Id;
            var product=await ProductAsync("part4",20,100m);
            var order=await TerminalAsync((await SubmitAsync(Request(product,paid:10m))).Id);
            Require(order.State=="Confirmed","Business fixture did not confirm.");
            var path=$"/api/v1/orders/{order.Id}/payments"; var key=Guid.NewGuid();
            var repeats=await Task.WhenAll(Enumerable.Range(0,12).Select(index=>check.Call(OrdersUrl,HttpMethod.Post,path,new CashPaymentRequest(index%2==0?5m:5.000m),cashier,key:key)));
            try { var ids=new HashSet<Guid>(); foreach(var response in repeats) { await Expect(response,200,"concurrent same-key payment"); ids.Add((await response.Content.ReadFromJsonAsync<PaymentDto>())!.Id); }
                Require(ids.Count==1 && (await StatusAsync(order.Id)).PaidAmount==15m,"Payment replay duplicated a cash effect.");
            } finally { foreach(var response in repeats) response.Dispose(); }
            using(var changed=await check.Call(OrdersUrl,HttpMethod.Post,path,new CashPaymentRequest(6m),cashier,key:key)) await Expect(changed,409,"payment fingerprint conflict");
            var race=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>check.Call(OrdersUrl,HttpMethod.Post,path,new CashPaymentRequest(40m),cashier,key:Guid.NewGuid())));
            try { Require(race.Count(response=>response.StatusCode==HttpStatusCode.OK)==2 && race.Count(response=>response.StatusCode==HttpStatusCode.Conflict)==2 && (await StatusAsync(order.Id)).PaidAmount==95m,"Concurrent payments overpaid or lost a committed entry."); }
            finally { foreach(var response in race) response.Dispose(); }
            using(var finish=await check.Call(OrdersUrl,HttpMethod.Post,path,new CashPaymentRequest(5m),cashier,key:Guid.NewGuid())) await Expect(finish,200,"complete remaining balance");
            await RestartOrdersAsync();
            using(var replay=await check.Call(OrdersUrl,HttpMethod.Post,path,new CashPaymentRequest(5m),cashier,key:key)) await Expect(replay,200,"payment replay after restart and full settlement");
            foreach(var invalid in new[]{0m,-1m,0.004m}) { using var rejected=await check.Call(OrdersUrl,HttpMethod.Post,path,new CashPaymentRequest(invalid),cashier,key:Guid.NewGuid()); await Expect(rejected,400,"positive rounded payment validation"); }
            Require(Convert.ToDecimal(await ScalarAsync(check.Orders,"CZoneOrdersTestDb","SELECT SUM([Amount]) FROM [orders].[Payments] WHERE [OrderId]=@id",order.Id))==100m,"Cash ledger and paid balance disagree.");
            using(var receipt=await check.Call(OrdersUrl,HttpMethod.Get,$"/api/v1/orders/{order.Id}/receipt",token:cashier)) {
                await Expect(receipt,200,"confirmed receipt"); var body=await receipt.Content.ReadAsStringAsync();
                Require(!body.Contains("+923001234567",StringComparison.Ordinal) && !body.Contains("customerPhone",StringComparison.OrdinalIgnoreCase),"Receipt exposed full phone.");
                var saved=(await receipt.Content.ReadFromJsonAsync<ReceiptDto>())!;
                Require(saved.Order.PaidAmount==100m && saved.Order.DueAmount==0m && saved.Items is [{UnitPrice:100m,Quantity:1}],"Receipt financial/snapshot values are wrong.");
            }
            var otherPassword=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24))+"Aa1!";
            using(var user=await check.Call(IdentityUrl,HttpMethod.Post,"/api/v1/users",new CreateStaffRequest("m3-part4-"+suffix,"m3-part4-"+suffix+"@czone.example.invalid",otherPassword,["Cashier"]),admin)) await Expect(user,201,"other cashier fixture");
            var other=(await check.Login("m3-part4-"+suffix,otherPassword)).AccessToken;
            foreach(var endpoint in new[]{"receipt","history-detail"}) {
                using var denied=await check.Call(OrdersUrl,HttpMethod.Get,$"/api/v1/orders/{order.Id}/{endpoint}",token:other); await Expect(denied,404,"other cashier cannot inspect order");
                using var allowed=await check.Call(OrdersUrl,HttpMethod.Get,$"/api/v1/orders/{order.Id}/{endpoint}",token:admin); await Expect(allowed,200,"Admin order access");
            }
            using(var denied=await check.Call(OrdersUrl,HttpMethod.Post,path,new CashPaymentRequest(1m),other,key:Guid.NewGuid())) await Expect(denied,404,"other cashier cannot pay");
            using(var denied=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/orders",token:inventory)) await Expect(denied,403,"InventoryManager cannot read history");
            async Task<int> Count(string query,string? token=null) { using var response=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/orders?number="+order.OrderNumber+query,token:token??cashier); await Expect(response,200,"filtered history"); var text=await response.Content.ReadAsStringAsync(); Require(!text.Contains("+923001234567",StringComparison.Ordinal),"List exposed phone."); return (await response.Content.ReadFromJsonAsync<PageResult<OrderStatusDto>>())!.TotalCount; }
            Require(await Count("&state=Confirmed&paymentStatus=Paid")==1 && await Count("",other)==0 && await Count("&paymentStatus=Unpaid")==0,"History filters or ownership failed.");
            await ScalarAsync(check.Orders,"CZoneOrdersTestDb","UPDATE [orders].[Orders] SET [CreatedAtUtc]='2026-10-30T18:59:59+00:00' WHERE [Id]=@id",order.Id);
            Require(await Count("&from=2026-10-31&to=2026-10-31")==0,"Karachi date included the preceding local day.");
            await ScalarAsync(check.Orders,"CZoneOrdersTestDb","UPDATE [orders].[Orders] SET [CreatedAtUtc]='2026-10-30T19:00:00+00:00' WHERE [Id]=@id",order.Id);
            Require(await Count("&from=2026-10-31&to=2026-10-31")==1,"Karachi midnight was excluded.");
            using(var bad=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/orders?pageSize=101",token:cashier)) await Expect(bad,400,"bounded history pagination");
            Pass("history/receipt ownership and masking; Karachi midnight filters; concurrent duplicate cash, distinct-key overpayment race, persistent replay and ledger/balance consistency");
            if(reports) await ReportChecksAsync(product,order,other);
            var browserOrder=await TerminalAsync((await SubmitAsync(Request(product))).Id);
            var xss=await ProductAsync("part4-encoded");
            using(var edited=await check.Call(InventoryUrl,HttpMethod.Put,"/api/v1/products/"+xss.Id,new UpdateProductRequest("<script>window.czoneXssWasExecuted=true;</script>",null,brand,category,100m,0,true),admin,xss.Version)) await Expect(edited,200,"encoded fixture");
            var checkoutProduct=usability?await ProductAsync("usability-cart",1):null;
            await BrowserChecks.RunAsync(check.Identity,Path.GetFullPath(usability?".local/usability-browser":reports?".local/milestone4-browser":".local/milestone4-part1-browser"),xss.Id,
                checkoutProduct:checkoutProduct,historyOrderId:browserOrder.Id,reports:reports,usability:usability);
        }
        finally { await CleanupAsync(); }
    }
}
