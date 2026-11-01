using System.Diagnostics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Runtime.Versioning;
using System.Xml;
using System.Xml.Linq;
using CZone.KeyRecovery;
using CZone.Orders.Api.Data;
using CZone.Orders.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.DataProtection;
using static CZone.IntegrationChecks.CheckSupport;

namespace CZone.IntegrationChecks;

[SupportedOSPlatform("windows")]
public static class PortableKeyChecks
{
    public static async Task RunAsync()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Portable key reprotection proof requires Windows.");
        var proof = Path.GetFullPath(Path.Combine(".local", "portable-key-proof", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(proof);
        var source = Path.Combine(proof, "source-ring.json");
        var entropy = "CZone.PhoneKeys.v1"u8.ToArray();
        var rawKeys = Enumerable.Range(0, 3).Select(_ => RandomNumberGenerator.GetBytes(32)).ToArray();
        var ids = new[] { "old-key-a", "current-key", "old-key-b" };
        var password = Encoding.UTF8.GetBytes(Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        var checks = new List<string>();
        try
        {
            await File.WriteAllTextAsync(source, JsonSerializer.Serialize(new
            {
                activeKeyId = ids[1], keys = ids.Select((id, index) => new { id, protectedKey = Convert.ToBase64String(ProtectedData.Protect(rawKeys[index], entropy, DataProtectionScope.CurrentUser)) })
            }), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            using var rsa = RSA.Create(3072);
            var request = new CertificateRequest("CN=CZone disposable recovery proof", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var signer = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
            var sourceHash = SHA256.HashData(await File.ReadAllBytesAsync(source));
            var bundle = Path.Combine(proof, "phone-and-signer.czonekeys");
            var secondBundle = Path.Combine(proof, "second.czonekeys");
            PortableKeys.Export("tests", source, signer, signer.RawData, password, bundle);
            PortableKeys.Export("tests", source, signer, signer.RawData, password, secondBundle);
            var sealedBytes = await File.ReadAllBytesAsync(bundle);
            var secondSealedBytes = await File.ReadAllBytesAsync(secondBundle);
            Require(!sealedBytes.AsSpan().SequenceEqual(secondSealedBytes), "Repeated backups reused encryption output.");
            Require(!Encoding.UTF8.GetString(sealedBytes).Contains("current-key", StringComparison.Ordinal) && rawKeys.All(key => !Contains(sealedBytes, key)), "Encrypted backup exposed a source key/id.");
            var restored = Path.Combine(proof, "restored");
            PortableKeys.RestoreToNewDirectory(bundle, password, restored);
            Require(await File.ReadAllTextAsync(Path.Combine(restored, ".gitignore")) == "*\n", "Staged private files have no Git exclusion.");
            using (var ring = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(restored, "phone-keys.json"))))
            {
                Require(ring.RootElement.GetProperty("activeKeyId").GetString() == ids[1], "Active key ID changed.");
                var entries = ring.RootElement.GetProperty("keys").EnumerateArray().ToArray();
                Require(entries.Length == 3, "Old key IDs were lost.");
                for (var index = 0; index < entries.Length; index++)
                {
                    var recovered = ProtectedData.Unprotect(entries[index].GetProperty("protectedKey").GetBytesFromBase64(), entropy, DataProtectionScope.CurrentUser);
                    try { Require(entries[index].GetProperty("id").GetString() == ids[index] && recovered.AsSpan().SequenceEqual(rawKeys[index]), "Restored phone-key bytes/IDs differ."); }
                    finally { CryptographicOperations.ZeroMemory(recovered); }
                }
            }
            using var phones = new PhoneCipher(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Encryption:KeyFile"] = Path.Combine(restored, "phone-keys.json") }).Build());
            foreach (var (id, index) in ids.Select((id, index) => (id, index)))
            {
                var order = new Order { PhoneKeyId = id, PhoneNonce = RandomNumberGenerator.GetBytes(12), PhoneTag = new byte[16], PhoneCiphertext = new byte[13] };
                using (var aes = new AesGcm(rawKeys[index], 16))
                    aes.Encrypt(order.PhoneNonce, "+923001234567"u8, order.PhoneCiphertext, order.PhoneTag, Encoding.UTF8.GetBytes($"CZone.Phone|{order.Id:D}|1|{id}"));
                Require(phones.Decrypt(order) == "+923001234567", "Existing-format phone envelope did not recover with an old/current key.");
            }
            checks.Add("UTF-8 BOM source accepted; three old/current phone IDs and bytes retained; actual PhoneCipher decrypts order-bound envelopes for all three.");
            using (var imported = X509CertificateLoader.LoadPkcs12FromFile(Path.Combine(restored, "signer.pfx"), Encoding.UTF8.GetString(password), X509KeyStorageFlags.EphemeralKeySet))
            {
                using var publicKey = signer.GetRSAPublicKey()!;
                using var recoveredKey = imported.GetRSAPrivateKey()!;
                var data = RandomNumberGenerator.GetBytes(32);
                Require(imported.Thumbprint == signer.Thumbprint && publicKey.VerifyData(data, recoveredKey.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), "Recovered signer did not match its validator.");
            }
            checks.Add("Recovered ephemeral PFX signs/verifies with the original public key; no certificate-store import.");
            CheckFullRecovery(proof, source, signer, password, checks);
            var originalBundleHash = SHA256.HashData(sealedBytes);
            ExpectFailure<IOException>(() => PortableKeys.Export("tests", source, signer, signer.RawData, password, bundle), "Existing bundle overwritten.");
            ExpectFailure<IOException>(() => PortableKeys.RestoreToNewDirectory(bundle, password, restored), "Existing destination overwritten.");
            using (var otherRsa = RSA.Create(2048))
            using (var otherSigner = new CertificateRequest("CN=Different disposable validator", otherRsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                .CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1)))
                ExpectFailure<InvalidDataException>(() => PortableKeys.Export("tests", source, signer, otherSigner.RawData, password, Path.Combine(proof, "mismatch.czonekeys")), "Mismatched source certificate accepted.");
            var wrong = Encoding.UTF8.GetBytes("deliberately-wrong-recovery-password");
            ExpectFailure<CryptographicException>(() => PortableKeys.RestoreToNewDirectory(bundle, wrong, Path.Combine(proof, "wrong-password")), "Wrong password accepted.");
            foreach (var (label, offset) in new[] { ("salt", 16), ("nonce", 48), ("tag", 60), ("ciphertext", 80) })
            {
                var altered = sealedBytes.ToArray(); altered[offset] ^= 1;
                var path = Path.Combine(proof, label + ".czonekeys"); await File.WriteAllBytesAsync(path, altered);
                var destination = Path.Combine(proof, label);
                ExpectFailure<CryptographicException>(() => PortableKeys.RestoreToNewDirectory(path, password, destination), "Altered " + label + " accepted.");
                Require(!Directory.Exists(destination), "Invalid backup created output.");
            }
            var unsupported = sealedBytes.ToArray(); unsupported[0] ^= 1;
            await File.WriteAllBytesAsync(Path.Combine(proof, "unsupported.czonekeys"), unsupported);
            ExpectFailure<InvalidDataException>(() => PortableKeys.RestoreToNewDirectory(Path.Combine(proof, "unsupported.czonekeys"), password, Path.Combine(proof, "unsupported")), "Unknown version accepted.");
            await File.WriteAllBytesAsync(Path.Combine(proof, "truncated.czonekeys"), sealedBytes[..70]);
            ExpectFailure<InvalidDataException>(() => PortableKeys.RestoreToNewDirectory(Path.Combine(proof, "truncated.czonekeys"), password, Path.Combine(proof, "truncated")), "Truncated backup accepted.");
            var oversized = Path.Combine(proof, "oversized.czonekeys");
            using (var stream = File.Create(oversized)) stream.SetLength(1_048_576 + 77);
            ExpectFailure<InvalidDataException>(() => PortableKeys.RestoreToNewDirectory(oversized, password, Path.Combine(proof, "oversized")), "Oversized backup accepted.");
            ExpectFailure<InvalidDataException>(() => PortableKeys.Export("tests", source, signer, signer.RawData, "short"u8.ToArray(), Path.Combine(proof, "weak.czonekeys")), "Short passphrase accepted.");
            Require(!Directory.Exists(Path.Combine(proof, "wrong-password")) && !File.Exists(Path.Combine(proof, "weak.czonekeys")), "Rejected input created private output.");
            var currentSourceHash = SHA256.HashData(await File.ReadAllBytesAsync(source));
            var currentBundleHash = SHA256.HashData(await File.ReadAllBytesAsync(bundle));
            Require(sourceHash.AsSpan().SequenceEqual(currentSourceHash) && originalBundleHash.AsSpan().SequenceEqual(currentBundleHash), "Source or original bundle changed.");
            Require(!Directory.EnumerateFileSystemEntries(proof, ".czone-key-*").Any(), "Temporary recovery output was retained.");
            checks.Add("Wrong password, salt/nonce/tag/ciphertext tampering, unsupported/truncated/oversized input, short password and overwrite attempts rejected without changing originals.");
            await File.WriteAllTextAsync(Path.Combine(proof, "result.json"), JsonSerializer.Serialize(new { VerifiedAtUtc = DateTimeOffset.UtcNow, Checks = checks, Scope = "synthetic material, same Windows user; not a fresh-user or full system restore" }));
            foreach (var check in checks) Pass(check);
        }
        finally { foreach (var key in rawKeys) CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(password); }
    }
    private static void CheckFullRecovery(string proof, string phoneFile, X509Certificate2 signer, byte[] password, List<string> checks)
    {
        var sourceRoot = Path.Combine(proof, "full-source");
        var canaries = new Dictionary<string, (string Plain, string Protected)>();
        foreach (var service in new[] { "Identity", "Web" })
        {
            var directory = Directory.CreateDirectory(Path.Combine(sourceRoot, service, "protection-keys"));
            var provider = DataProtectionProvider.Create(directory, builder => builder.SetApplicationName("CZone." + service).ProtectKeysWithDpapi());
            var protector = provider.CreateProtector("CZone.Recovery.v2.proof");
            var plain = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            canaries[service] = (plain, protector.Protect(plain));
        }
        var sourceHashes = Directory.GetFiles(sourceRoot, "*.xml", SearchOption.AllDirectories).ToDictionary(path => path, path => SHA256.HashData(File.ReadAllBytes(path)));
        var settings = new[] { "Identity.Api", "Inventory.Api", "Orders.Api", "Web" }.ToDictionary(service => service,
            service => JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string> { ["Proof:Value"] = "synthetic-secret-" + service }));
        using var extras = RecoveryExtras.Read(sourceRoot, settings);
        var bundle = Path.Combine(proof, "full.czonekeys");
        var restored = Path.Combine(proof, "full-restored");
        PortableKeys.Export("tests", phoneFile, signer, signer.RawData, password, bundle, extras);
        PortableKeys.RestoreToNewDirectory(bundle, password, restored);
        foreach (var service in settings.Keys)
        {
            var recovered = RecoveryExtras.ReadStagedSettings(restored, service);
            try { Require(recovered.AsSpan().SequenceEqual(settings[service]), "Full recovery changed settings."); }
            finally { CryptographicOperations.ZeroMemory(recovered); }
            Require(!Contains(File.ReadAllBytes(Path.Combine(restored, service + "-settings.dpapi")), "synthetic-secret-"u8.ToArray()), "Staged settings were written in plaintext.");
        }
        foreach (var service in canaries.Keys)
        {
            var directory = new DirectoryInfo(Path.Combine(restored, service + "-protection-keys"));
            var provider = DataProtectionProvider.Create(directory, builder => builder.SetApplicationName("CZone." + service).ProtectKeysWithDpapi().DisableAutomaticKeyGeneration());
            Require(provider.CreateProtector("CZone.Recovery.v2.proof").Unprotect(canaries[service].Protected) == canaries[service].Plain, "Restored ASP.NET protection ring did not decrypt its original canary.");
            foreach (var path in directory.GetFiles("*.xml"))
                Require(XElement.Load(path.FullName).Descendants(XName.Get("encryptedSecret", "http://schemas.asp.net/2015/03/dataProtection")).Any(), "Staged master key was not reprotected.");
        }
        foreach (var (path, hash) in sourceHashes)
            Require(hash.AsSpan().SequenceEqual(SHA256.HashData(File.ReadAllBytes(path))), "Source protection XML changed.");
        var sealedBytes = File.ReadAllBytes(bundle);
        Require(!Contains(sealedBytes, "synthetic-secret-"u8.ToArray()) && !Contains(sealedBytes, "masterKey"u8.ToArray()), "Full bundle exposed settings/protection XML.");
        ExpectFailure<CryptographicException>(() => PortableKeys.RestoreToNewDirectory(bundle, "wrong-full-recovery-password"u8.ToArray(), Path.Combine(proof, "full-wrong")), "Full bundle accepted wrong password.");
        sealedBytes[^1] ^= 1;
        var altered = Path.Combine(proof, "full-tampered.czonekeys");
        File.WriteAllBytes(altered, sealedBytes);
        ExpectFailure<CryptographicException>(() => PortableKeys.RestoreToNewDirectory(altered, password, Path.Combine(proof, "full-tampered")), "Full bundle accepted altered extras.");
        var original = extras.ProtectionRings["Identity"][0];
        try
        {
            var xml = XElement.Parse(Encoding.UTF8.GetString(original));
            xml.Element("descriptor")!.SetAttributeValue("deserializerType", "Untrusted.Type, Untrusted.Assembly");
            extras.ProtectionRings["Identity"][0] = Encoding.UTF8.GetBytes(xml.ToString());
            ExpectFailure<InvalidDataException>(() => PortableKeys.Export("tests", phoneFile, signer, signer.RawData, password, Path.Combine(proof, "unsafe-type.czonekeys"), extras), "Untrusted descriptor accepted.");
            extras.ProtectionRings["Identity"][0] = "<!DOCTYPE key [<!ENTITY x SYSTEM 'file:///not-read'>]><key version='1'>&x;</key>"u8.ToArray();
            ExpectFailure<XmlException>(() => PortableKeys.Export("tests", phoneFile, signer, signer.RawData, password, Path.Combine(proof, "unsafe-xml.czonekeys"), extras), "XML DTD accepted.");
        }
        finally { extras.ProtectionRings["Identity"][0] = original; }
        Require(!Directory.Exists(Path.Combine(proof, "full-wrong")) && !Directory.Exists(Path.Combine(proof, "full-tampered")) && !File.Exists(Path.Combine(proof, "unsafe-type.czonekeys")) && !File.Exists(Path.Combine(proof, "unsafe-xml.czonekeys")), "Rejected full recovery created output.");
        checks.Add("V2: four settings snapshots reprotected; Identity/Web canaries decrypt through restored ASP.NET key rings; source XML unchanged.");
        checks.Add("V2: encrypted extras reject wrong password/tampering, untrusted descriptor and XML DTD without output; V1 regression retained.");
    }
    private static bool Contains(byte[] haystack, byte[] needle) => haystack.AsSpan().IndexOf(needle) >= 0;
    private static void ExpectFailure<T>(Action action, string message) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new CheckFailure(message);
    }
}
