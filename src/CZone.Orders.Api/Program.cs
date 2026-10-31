using CZone.Hosting;
using CZone.Orders.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddCZoneHosting(businessApi: true);
builder.AddCZoneApi();
builder.Services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Missing Orders database configuration."),
    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "infra")));
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck<OrdersDbContext>>("database", tags: ["ready"]);
var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCZoneHosting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
if (app.Environment.IsDevelopment()) app.MapOpenApi().AllowAnonymous();
app.Run();
