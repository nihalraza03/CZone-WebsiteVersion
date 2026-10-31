using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using CZone.Contracts;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;
using Microsoft.IdentityModel.JsonWebTokens;
using System.IdentityModel.Tokens.Jwt;
using OpenTelemetry.Trace;

namespace CZone.Hosting;

public static class ApiSecurity
{
    public const string Staff = "staff";
    public const string Admin = "admin";
    public const string CatalogEditor = "catalog-editor";
    public const string Reservations = "orders-reservations";

    public static void AddCZoneApi(this WebApplicationBuilder builder)
    {
        if (string.Equals(Environment.GetEnvironmentVariable("OTEL_DOTNET_EXPERIMENTAL_SQLCLIENT_ENABLE_TRACE_DB_QUERY_PARAMETERS"), "true", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("SQL parameter capture must remain disabled for CZone.");
        builder.Services.AddOpenTelemetry().WithTracing(traces => traces.AddSqlClientInstrumentation(options =>
        {
            options.RecordException = false;
        }));
        builder.Services.AddOpenApi(options => options.AddDocumentTransformer<CZoneOpenApi>());
        builder.Services.AddControllers(options => options.Filters.Add<ApiExceptionFilter>()).ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = context => new BadRequestObjectResult(new ValidationProblemDetails(context.ModelState)
            {
                Status = 400, Title = "Some fields need attention.",
                Extensions = { ["code"] = "VALIDATION_FAILED", ["traceId"] = System.Diagnostics.Activity.Current?.TraceId.ToString() }
            });
        });
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            var publicPath = builder.Configuration["Jwt:ValidationCertificatePath"]
                ?? throw new InvalidOperationException("Missing JWT public certificate. Run Initialize-LocalSecrets.ps1.");
            var certificate = X509CertificateLoader.LoadCertificateFromFile(publicPath);
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true, IssuerSigningKey = new X509SecurityKey(certificate),
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidTypes = ["JWT"],
                ValidateIssuer = true, ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "https://localhost:7101",
                ValidateAudience = true, ValidAudience = builder.Configuration["Jwt:Audience"] ?? "czone-api",
                ValidateLifetime = true, RequireExpirationTime = true, RequireSignedTokens = true,
                ClockSkew = TimeSpan.FromSeconds(30), NameClaimType = "sub", RoleClaimType = "role"
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = context =>
                {
                    var user = context.Principal!;
                    var kind = user.FindFirstValue("token_kind");
                    var subject = user.FindFirstValue("sub");
                    var keyId = context.SecurityToken is JsonWebToken jwt ? jwt.Kid : (context.SecurityToken as JwtSecurityToken)?.Header.Kid;
                    if (keyId != certificate.Thumbprint || !Guid.TryParse(user.FindFirstValue("jti"), out _) ||
                        (kind == "user" && (!Guid.TryParse(subject, out _) || !user.FindAll("role").Any() || user.FindAll("role").Any(role => !StaffRoles.All.Contains(role.Value)))) ||
                        (kind == "service" && (subject != "czone-orders" || user.FindAll("role").Any())) ||
                        kind is not ("user" or "service"))
                        context.Fail("Token claims are invalid.");
                    return Task.CompletedTask;
                }
            };
        });
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(Staff, policy => policy.RequireAuthenticatedUser().RequireClaim("token_kind", "user"));
            options.AddPolicy(Admin, policy => policy.RequireAuthenticatedUser().RequireClaim("token_kind", "user").RequireRole(StaffRoles.Admin));
            options.AddPolicy(CatalogEditor, policy => policy.RequireAuthenticatedUser().RequireClaim("token_kind", "user").RequireRole(StaffRoles.Admin, StaffRoles.InventoryManager));
            options.AddPolicy(Reservations, policy => policy.RequireAuthenticatedUser().RequireClaim("token_kind", "service").RequireClaim("sub", "czone-orders").RequireClaim("scope", "inventory.reservations"));
        });
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
                { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            options.AddPolicy("image-uploads", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirstValue("sub") ?? "anonymous", _ => new FixedWindowRateLimiterOptions
                { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
    }
}
