using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Logging.Abstractions;

namespace CZone.KeyRecovery;

[SupportedOSPlatform("windows")]
public sealed record RecoveryExtras(Dictionary<string, byte[]> Settings, Dictionary<string, byte[][]> ProtectionRings) : IDisposable
{
    private static readonly string[] Services = ["Identity.Api", "Inventory.Api", "Orders.Api", "Web"];
    private static readonly string[] Rings = ["Identity", "Web"];
    private static readonly XNamespace Encryption = "http://schemas.asp.net/2015/03/dataProtection";
    private static readonly byte[] SettingsEntropy = "CZone.RecoverySettings.v2"u8.ToArray();

    public static RecoveryExtras Read(string sourceRoot, Dictionary<string, byte[]> settings)
    {
        var rings = new Dictionary<string, byte[][]>();
        var result = new RecoveryExtras(settings, rings);
        try
        {
            foreach (var service in Rings)
            {
                var files = Directory.GetFiles(Path.Combine(sourceRoot, service, "protection-keys"), "*.xml");
                if (files.Length is < 1 or > 1000) throw new InvalidDataException("Missing/oversized protection ring.");
                var entries = new List<byte[]>();
                rings[service] = []; // Register owned buffers as they are decoded, including failure paths.
                foreach (var file in files)
                {
                    if (new FileInfo(file).Length > 65536) throw new InvalidDataException("Protection XML too large.");
                    var xml = Parse(File.ReadAllBytes(file));
                    ValidateRoot(xml);
                    if (xml.Name == "key")
                    {
                        var wrapped = xml.Descendants(Encryption + "encryptedSecret").Single();
                        if (((string?)wrapped.Attribute("decryptorType"))?.Split(',')[0] != typeof(DpapiXmlDecryptor).FullName)
                            throw new InvalidDataException("Unsupported source key protector.");
                        var master = new DpapiXmlDecryptor().Decrypt(wrapped.Elements().Single());
                        if (master.Name != "masterKey") throw new InvalidDataException("Unexpected decrypted key element.");
                        wrapped.ReplaceWith(master);
                    }
                    entries.Add(Encoding.UTF8.GetBytes(xml.ToString(SaveOptions.DisableFormatting)));
                    rings[service] = entries.ToArray();
                }
            }
            result.Validate();
            return result;
        }
        catch { result.Dispose(); throw; }
    }

    internal void Validate()
    {
        if (Settings is null || ProtectionRings is null || !Settings.Keys.Order().SequenceEqual(Services.Order()) || !ProtectionRings.Keys.Order().SequenceEqual(Rings.Order()))
            throw new InvalidDataException("Unexpected recovery components.");
        foreach (var bytes in Settings.Values)
        {
            if (bytes is null || bytes.Length is < 2 or > 65536) throw new InvalidDataException("Invalid settings snapshot.");
            using var json = JsonDocument.Parse(bytes);
            if (json.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Settings must be an object.");
        }
        foreach (var ring in ProtectionRings.Values)
        {
            if (ring is null || ring.Length is < 1 or > 1000) throw new InvalidDataException("Missing protection ring.");
            var ids = new HashSet<Guid>();
            foreach (var bytes in ring)
            {
                var xml = Parse(bytes);
                ValidateRoot(xml);
                if (xml.Name == "key" && (!ids.Add(Guid.Parse((string)xml.Attribute("id")!)) || xml.Descendants("masterKey").Count() != 1 || xml.Descendants(Encryption + "encryptedSecret").Any()))
                    throw new InvalidDataException("Invalid portable protection key.");
            }
            if (ids.Count == 0) throw new InvalidDataException("No protection keys in ring.");
        }
    }

    internal void WriteProtected(string stage)
    {
        Validate();
        foreach (var service in Services)
            CreateFile(Path.Combine(stage, service + "-settings.dpapi"), ProtectedData.Protect(Settings[service], SettingsEntropy, DataProtectionScope.CurrentUser));
        foreach (var service in Rings)
        {
            var folder = Directory.CreateDirectory(Path.Combine(stage, service + "-protection-keys"));
            foreach (var bytes in ProtectionRings[service])
            {
                var xml = Parse(bytes);
                var name = "revocation-" + Convert.ToHexString(SHA256.HashData(bytes)) + ".xml";
                if (xml.Name == "key")
                {
                    name = "key-" + Guid.Parse((string)xml.Attribute("id")!).ToString("D") + ".xml";
                    var master = xml.Descendants("masterKey").Single();
                    var encrypted = new DpapiXmlEncryptor(false, NullLoggerFactory.Instance).Encrypt(new XElement(master));
                    master.ReplaceWith(new XElement(Encryption + "encryptedSecret", new XAttribute("decryptorType", encrypted.DecryptorType.AssemblyQualifiedName!), encrypted.EncryptedElement));
                }
                CreateFile(Path.Combine(folder.FullName, name), Encoding.UTF8.GetBytes(xml.ToString(SaveOptions.DisableFormatting)));
            }
        }
    }

    public static byte[] ReadStagedSettings(string stage, string service)
    {
        if (!Services.Contains(service, StringComparer.Ordinal)) throw new InvalidDataException("Unknown settings component.");
        return ProtectedData.Unprotect(File.ReadAllBytes(Path.Combine(stage, service + "-settings.dpapi")), SettingsEntropy, DataProtectionScope.CurrentUser);
    }

    internal static void CleanupStage(string stage)
    {
        foreach (var service in Services) File.Delete(Path.Combine(stage, service + "-settings.dpapi"));
        foreach (var service in Rings)
        {
            var folder = Path.Combine(stage, service + "-protection-keys");
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.GetFiles(folder, "*.xml")) File.Delete(file);
            Directory.Delete(folder); // Fixed generated directory, no recursive filesystem operations.
        }
    }
    private static XElement Parse(byte[] bytes)
    {
        if (bytes is null || bytes.Length is < 1 or > 65536) throw new InvalidDataException("Invalid XML size.");
        using var stream = new MemoryStream(bytes);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 65536 });
        return XElement.Load(reader);
    }
    private static void ValidateRoot(XElement xml)
    {
        if ((string?)xml.Attribute("version") != "1") throw new InvalidDataException("Unsupported protection-key version.");
        if (xml.Name == "revocation")
        {
            if (xml.Descendants().Any(element => element.Name != "revocationDate" && element.Name != "key" && element.Name != "reason")) throw new InvalidDataException("Invalid revocation metadata.");
            return;
        }
        if (xml.Name != "key" || !Guid.TryParse((string?)xml.Attribute("id"), out _) ||
            (string?)xml.Element("descriptor")?.Attribute("deserializerType") != typeof(AuthenticatedEncryptorDescriptorDeserializer).AssemblyQualifiedName)
            throw new InvalidDataException("Unsupported protection-key descriptor.");
    }
    private static void CreateFile(string path, byte[] bytes)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        file.Write(bytes); file.Flush(true);
    }
    public void Dispose()
    {
        if (Settings is not null) foreach (var bytes in Settings.Values) if (bytes is not null) CryptographicOperations.ZeroMemory(bytes);
        if (ProtectionRings is not null) foreach (var ring in ProtectionRings.Values) if (ring is not null) foreach (var bytes in ring) if (bytes is not null) CryptographicOperations.ZeroMemory(bytes);
    }
}
