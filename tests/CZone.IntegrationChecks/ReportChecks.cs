using System.Net.Http.Json;
using System.Text;
using CZone.Contracts;
using CZone.Hosting;
using static CZone.IntegrationChecks.CheckSupport;
namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    private async Task ReportChecksAsync(ProductDto product,OrderStatusDto original,string other)
    {
        foreach(var value in new[]{"=1+1"," +SUM(1,2)","-1","@X","\t=1","\r=1","\n=1","＝1"})
            Require(ReportCsv.Cell(value).StartsWith("\"\t'",StringComparison.Ordinal),"Formula prefix was not protected.");
        Require(ReportCsv.Cell("a,\"b\"\nline")=="\"a,\"\"b\"\"\nline\"","CSV quotes/newlines are not escaped.");
        var own=await TerminalAsync((await SubmitAsync(Request(product,paid:20m))).Id);
        var another=await TerminalAsync((await SubmitAsync(Request(product,paid:30m),token:other)).Id,token:other);
        var actor=(Guid)(await ScalarAsync(check.Orders,"CZoneOrdersTestDb","SELECT [CreatedByUserId] FROM [orders].[Orders] WHERE [Id]=@id",own.Id))!;
        foreach(var item in new[]{original,own,another}) {
            await ScalarAsync(check.Orders,"CZoneOrdersTestDb","UPDATE [orders].[Orders] SET [ConfirmedAtUtc]='2027-01-09T19:00:00+00:00' WHERE [Id]=@id",item.Id);
            await ScalarAsync(check.Orders,"CZoneOrdersTestDb","UPDATE [orders].[Payments] SET [OccurredAtUtc]='2027-01-09T19:00:01+00:00' WHERE [OrderId]=@id",item.Id);
        }
        await ScalarAsync(check.Orders,"CZoneOrdersTestDb","UPDATE [orders].[Orders] SET [ConfirmedAtUtc]='2027-01-09T18:59:59+00:00' WHERE [Id]=@id",original.Id);
        async Task<SalesReport> Report(string credential,string dates="from=2027-01-10&to=2027-01-10",string extra="") {
            using var response=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/reports/sales?"+dates+extra,token:credential);
            await Expect(response,200,"real sales report");return(await response.Content.ReadFromJsonAsync<SalesReport>())!;
        }
        var report=await Report(cashier);
        Require(report.ConfirmedCount==1 && report.SalesTotal==100m && report.CashCollected==120m && report.OutstandingBalance==80m &&
            report.DailySales is [{Date:var day,OrderCount:1,SalesTotal:100m}] && day==new DateOnly(2027,1,10),"Karachi sales/cash separation or ownership failed.");
        var store=await Report(admin);
        Require(store.ConfirmedCount==2 && store.SalesTotal==200m && store.CashCollected==150m && store.OutstandingBalance==150m,"Admin store-wide aggregates are incorrect.");
        Require((await Report(admin,extra:"&creator="+actor)).SalesTotal==100m && (await Report(cashier,"from=2027-01-09&to=2027-01-09")).SalesTotal==100m,"Cashier filter or preceding local-day boundary failed.");
        foreach(var query in new[]{"from=2027-02-01&to=2027-01-01","from=2020-01-01&to=2027-01-01","to=0001-01-01"}) {
            using var bad=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/reports/sales?"+query,token:cashier); await Expect(bad,400,"invalid report period");
        }
        using(var denied=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/reports/sales",token:inventory)) await Expect(denied,403,"stock manager sales denial");
        using(var denied=await check.Call(InventoryUrl,HttpMethod.Get,"/api/v1/reports/stock/export",token:cashier)) await Expect(denied,403,"Cashier stock export denial");
        await ScalarAsync(check.Orders,"CZoneOrdersTestDb","UPDATE [orders].[Orders] SET [CustomerName]=N'=SUM(1,2)\"quoted' WHERE [Id]=@id",own.Id);
        try {
            using var csv=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/reports/sales/export?from=2027-01-10&to=2027-01-10",token:cashier);
            await Expect(csv,200,"sales export"); var text=await csv.Content.ReadAsStringAsync();
            Require(csv.Content.Headers.ContentType?.MediaType=="text/csv" && text.Contains("\"\t'=SUM(1,2)\"\"quoted\"",StringComparison.Ordinal) && !text.Contains("+923001234567",StringComparison.Ordinal) && !text.Contains(another.OrderNumber,StringComparison.Ordinal),"Sales CSV escaping, masking or ownership failed.");
        } finally { await ScalarAsync(check.Orders,"CZoneOrdersTestDb","UPDATE [orders].[Orders] SET [CustomerName]='M3-Report-Customer' WHERE [Id]=@id",own.Id); }
        var latest=await ReadProductAsync(product.Id);
        using(var edit=await check.Call(InventoryUrl,HttpMethod.Put,"/api/v1/products/"+product.Id,new UpdateProductRequest(" =1+1, \"quoted\"\nrow",null,brand,category,100m,20,true),admin,latest.Version)) await Expect(edit,200,"stock export fixture");
        using(var stock=await check.Call(InventoryUrl,HttpMethod.Get,"/api/v1/reports/stock?search="+product.Sku+"&low=true",token:inventory)) {
            await Expect(stock,200,"filtered stock report");var data=(await stock.Content.ReadFromJsonAsync<StockReport>())!;
            Require(data.Products.TotalCount==1 && data.Products.Items[0].Available==data.Products.Items[0].OnHand-data.Products.Items[0].Reserved && data.Products.Items[0].LowStock,"Live stock math/filter failed.");
        }
        using(var csv=await check.Call(InventoryUrl,HttpMethod.Get,"/api/v1/reports/stock/export?search="+product.Sku,token:inventory)) { await Expect(csv,200,"stock export"); Require((await csv.Content.ReadAsStringAsync()).Contains("\"\t'=1+1, \"\"quoted\"\"\nrow\"",StringComparison.Ordinal),"Stock CSV formula/newline escaping failed."); }
        foreach(var service in new[]{IdentityUrl,InventoryUrl,OrdersUrl}) {
            using var denied=await check.Call(service,HttpMethod.Get,"/api/v1/audit",token:cashier); await Expect(denied,403,"Cashier audit denial");
            using var allowed=await check.Call(service,HttpMethod.Get,"/api/v1/audit?pageSize=1",token:admin); await Expect(allowed,200,"Admin owned-service audit");
            var data=(await allowed.Content.ReadFromJsonAsync<PageResult<AuditRow>>())!; Require(data.TotalCount>0 && data.Items.Count==1,"Audit pagination did not return persisted events.");
            var body=await allowed.Content.ReadAsStringAsync(); Require(!body.Contains("PasswordHash",StringComparison.OrdinalIgnoreCase) && !body.Contains("+923001234567",StringComparison.Ordinal),"Audit response contains secret/customer fields.");
        }
        await ExportLimitAsync(product,own,actor);
        Pass("report sales/cash date semantics and ownership; Karachi midnight grouping; formula/quote/newline-safe masked CSV; stock math/filter; all three Admin audits; real 5001-row export rejection");
    }
    private async Task ExportLimitAsync(ProductDto product,OrderStatusDto source,Guid actor)
    {
        const string numbers="WITH digits AS (SELECT n FROM (VALUES(0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) d(n)), numbers AS (SELECT a.n+10*b.n+100*c.n+1000*d.n AS n FROM digits a CROSS JOIN digits b CROSS JOIN digits c CROSS JOIN digits d) ";
        await ScalarAsync(check.Orders,"CZoneOrdersTestDb",numbers+"""
            INSERT INTO [orders].[Orders] ([Id],[OrderNumber],[CreatedByUserId],[IdempotencyKey],[RequestFingerprint],[CustomerName],
            [PhoneCiphertext],[PhoneNonce],[PhoneTag],[PhoneKeyId],[PhoneFormatVersion],[MaskedPhone],[CartJson],[State],[Intent],
            [DiscountAmount],[InitialPaidAmount],[ExpectedGrandTotal],[Subtotal],[GrandTotal],[PaidAmount],[CreatedAtUtc],[ConfirmedAtUtc],[NextAttemptAtUtc],[Attempts])
            SELECT NEWID(),CONCAT('M3-LIMIT-',n),o.[CreatedByUserId],NEWID(),o.[RequestFingerprint],'M3-Limit-Export',
            o.[PhoneCiphertext],o.[PhoneNonce],o.[PhoneTag],o.[PhoneKeyId],o.[PhoneFormatVersion],o.[MaskedPhone],'[]','Confirmed','Done',
            0,0,100,100,100,0,'2027-01-11T00:00:00+00:00','2027-01-11T00:00:00+00:00','2027-01-11T00:00:00+00:00',0
            FROM [orders].[Orders] o CROSS JOIN numbers WHERE o.[Id]=@id AND n BETWEEN 1 AND 5001
            """,source.Id);
        // Deliberate synthetic export-only envelopes retain the source AAD; no detail decryption is attempted.
        using(var limit=await check.Call(OrdersUrl,HttpMethod.Get,"/api/v1/reports/sales/export?from=2027-01-11&to=2027-01-11",token:cashier)) await Expect(limit,409,"sales export limit");
        await ScalarAsync(check.Inventory,"CZoneInventoryTestDb",numbers+"""
            INSERT INTO [inventory].[Products] ([Id],[Sku],[NormalizedSku],[Name],[BrandId],[CategoryId],[UnitPrice],[OnHand],[Reserved],[ReorderThreshold],[IsActive])
            SELECT NEWID(),CONCAT('M3-LIMIT-',n),CONCAT('M3-LIMIT-',n),'M3-Limit-Export',p.[BrandId],p.[CategoryId],1,1,0,0,1
            FROM [inventory].[Products] p CROSS JOIN numbers WHERE p.[Id]=@id AND n BETWEEN 1 AND 5001
            """,product.Id);
        using(var limit=await check.Call(InventoryUrl,HttpMethod.Get,"/api/v1/reports/stock/export?search=M3-LIMIT-",token:inventory)) await Expect(limit,409,"stock export limit");
    }
}
