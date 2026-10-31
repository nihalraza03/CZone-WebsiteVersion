using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace CZone.Web.Services;

// Tokens and full tickets remain in this single-instance server cache, never in the browser cookie.
public sealed class ServerTicketStore(IMemoryCache cache) : ITicketStore
{
    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        Save(key, ticket);
        return Task.FromResult(key);
    }
    public Task RenewAsync(string key, AuthenticationTicket ticket) { Save(key, ticket); return Task.CompletedTask; }
    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        // Deserialize per request so concurrent requests do not share a mutable principal/ticket.
        var value = cache.Get<byte[]>(key);
        return Task.FromResult(value is null ? null : TicketSerializer.Default.Deserialize(value));
    }
    public Task RemoveAsync(string key) { cache.Remove(key); return Task.CompletedTask; }
    private void Save(string key, AuthenticationTicket ticket) => cache.Set(key, TicketSerializer.Default.Serialize(ticket),
        new MemoryCacheEntryOptions { AbsoluteExpiration = ticket.Properties.ExpiresUtc ?? throw new InvalidOperationException("Session expiry is required.") });
}
