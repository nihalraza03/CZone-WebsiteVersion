using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using CZone.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace CZone.Identity.Api.Services;

public sealed class TokenIssuer : IDisposable
{
    private readonly X509Certificate2 certificate;
    private readonly string issuer;
    private readonly string audience;
    public TokenIssuer(IConfiguration configuration)
    {
        issuer = configuration["Jwt:Issuer"] ?? "https://localhost:7101";
        audience = configuration["Jwt:Audience"] ?? "czone-api";
        var thumbprint = configuration["Signing:CertificateThumbprint"]
            ?? throw new InvalidOperationException("Missing Identity signing certificate configuration.");
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        certificate = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false)
            .OfType<X509Certificate2>().SingleOrDefault()
            ?? throw new InvalidOperationException("Identity signing key is missing. Restore it; do not regenerate automatically.");
        if (!certificate.HasPrivateKey || certificate.NotAfter.ToUniversalTime() <= DateTime.UtcNow)
            throw new InvalidOperationException("Identity signing key is unavailable or expired.");
        using var validationCertificate = X509CertificateLoader.LoadCertificateFromFile(configuration["Jwt:ValidationCertificatePath"]
            ?? throw new InvalidOperationException("Missing JWT public certificate."));
        if (validationCertificate.Thumbprint != certificate.Thumbprint)
            throw new InvalidOperationException("The configured signing and validation certificates do not match.");
    }

    public AccessTokenResponse Issue(StaffProfile user) => Create(user.Id.ToString(), "user", user.Roles, user);
    public AccessTokenResponse IssueMachine() => Create("czone-orders", "service", [], null);

    private AccessTokenResponse Create(string subject, string kind, IReadOnlyList<string> roles, StaffProfile? profile)
    {
        var now = DateTimeOffset.UtcNow;
        var expires = now.AddMinutes(10);
        var claims = new List<Claim>
        {
            new("sub", subject), new("jti", Guid.NewGuid().ToString()), new("token_kind", kind),
            new("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };
        claims.AddRange(roles.Select(role => new Claim("role", role)));
        if (kind == "service") claims.Add(new Claim("scope", "inventory.reservations"));
        var token = new JwtSecurityToken(issuer, audience, claims, now.UtcDateTime, expires.UtcDateTime,
            new SigningCredentials(new X509SecurityKey(certificate), SecurityAlgorithms.RsaSha256));
        return new AccessTokenResponse(new JwtSecurityTokenHandler().WriteToken(token), expires, profile);
    }
    public void Dispose() => certificate.Dispose();
}
