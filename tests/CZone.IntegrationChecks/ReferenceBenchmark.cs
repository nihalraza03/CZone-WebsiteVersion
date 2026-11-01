using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using CZone.Contracts;
using CZone.Orders.Api.Data;
using CZone.Orders.Api.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

public sealed partial class Milestone3Checks
{
    private sealed record BenchmarkRead(string Name, string BaseUrl, string Path);
    private sealed record BenchmarkSample(string Name, double Milliseconds, int Status);
    private sealed record BenchmarkCheckout(Guid Id, Guid ProductId, Guid Key, CheckoutRequest Input,
        double AcceptanceMs, double CompletionMs, int Status, string State);

    public async Task RunReferenceBenchmarkAsync()
    {
        const int clients = 20, readSeconds = 60, checkoutCount = 200;
        var evidence = Path.GetFullPath(".local/benchmark-evidence");
        Directory.CreateDirectory(evidence);
        var phase = "fixture setup";
        BenchmarkSample[] measuredReads = [];
        BenchmarkCheckout[] measuredOrders = [];
        check.Http.Timeout = TimeSpan.FromSeconds(30);
        // All fixture writers below are preceded by the same exact TestDb/TLS guard as other integration checks.
        await using (var guard = await check.OpenDatabase(check.Orders, "CZoneOrdersTestDb")) { }
        await CleanupAsync();
        try
        {
            admin = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
            cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
            var actor = (Guid)(await ScalarAsync(check.Identity, "CZoneIdentityTestDb",
                "SELECT [Id] FROM [identity].[AspNetUsers] WHERE [NormalizedUserName]='CASHIER'"))!;
            using (var response = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/brands", new LookupInput("M3-Benchmark-" + suffix), admin))
            { await Expect(response, 201, "benchmark brand"); brand = (await response.Content.ReadFromJsonAsync<LookupDto>())!.Id; }
            using (var response = await check.Call(InventoryUrl, HttpMethod.Post, "/api/v1/categories", new LookupInput("M3-Benchmark-" + suffix), admin))
            { await Expect(response, 201, "benchmark category"); category = (await response.Content.ReadFromJsonAsync<LookupDto>())!.Id; }
            var seedClock = Stopwatch.StartNew();
            var (products, historicalIds) = await SeedReferenceAsync(actor);
            var dataset = new
            {
                SyntheticProducts = products.Length, SyntheticHistoricalOrders = historicalIds.Length,
                TotalProducts = Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT COUNT(*) FROM [inventory].[Products]")),
                TotalOrders = Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT COUNT(*) FROM [orders].[Orders]")),
                SetupSeconds = seedClock.Elapsed.TotalSeconds
            };
            Console.WriteLine($"Seeded {dataset.SyntheticProducts} products and {dataset.SyntheticHistoricalOrders} complete historical orders in {dataset.SetupSeconds:F1}s (not timed traffic).");
            // Refresh after fixture preparation, outside measurement; JWT expiry must not masquerade as load failure.
            admin = (await check.Login("admin", check.Identity["Seed:AdminPassword"]!)).AccessToken;
            cashier = (await check.Login("cashier", check.Identity["Seed:CashierPassword"]!)).AccessToken;
            var reads = new[]
            {
                new BenchmarkRead("product page", InventoryUrl, "/api/v1/products?pageSize=20&sort=name"),
                new BenchmarkRead("filtered products", InventoryUrl, $"/api/v1/products?pageSize=20&search=M3-Benchmark&brand={brand}&category={category}"),
                new BenchmarkRead("product detail", InventoryUrl, "/api/v1/products/" + products[500].Id),
                new BenchmarkRead("order page", OrdersUrl, "/api/v1/orders?pageSize=20"),
                new BenchmarkRead("order detail", OrdersUrl, "/api/v1/orders/" + historicalIds[5000]),
                new BenchmarkRead("payment history", OrdersUrl, "/api/v1/orders/" + historicalIds[6000] + "/history-detail"),
                new BenchmarkRead("sales aggregate", OrdersUrl, "/api/v1/reports/sales")
            };
            using (var response = await check.Call(OrdersUrl, HttpMethod.Get, reads[4].Path, token: admin))
            {
                await Expect(response, 200, "historical encrypted detail");
                var detail = (await response.Content.ReadFromJsonAsync<OrderDetailDto>())!;
                Require(detail.CustomerPhone == "+923001234567" && detail.Items.Count == 1 && detail.Order.PaidAmount == 5,
                    "Historical fixture encryption/snapshot/payment totals are invalid.");
            }
            using (var response = await check.Call(InventoryUrl, HttpMethod.Get, reads[1].Path, token: admin))
            {
                await Expect(response, 200, "filtered benchmark fixture");
                var page = (await response.Content.ReadFromJsonAsync<PageResult<ProductDto>>())!;
                Require(page.TotalCount == 1000 && page.Items.All(product => product.BrandId == brand && product.CategoryId == category),
                    "Filtered benchmark request did not select the expected fixtures.");
            }
            phase = "warm-up";
            Console.WriteLine("Warming mixed reads for 20 seconds with 20 clients...");
            var warmReads = await BenchmarkReadsAsync(reads, clients, 20);
            Require(warmReads.All(sample => sample.Status == 200), "A warm-up read failed.");
            var warmOrders = await BenchmarkCheckoutsAsync(products, clients, 20);
            Require(warmOrders.All(order => order.State == "Confirmed"), "Warm-up checkout failed.");
            var processBefore = BenchmarkProcesses();
            Console.WriteLine("Measuring mixed reads for 60 seconds with 20 clients...");
            phase = "read measurement";
            var readClock = Stopwatch.StartNew();
            var readSamples = await BenchmarkReadsAsync(reads, clients, readSeconds);
            measuredReads = readSamples;
            var readDuration = readClock.Elapsed.TotalSeconds;
            Console.WriteLine("Measuring 200 new checkouts with 20 clients (acceptance and completion separately)...");
            phase = "checkout measurement";
            var checkoutClock = Stopwatch.StartNew();
            var orders = await BenchmarkCheckoutsAsync(products, clients, checkoutCount);
            measuredOrders = orders;
            var checkoutDuration = checkoutClock.Elapsed.TotalSeconds;
            var processAfter = BenchmarkProcesses();
            phase = "correctness checks";
            var allLive = warmOrders.Concat(orders).ToArray();
            var checks = new List<string>();
            var allConfirmed = allLive.All(order => order.State == "Confirmed");
            if (allConfirmed)
            {
            foreach (var group in allLive.GroupBy(order => order.ProductId))
            {
                var stock = await ReadProductAsync(group.Key);
                Require(stock.OnHand == 1000 - group.Count() && stock.Reserved == 0, "Benchmark stock effect differs from confirmed quantity.");
            }
            checks.Add("All 220 warm-up/measured orders Confirmed; per-product stock fell once per quantity, no reservation left.");
            foreach (var order in allLive)
            {
                Require(Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb",
                    "SELECT COUNT(*) FROM [orders].[Payments] WHERE [OrderId]=@id AND [Kind]='Initial' AND [Amount]=1", order.Id)) == 1,
                    "Benchmark checkout payment missing or duplicated.");
            }
            var replay = orders[0];
            using (var response = await check.Call(OrdersUrl, HttpMethod.Post, "/api/v1/orders", replay.Input, cashier, key: replay.Key))
            {
                await Expect(response, 200, "benchmark same-key replay");
                Require((await response.Content.ReadFromJsonAsync<OrderStatusDto>())!.Id == replay.Id, "Replay created another order.");
            }
            Require((await ReadProductAsync(replay.ProductId)).OnHand == 1000 - allLive.Count(order => order.ProductId == replay.ProductId), "Replay repeated stock effect.");
            Require(Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb",
                "SELECT COUNT(*) FROM [orders].[Payments] WHERE [OrderId]=@id", replay.Id)) == 1, "Replay repeated payment effect.");
            checks.Add("Exactly one initial payment of 1 per new order; same-key replay retained order ID, stock and one payment.");
            }
            else checks.Add("Stock/payment/replay checks skipped because at least one checkout did not confirm; run is failed.");
            var readStats = readSamples.GroupBy(sample => sample.Name).Select(group => new
            {
                Endpoint = group.Key, Timing = BenchmarkStats(group.Select(sample => sample.Milliseconds)),
                Failures = group.Count(sample => sample.Status != 200), Statuses = group.GroupBy(sample => sample.Status).ToDictionary(g => g.Key, g => g.Count()),
                RequestsPerSecond = group.Count() / readDuration
            }).ToArray();
            var acceptance = BenchmarkStats(orders.Select(order => order.AcceptanceMs));
            var completion = BenchmarkStats(orders.Select(order => order.CompletionMs));
            var readTarget = readStats.All(row => row.Timing.P95Ms <= 1000 && row.Failures == 0);
            // NFR-03 gives two allowed paths: complete within 2s, or persist/return 202 within 2s.
            // Report all exceptions rather than quietly defining "normally" as a new percentile threshold.
            var missedCheckoutBudget = orders.Count(order => order.CompletionMs > 2000 && !(order.Status == 202 && order.AcceptanceMs <= 2000));
            var checkoutTarget = missedCheckoutBudget == 0 && allConfirmed;
            var sql = (string)(await ScalarAsync(check.Orders, "CZoneOrdersTestDb",
                "SELECT CONCAT(CONVERT(nvarchar(128),SERVERPROPERTY('ProductVersion')),' / ',CONVERT(nvarchar(128),SERVERPROPERTY('Edition')))"))!;
            var result = new
            {
                CapturedAtUtc = DateTimeOffset.UtcNow, Runtime = Environment.Version.ToString(), SQL = sql,
                Profile = "Development / Debug, native HTTPS apps + native SQL, local driver, instrumentation on, OTLP export and Docker off",
                Method = "Closed-loop 20 logical clients sharing pooled HTTP transport; one seeded Admin for reads, one Cashier for writes. No think time. Full response bodies. Nearest-rank percentiles. Historical fixtures seeded before timing; new checkout writes only through APIs. Images/exports excluded.",
                Dataset = dataset, Clients = clients, WarmupReadSeconds = 20, WarmupCheckouts = warmOrders.Length,
                OrdersAtReadStart = dataset.TotalOrders + warmOrders.Length, OrdersAtCheckoutEnd = dataset.TotalOrders + allLive.Length,
                ReadDurationSeconds = readDuration, ReadRequestsPerSecond = readSamples.Length / readDuration, Reads = readStats,
                CheckoutDurationSeconds = checkoutDuration, CheckoutsPerSecond = orders.Length / checkoutDuration,
                Acceptance = acceptance, Completion = completion, CheckoutStatuses = orders.GroupBy(order => order.Status).ToDictionary(g => g.Key, g => g.Count()),
                AcceptedOver2Seconds = orders.Count(order => order.AcceptanceMs > 2000), CompletedOver2Seconds = orders.Count(order => order.CompletionMs > 2000),
                CheckoutFailures = orders.Count(order => order.State != "Confirmed"),
                CompletionMethod = "Client observes Confirmed; 100ms polling after 201/202, up to 60 seconds. Includes polling interval; not a server-span duration. A read precedes each checkout but is excluded from acceptance/completion clocks.",
                NFR02Pass = readTarget, NFR03Pass = checkoutTarget, CheckoutBudgetExceptions = missedCheckoutBudget, Correctness = checks,
                ProcessesBeforeMeasurement = processBefore, ProcessesAfterMeasurement = processAfter,
                CheckoutSamples = orders.Select(order => new { order.AcceptanceMs, order.CompletionMs, order.Status, order.State })
            };
            await File.WriteAllTextAsync(Path.Combine(evidence, "result.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions(Json) { WriteIndented = true }));
            foreach (var row in readStats) Console.WriteLine($"READ {row.Endpoint}: n={row.Timing.Count}, p50={row.Timing.P50Ms:F2}ms p95={row.Timing.P95Ms:F2}ms failures={row.Failures}");
            Console.WriteLine($"CHECKOUT: acceptance p95={acceptance.P95Ms:F2}ms; completion p95={completion.P95Ms:F2}ms; {orders.Length / checkoutDuration:F2}/s; over2s accepted={result.AcceptedOver2Seconds}, completed={result.CompletedOver2Seconds}");
            phase = "budget assessment";
            Require(readTarget && checkoutTarget, "Reference benchmark missed NFR-02 or the NFR-03 budget; actual results saved, not relabelled as success.");
            Pass("reference benchmark budgets and stock/payment/replay checks; evidence saved without credentials/customer data");
        }
        catch (Exception exception)
        {
            // Preserve safe partial evidence on an interrupted/failed run, without SQL messages, payloads or tokens.
            await File.WriteAllTextAsync(Path.Combine(evidence, "failure.json"), JsonSerializer.Serialize(new
            {
                CapturedAtUtc = DateTimeOffset.UtcNow, Phase = phase, ErrorType = exception.GetType().Name,
                Reads = measuredReads.GroupBy(sample => sample.Name).Select(group => new
                    { Endpoint = group.Key, Timing = BenchmarkStats(group.Select(sample => sample.Milliseconds)), Failures = group.Count(sample => sample.Status != 200) }),
                CompletedCheckoutSamples = measuredOrders.Length
            }, new JsonSerializerOptions(Json) { WriteIndented = true }));
            throw;
        }
        finally
        {
            await CleanupAsync();
            await VerifyReferenceCleanupAsync();
        }
    }

    public async Task VerifyReferenceCleanupAsync()
    {
        var remainingProducts = Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb",
            "SELECT COUNT(*) FROM [inventory].[Products] WHERE [NormalizedSku] LIKE 'M3-%'"));
        var remainingLookups = Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb",
            "SELECT (SELECT COUNT(*) FROM [inventory].[Brands] WHERE [NormalizedName] LIKE 'M3-%') + (SELECT COUNT(*) FROM [inventory].[Categories] WHERE [NormalizedName] LIKE 'M3-%')"));
        var remainingOrders = Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb",
            "SELECT COUNT(*) FROM [orders].[Orders] WHERE [CustomerName] LIKE 'M3-%'"));
        var totals = new
        {
            Products = Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT COUNT(*) FROM [inventory].[Products]")),
            Reservations = Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT COUNT(*) FROM [inventory].[Reservations]")),
            ActiveReservations = Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT COUNT(*) FROM [inventory].[Reservations] WHERE [State]='Active'")),
            ReservationItems = Convert.ToInt32(await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT COUNT(*) FROM [inventory].[ReservationItems]")),
            NewestReservationUtc = await ScalarAsync(check.Inventory, "CZoneInventoryTestDb", "SELECT MAX([CreatedAtUtc]) FROM [inventory].[Reservations]"),
            Orders = Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT COUNT(*) FROM [orders].[Orders]")),
            Payments = Convert.ToInt32(await ScalarAsync(check.Orders, "CZoneOrdersTestDb", "SELECT COUNT(*) FROM [orders].[Payments]"))
        };
        Directory.CreateDirectory(".local/benchmark-evidence");
        await File.WriteAllTextAsync(".local/benchmark-evidence/cleanup.json", JsonSerializer.Serialize(new
        {
            CapturedAtUtc = DateTimeOffset.UtcNow, RemainingM3Products = remainingProducts,
            RemainingM3Lookups = remainingLookups, RemainingM3Orders = remainingOrders, Totals = totals
        }, new JsonSerializerOptions(Json) { WriteIndented = true }));
        Require(remainingProducts == 0 && remainingLookups == 0 && remainingOrders == 0, "Benchmark fixtures remain after cleanup.");
        Pass($"benchmark fixture cleanup: M3 products/lookups/orders=0; test totals products={totals.Products}, reservations={totals.Reservations}, orders={totals.Orders}, payments={totals.Payments}");
    }

    private sealed record BenchmarkTiming(int Count, double P50Ms, double P95Ms, double MaxMs);
    private static BenchmarkTiming BenchmarkStats(IEnumerable<double> times)
    {
        var sorted = times.Order().ToArray();
        Require(sorted.Length > 0, "Benchmark produced no timing samples.");
        return new(sorted.Length, sorted[(int)Math.Ceiling(sorted.Length * .5) - 1], sorted[(int)Math.Ceiling(sorted.Length * .95) - 1], sorted[^1]);
    }
    private async Task<BenchmarkSample[]> BenchmarkReadsAsync(BenchmarkRead[] reads, int clients, int seconds)
    {
        var samples = new ConcurrentBag<BenchmarkSample>();
        var clock = Stopwatch.StartNew();
        await Task.WhenAll(Enumerable.Range(0, clients).Select(async client =>
        {
            var index = client;
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                var read = reads[index++ % reads.Length];
                var timer = Stopwatch.StartNew();
                var status = 0;
                try
                {
                    using var response = await check.Call(read.BaseUrl, HttpMethod.Get, read.Path, token: admin);
                    status = (int)response.StatusCode; // Call buffers the full body with HttpClient's default completion mode.
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
                samples.Add(new(read.Name, timer.Elapsed.TotalMilliseconds, status));
            }
        }));
        return samples.ToArray();
    }
    private async Task<BenchmarkCheckout[]> BenchmarkCheckoutsAsync(ProductDto[] products, int clients, int count)
    {
        var results = new ConcurrentBag<BenchmarkCheckout>();
        var next = -1;
        await Task.WhenAll(Enumerable.Range(0, clients).Select(async _ =>
        {
            int index;
            while ((index = Interlocked.Increment(ref next)) < count)
            {
                var product = products[index];
                using (var read = await check.Call(InventoryUrl, HttpMethod.Get, "/api/v1/products/" + product.Id, token: cashier))
                    await Expect(read, 200, "checkout client preceding read");
                var input = Request(product, paid: 1) with { CustomerName = "M3-Benchmark-" + suffix };
                var key = Guid.NewGuid();
                var clock = Stopwatch.StartNew();
                var acceptance = 0d;
                var httpStatus = 0;
                var id = Guid.Empty;
                var state = "TransportFailure";
                try
                {
                    using var response = await check.Call(OrdersUrl, HttpMethod.Post, "/api/v1/orders", input, cashier, key: key);
                    acceptance = clock.Elapsed.TotalMilliseconds;
                    httpStatus = (int)response.StatusCode;
                    if (httpStatus is 201 or 202)
                    {
                        var status = (await response.Content.ReadFromJsonAsync<OrderStatusDto>())!;
                        id = status.Id;
                        while (status.State is "Pending" or "Confirming" && clock.Elapsed.TotalSeconds < 60)
                        {
                            await Task.Delay(100);
                            status = await StatusAsync(status.Id);
                        }
                        state = status.State;
                    }
                    else state = "HTTPFailure";
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) { }
                if (acceptance == 0) acceptance = clock.Elapsed.TotalMilliseconds;
                results.Add(new(id, product.Id, key, input, acceptance, clock.Elapsed.TotalMilliseconds, httpStatus, state));
            }
        }));
        return results.ToArray();
    }
    private static object[] BenchmarkProcesses()
    {
        using var state = JsonDocument.Parse(File.ReadAllText(".local/test-processes.json"));
        var processes = new List<object>();
        foreach (var entry in state.RootElement.EnumerateArray())
        {
            using var process = Process.GetProcessById(entry.GetProperty("Pid").GetInt32());
            processes.Add(new { Name = entry.GetProperty("Name").GetString(), CPUSeconds = process.TotalProcessorTime.TotalSeconds,
                WorkingSetMiB = process.WorkingSet64 / 1048576d, PrivateMiB = process.PrivateMemorySize64 / 1048576d });
        }
        foreach (var process in Process.GetProcessesByName("sqlservr"))
        {
            using (process)
            {
                // Access to the SQL service CPU counter may be denied to a normal Windows user.
                double? cpu = null;
                try { cpu = process.TotalProcessorTime.TotalSeconds; } catch (System.ComponentModel.Win32Exception) { }
                processes.Add(new { Name = "sqlservr", CPUSeconds = cpu, WorkingSetMiB = process.WorkingSet64 / 1048576d, PrivateMiB = process.PrivateMemorySize64 / 1048576d });
            }
        }
        return processes.ToArray();
    }

    private async Task<(ProductDto[] Products, Guid[] Orders)> SeedReferenceAsync(Guid actor)
    {
        var products = new ProductDto[1000];
        using var table = new DataTable();
        foreach (var column in new[] { ("Id", typeof(Guid)), ("Sku", typeof(string)), ("NormalizedSku", typeof(string)),
            ("Name", typeof(string)), ("BrandId", typeof(Guid)), ("CategoryId", typeof(Guid)), ("UnitPrice", typeof(decimal)),
            ("OnHand", typeof(int)), ("Reserved", typeof(int)), ("ReorderThreshold", typeof(int)), ("IsActive", typeof(bool)) })
            table.Columns.Add(column.Item1, column.Item2);
        for (var index = 0; index < products.Length; index++)
        {
            var id = Guid.NewGuid(); var sku = $"M3-BENCH-{suffix}-{index:D4}"; var name = $"M3-Benchmark product {index:D4}";
            products[index] = new(id, sku, name, null, brand, "Benchmark", category, "Benchmark", 10, 1000, 0, 1000, 5, true, true, false, "");
            table.Rows.Add(id, sku, sku.ToUpperInvariant(), name, brand, category, 10m, 1000, 0, 5, true);
        }
        await using (var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb"))
        {
            using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, null) { DestinationTableName = "[inventory].[Products]" };
            foreach (DataColumn column in table.Columns) bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
            await bulk.WriteToServerAsync(table);
        }
        await using var guard = await check.OpenDatabase(check.Orders, "CZoneOrdersTestDb");
        await using var database = new OrdersDbContext(new DbContextOptionsBuilder<OrdersDbContext>().UseSqlServer(guard).Options);
        using var phones = new PhoneCipher(check.Orders);
        var ids = new Guid[10000];
        var now = DateTimeOffset.UtcNow;
        for (var index = 0; index < ids.Length; index++)
        {
            var product = products[index % products.Length];
            var input = CheckoutRules.Normalize(Request(product, paid: 5) with { CustomerName = "M3-Benchmark-" + suffix });
            var occurred = now.AddDays(-(index % 60)).AddSeconds(-index);
            var order = new Order { OrderNumber = "M3-B-" + Guid.NewGuid().ToString("N"), CreatedByUserId = actor,
                IdempotencyKey = Guid.NewGuid(), RequestFingerprint = CheckoutRules.Fingerprint(input), CustomerName = input.CustomerName,
                CartJson = JsonSerializer.Serialize(input.Items), State = "Confirmed", Intent = "Done", Subtotal = 10, GrandTotal = 10,
                PaidAmount = 5, InitialPaidAmount = 5, ExpectedGrandTotal = 10, CreatedAtUtc = occurred, ConfirmedAtUtc = occurred,
                NextAttemptAtUtc = occurred, Items = [new() { ProductId = product.Id, Sku = product.Sku, Name = product.Name, Quantity = 1, UnitPrice = 10, LineTotal = 10 }] };
            phones.Encrypt(order, input.CustomerPhone);
            ids[index] = order.Id;
            database.Orders.Add(order);
            database.Payments.Add(new() { OrderId = order.Id, IdempotencyKey = Guid.NewGuid(), Amount = 5, RecordedByUserId = actor, OccurredAtUtc = occurred });
            if ((index + 1) % 500 == 0) { await database.SaveChangesAsync(); database.ChangeTracker.Clear(); }
        }
        // Closed historical reservations: ten quantities per product already sold; current OnHand=1000.
        // Use only Inventory's own schema and IDs built in memory, never a cross-service SQL join.
        using var reservations = new DataTable();
        reservations.Columns.Add("OrderId", typeof(Guid)); reservations.Columns.Add("State", typeof(string));
        reservations.Columns.Add("CreatedAtUtc", typeof(DateTimeOffset)); reservations.Columns.Add("TerminalAtUtc", typeof(DateTimeOffset));
        using var lines = new DataTable();
        lines.Columns.Add("OrderId", typeof(Guid)); lines.Columns.Add("ProductId", typeof(Guid)); lines.Columns.Add("Quantity", typeof(int));
        lines.Columns.Add("Sku", typeof(string)); lines.Columns.Add("Name", typeof(string)); lines.Columns.Add("UnitPrice", typeof(decimal));
        for (var index = 0; index < ids.Length; index++)
        {
            var product = products[index % products.Length]; var occurred = now.AddDays(-(index % 60)).AddSeconds(-index);
            reservations.Rows.Add(ids[index], "Committed", occurred, occurred);
            lines.Rows.Add(ids[index], product.Id, 1, product.Sku, product.Name, 10m);
        }
        await using (var connection = await check.OpenDatabase(check.Inventory, "CZoneInventoryTestDb"))
        foreach (var fixture in new[] { ("Reservations", reservations), ("ReservationItems", lines) })
        {
            using var bulk = new SqlBulkCopy(connection, SqlBulkCopyOptions.CheckConstraints, null) { DestinationTableName = "[inventory].[" + fixture.Item1 + "]" };
            foreach (DataColumn column in fixture.Item2.Columns) bulk.ColumnMappings.Add(column.ColumnName, column.ColumnName);
            await bulk.WriteToServerAsync(fixture.Item2);
        }
        return (products, ids);
    }
}
