using CZone.Hosting;
using CZone.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
builder.AddCZoneHosting();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
});
builder.Services.AddHttpClient<ServiceStatusClient>(client => client.Timeout = TimeSpan.FromSeconds(3));
builder.Services.AddHttpClient<MonitoringClient>(client => client.Timeout = TimeSpan.FromSeconds(3));
builder.Services.AddHttpClient<CZoneApiClient>(client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ServerTicketStore>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE") == "true" ? "__Host-CZone.TestsSession" : "__Host-CZone.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.LoginPath = "/Account/SignIn";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.SlidingExpiration = false;
});
builder.Services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
    .Configure<ServerTicketStore>((options, store) => options.SessionStore = store);
builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddAntiforgery(options => { options.Cookie.Name = Environment.GetEnvironmentVariable("CZONE_TEST_PROFILE") == "true" ? "__Host-CZone.TestsAntiforgery" : "__Host-CZone.Antiforgery"; options.Cookie.SecurePolicy = CookieSecurePolicy.Always; options.Cookie.SameSite = SameSiteMode.Strict; });
if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("This local profile uses Windows DPAPI.");
builder.Services.AddDataProtection().SetApplicationName("CZone.Web")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Configuration["LocalProfile:DataRoot"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZone"), "Web", "protection-keys")))
    .ProtectKeysWithDpapi();

var app = builder.Build();
app.UseExceptionHandler("/Home/Error");
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseCZoneHosting();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}").WithStaticAssets();
app.Run();
