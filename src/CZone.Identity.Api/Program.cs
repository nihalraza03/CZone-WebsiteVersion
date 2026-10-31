using CZone.Hosting;
using CZone.Identity.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using CZone.Identity.Api.Services;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
builder.AddCZoneHosting();
builder.AddCZoneApi();
builder.Services.AddDbContext<IdentityDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Database") ?? throw new InvalidOperationException("Missing Identity database configuration."),
    sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "infra")));
builder.Services.AddIdentityCore<StaffUser>(options =>
{
    options.Password.RequiredLength = 12;
    options.User.RequireUniqueEmail = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<IdentityDbContext>().AddDefaultTokenProviders();
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan =
    Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE") == "true" ? TimeSpan.FromSeconds(5) : TimeSpan.FromMinutes(15));
if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("This local profile uses Windows DPAPI for persistent protection keys.");
builder.Services.AddDataProtection().SetApplicationName("CZone.Identity")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Configuration["LocalProfile:DataRoot"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZone"), "Identity", "protection-keys")))
    .ProtectKeysWithDpapi();
builder.Services.AddSingleton<TokenIssuer>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<DevelopmentResetMail>();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck<IdentityDbContext>>("database", tags: ["ready"]);
var app = builder.Build();
if (args.Contains("--seed"))
{
    if (!app.Environment.IsDevelopment()) throw new InvalidOperationException("Demo seeds require Development environment.");
    await DevelopmentSeeder.RunAsync(app.Services, app.Configuration);
    return;
}
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCZoneHosting();
// Force validation of the configured private signing key at startup, without generating replacements.
_ = app.Services.GetRequiredService<TokenIssuer>();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
if (app.Environment.IsDevelopment()) app.MapOpenApi().AllowAnonymous();
app.Run();
