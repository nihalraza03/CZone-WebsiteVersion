using CZone.Hosting;
using CZone.Orders.Api.Data;
using Microsoft.EntityFrameworkCore;
using CZone.Orders.Api.Services;
using CZone.Contracts;

var builder = WebApplication.CreateBuilder(args);
builder.AddCZoneHosting();
builder.AddCZoneApi();
builder.Services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Missing Orders database configuration."),
    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "infra")));
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck<OrdersDbContext>>("database", tags: ["ready"]);
builder.Services.AddSingleton<PhoneCipher>();
builder.Services.AddHttpClient("workflow", client => client.Timeout = TimeSpan.FromSeconds(3));
builder.Services.AddSingleton<InventoryClient>();
builder.Services.AddScoped<CheckoutService>();
builder.Services.AddScoped<OrderHistoryService>();
builder.Services.AddScoped<SalesReports>();
builder.Services.AddScoped<OrderWorkflow>();
builder.Services.AddHostedService<CheckoutWorker>();
builder.Services.AddAuthorization(options => options.AddPolicy("sales-staff", policy => policy.RequireAuthenticatedUser()
    .RequireClaim("token_kind", "user").RequireRole(StaffRoles.Admin, StaffRoles.Cashier)));
var app = builder.Build();
_ = app.Services.GetRequiredService<PhoneCipher>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCZoneHosting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
if (app.Environment.IsDevelopment()) app.MapOpenApi().AllowAnonymous();
app.Run();
