using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Runtime.Versioning;

namespace CZone.KeyRecovery;

// Owner recovery utility only. Neither runtime applications nor normal setup reference this assembly.
[SupportedOSPlatform("windows")]
public static class PortableKeys
{
    private static readonly byte[] Magic = "CZONE-KEYS-V1\0\0\0"u8.ToArray();
    private static readonly byte[] FullMagic = "CZONE-KEYS-V2\0\0\0"u8.ToArray();
    private static readonly byte[] PhoneEntropy = "CZone.PhoneKeys.v1"u8.ToArray();
    private const int Iterations = 600_000, MaxPayloadBytes = 1_048_576, AadLength = 60, HeaderLength = 76;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true
    };
    private sealed record Key(string Id, byte[] Raw);
    private sealed record Payload(int Format, string Profile, string ActiveKeyId, Key[] Keys, byte[] SigningPfx, byte[] ValidationCertificate, RecoveryExtras? Extras = null);

    public static void Export(string profile, string phoneKeyFile, X509Certificate2 signer, byte[] validationCertificate,
        byte[] password, string destination, RecoveryExtras? extras = null)
    {
        RequireWindows();
        ValidatePassword(password);
        ValidateProfile(profile);
        extras?.Validate();
        if (File.Exists(destination) || Directory.Exists(destination)) throw new IOException("Output already exists.");
        var bytes = ReadBounded(phoneKeyFile);
        var keys = new List<Key>();
        byte[]? clear = null, derived = null, pfx = null;
        try
        {
            // Windows PowerShell's UTF-8 writer can prefix the existing phone ring with a BOM.
            using var source = JsonDocument.Parse(bytes.AsMemory(bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? 3 : 0));
            var active = source.RootElement.GetProperty("activeKeyId").GetString()!;
            var entries = source.RootElement.GetProperty("keys");
            if (entries.GetArrayLength() is < 1 or > 1000) throw new InvalidDataException("Invalid phone ring.");
            foreach (var item in entries.EnumerateArray())
            {
                var id = item.GetProperty("id").GetString()!;
                var raw = ProtectedData.Unprotect(item.GetProperty("protectedKey").GetBytesFromBase64(), PhoneEntropy, DataProtectionScope.CurrentUser);
                keys.Add(new(id, raw));
            }
            ValidateKeys(active, keys.ToArray());
            using var validator = X509CertificateLoader.LoadCertificate(validationCertificate);
            if (!signer.HasPrivateKey || !signer.RawData.AsSpan().SequenceEqual(validator.RawData) || signer.GetKeyAlgorithm() != "1.2.840.113549.1.1.1")
                throw new InvalidDataException("Signing/validation material mismatch.");
            using (var privateKey = signer.GetRSAPrivateKey())
                if (privateKey is null || privateKey.KeySize < 2048) throw new InvalidDataException("RSA signing key is too small.");
            // PFX is password-encrypted as well as being inside the authenticated encrypted bundle.
            pfx = signer.Export(X509ContentType.Pfx, Encoding.UTF8.GetString(password));
            clear = JsonSerializer.SerializeToUtf8Bytes(new Payload(extras is null ? 1 : 2, profile, active, keys.ToArray(), pfx, validationCertificate, extras), Json);
            if (clear.Length > MaxPayloadBytes) throw new InvalidDataException("Recovery payload too large.");
            var output = new byte[HeaderLength + clear.Length];
            (extras is null ? Magic : FullMagic).CopyTo(output, 0);
            RandomNumberGenerator.Fill(output.AsSpan(16, 32));
            RandomNumberGenerator.Fill(output.AsSpan(48, 12));
            derived = Rfc2898DeriveBytes.Pbkdf2(password, output.AsSpan(16, 32), Iterations, HashAlgorithmName.SHA256, 32);
            using var aes = new AesGcm(derived, 16);
            aes.Encrypt(output.AsSpan(48, 12), clear, output.AsSpan(HeaderLength), output.AsSpan(AadLength, 16), output.AsSpan(0, AadLength));
            WriteNewFile(destination, output);
        }
        finally
        {
            foreach (var key in keys) CryptographicOperations.ZeroMemory(key.Raw);
            if (clear is not null) CryptographicOperations.ZeroMemory(clear);
            if (derived is not null) CryptographicOperations.ZeroMemory(derived);
            if (pfx is not null) CryptographicOperations.ZeroMemory(pfx);
        }
    }

    public static string RestoreToNewDirectory(string bundleFile, byte[] password, string destination)
    {
        RequireWindows();
        ValidatePassword(password);
        destination = Path.GetFullPath(destination);
        if (Directory.Exists(destination) || File.Exists(destination)) throw new IOException("Destination already exists.");
        var input = ReadBounded(bundleFile, MaxPayloadBytes + HeaderLength);
        if (input.Length <= HeaderLength) throw new InvalidDataException("Unsupported recovery format.");
        var version = input.AsSpan(0, 16).SequenceEqual(Magic) ? 1 : input.AsSpan(0, 16).SequenceEqual(FullMagic) ? 2 : 0;
        if (version == 0) throw new InvalidDataException("Unsupported recovery format.");
        var clear = new byte[input.Length - HeaderLength];
        var derived = Rfc2898DeriveBytes.Pbkdf2(password, input.AsSpan(16, 32), Iterations, HashAlgorithmName.SHA256, 32);
        Payload? payload = null;
        string? staging = null;
        try
        {
            using (var aes = new AesGcm(derived, 16))
                aes.Decrypt(input.AsSpan(48, 12), input.AsSpan(HeaderLength), input.AsSpan(AadLength, 16), clear, input.AsSpan(0, AadLength));
            payload = JsonSerializer.Deserialize<Payload>(clear, Json) ?? throw new InvalidDataException("Missing payload.");
            if (payload.Format != version || (version == 1 && payload.Extras is not null) || (version == 2 && payload.Extras is null)) throw new InvalidDataException("Unsupported payload version.");
            payload.Extras?.Validate();
            ValidateProfile(payload.Profile);
            ValidateKeys(payload.ActiveKeyId, payload.Keys);
            using var signer = X509CertificateLoader.LoadPkcs12(payload.SigningPfx, Encoding.UTF8.GetString(password), X509KeyStorageFlags.EphemeralKeySet);
            using var validator = X509CertificateLoader.LoadCertificate(payload.ValidationCertificate);
            if (!signer.HasPrivateKey || !signer.RawData.AsSpan().SequenceEqual(validator.RawData)) throw new InvalidDataException("Recovered certificate mismatch.");
            using var privateKey = signer.GetRSAPrivateKey() ?? throw new InvalidDataException("RSA signing key required.");
            using var publicKey = validator.GetRSAPublicKey() ?? throw new InvalidDataException("RSA validation key required.");
            if (privateKey.KeySize < 2048) throw new InvalidDataException("RSA key is too small.");
            var challenge = RandomNumberGenerator.GetBytes(32);
            if (!publicKey.VerifyData(challenge, privateKey.SignData(challenge, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                throw new InvalidDataException("Recovered signing proof failed.");
            var recovered = payload.Keys.Select(key => new { id = key.Id, protectedKey = Convert.ToBase64String(ProtectedData.Protect(key.Raw, PhoneEntropy, DataProtectionScope.CurrentUser)) }).ToArray();
            var parent = Path.GetDirectoryName(destination)!;
            if (!Directory.Exists(parent)) throw new DirectoryNotFoundException("Create the staging parent first.");
            staging = Path.Combine(parent, ".czone-key-stage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            // All names are fixed. No path, application configuration or Windows identity is read from the bundle.
            WriteNewFile(Path.Combine(staging, "phone-keys.json"), JsonSerializer.SerializeToUtf8Bytes(new { activeKeyId = payload.ActiveKeyId, keys = recovered }));
            WriteNewFile(Path.Combine(staging, "signer.pfx"), payload.SigningPfx);
            WriteNewFile(Path.Combine(staging, "validation.cer"), payload.ValidationCertificate);
            WriteNewFile(Path.Combine(staging, ".gitignore"), "*\n"u8.ToArray());
            payload.Extras?.WriteProtected(staging);
            WriteNewFile(Path.Combine(staging, "recovery-info.json"), JsonSerializer.SerializeToUtf8Bytes(new
            {
                format = version, profile = payload.Profile, activeKeyId = payload.ActiveKeyId, keyIds = payload.Keys.Select(key => key.Id),
                signingThumbprint = signer.Thumbprint, stagedAtUtc = DateTimeOffset.UtcNow,
                scope = version == 1 ? "Phone keys and signer only; staging, not installed." : "Phone/signer plus protected settings and Identity/Web rings; staging, not installed. Old settings paths are not rewritten."
            }, new JsonSerializerOptions(Json) { WriteIndented = true }));
            Directory.Move(staging, destination); // Fails if another process created the target; never merges or overwrites.
            staging = null;
            return destination;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clear);
            CryptographicOperations.ZeroMemory(derived);
            if (payload is not null)
            {
                foreach (var key in payload.Keys ?? []) if (key?.Raw is { } raw) CryptographicOperations.ZeroMemory(raw);
                if (payload.SigningPfx is { } pfx) CryptographicOperations.ZeroMemory(pfx);
                payload.Extras?.Dispose();
            }
            if (staging is not null)
            {
                RecoveryExtras.CleanupStage(staging);
                foreach (var name in new[] { "phone-keys.json", "signer.pfx", "validation.cer", "recovery-info.json", ".gitignore" }) File.Delete(Path.Combine(staging, name));
                Directory.Delete(staging); // Only this generated, non-recursive staging directory.
            }
        }
    }

    private static byte[] ReadBounded(string path, int limit = MaxPayloadBytes)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length < 1 || stream.Length > limit) throw new InvalidDataException("Invalid recovery input size.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }
    private static void WriteNewFile(string path, byte[] bytes)
    {
        path = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, ".czone-key-write-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { stream.Write(bytes); stream.Flush(flushToDisk: true); }
            File.Move(temporary, path, overwrite: false);
        }
        finally { File.Delete(temporary); }
    }
    private static void ValidateKeys(string active, Key[] keys)
    {
        if (keys is null || keys.Length is < 1 or > 1000 || keys.Any(key => key is null || string.IsNullOrWhiteSpace(key.Id) || key.Id.Length > 40 || key.Raw is not { Length: 32 }) ||
            keys.Select(key => key.Id).Distinct(StringComparer.Ordinal).Count() != keys.Length || !keys.Any(key => key.Id == active))
            throw new InvalidDataException("Invalid phone-key set.");
    }
    private static void ValidateProfile(string profile)
    {
        if (profile is not ("development" or "tests")) throw new InvalidDataException("Unsupported profile.");
    }
    private static void ValidatePassword(byte[] password)
    {
        if (password.Length > 4096 || new UTF8Encoding(false, true).GetCharCount(password) is < 16 or > 1024)
            throw new InvalidDataException("Use a unique recovery passphrase of 16 to 1024 characters.");
    }
    private static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows DPAPI is required to read/reprotect local phone keys.");
    }
}
