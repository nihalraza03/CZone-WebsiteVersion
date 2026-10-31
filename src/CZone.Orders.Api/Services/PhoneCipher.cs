using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CZone.Hosting;
using CZone.Orders.Api.Data;

namespace CZone.Orders.Api.Services;

public sealed class PhoneCipher : IDisposable
{
    private readonly Dictionary<string, byte[]> keys = [];
    private readonly string active;
    public PhoneCipher(IConfiguration configuration)
    {
        if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("The local key profile requires Windows DPAPI.");
        var path = configuration["Encryption:KeyFile"] ?? throw new InvalidOperationException("Initialize the persistent phone key before starting Orders.");
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        active = file.RootElement.GetProperty("activeKeyId").GetString()!;
        foreach (var item in file.RootElement.GetProperty("keys").EnumerateArray())
        {
            var raw = ProtectedData.Unprotect(Convert.FromBase64String(item.GetProperty("protectedKey").GetString()!),
                Encoding.UTF8.GetBytes("CZone.PhoneKeys.v1"), DataProtectionScope.CurrentUser);
            if (raw.Length != 32) throw new InvalidOperationException("The phone key must contain 256 bits.");
            keys.Add(item.GetProperty("id").GetString()!, raw);
        }
        if (!keys.ContainsKey(active)) throw new InvalidOperationException("The active phone key is missing. Restore it; do not regenerate it.");
    }
    private static byte[] Aad(Order order) => Encoding.UTF8.GetBytes($"CZone.Phone|{order.Id:D}|{order.PhoneFormatVersion}|{order.PhoneKeyId}");
    public void Encrypt(Order order, string phone)
    {
        order.PhoneFormatVersion = 1; order.PhoneKeyId = active;
        order.PhoneNonce = RandomNumberGenerator.GetBytes(12); order.PhoneTag = new byte[16];
        var plaintext = Encoding.UTF8.GetBytes(phone); order.PhoneCiphertext = new byte[plaintext.Length];
        try
        {
            using var aes = new AesGcm(keys[active], 16);
            aes.Encrypt(order.PhoneNonce, plaintext, order.PhoneCiphertext, order.PhoneTag, Aad(order));
            order.MaskedPhone = "+92••••••" + phone[^4..];
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }
    public string Decrypt(Order order)
    {
        var plaintext = new byte[order.PhoneCiphertext.Length];
        try
        {
            if (order.PhoneFormatVersion != 1 || !keys.TryGetValue(order.PhoneKeyId, out var key)) throw new CryptographicException();
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(order.PhoneNonce, order.PhoneCiphertext, order.PhoneTag, plaintext, Aad(order));
            return Encoding.UTF8.GetString(plaintext);
        }
        catch (Exception exception) when (exception is CryptographicException or ArgumentException)
        { throw new ApiFault(503, "ENCRYPTED_DATA_UNAVAILABLE", "The protected phone data could not be read securely."); }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }
    public void Dispose() { foreach (var key in keys.Values) CryptographicOperations.ZeroMemory(key); }
}
