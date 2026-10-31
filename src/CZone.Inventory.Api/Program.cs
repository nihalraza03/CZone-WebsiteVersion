using CZone.Hosting;
using CZone.Inventory.Api.Data;
using Microsoft.EntityFrameworkCore;
using CZone.Inventory.Api.Services;

var builder = WebApplication.CreateBuilder(args);
builder.AddCZoneHosting();
builder.AddCZoneApi();
builder.Services.AddDbContext<InventoryDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Missing Inventory database configuration."),
    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "infra")));
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck<InventoryDbContext>>("database", tags: ["ready"]);
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<ReservationService>();
builder.Services.AddHostedService<ReservationExpiryWorker>();
builder.Services.AddScoped<ProductImages>();
builder.Services.AddHostedService<AbandonedImageCleanup>();
var app = builder.Build();
if (args.Contains("--seed"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Demo seeds require Development environment.");
    using var scope = app.Services.CreateScope();
    await DevelopmentSeeder.RunAsync(scope.ServiceProvider.GetRequiredService<InventoryDbContext>());
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCZoneHosting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
if (app.Environment.IsDevelopment()) app.MapOpenApi().AllowAnonymous();
app.Run();
