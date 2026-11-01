using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using CZone.KeyRecovery;
using Microsoft.Extensions.Configuration;

if (args.Length != 3 || args[0] is not ("export" or "export-full" or "restore-stage"))
{
    Console.WriteLine("Usage: CZone.KeyRecovery export development|tests NEW-BUNDLE-FILE");
    Console.WriteLine("       CZone.KeyRecovery export-full development|tests NEW-BUNDLE-FILE");
    Console.WriteLine("       CZone.KeyRecovery restore-stage BUNDLE-FILE NEW-STAGING-DIRECTORY");
    Console.WriteLine("Password is entered privately at the console, never supplied as an argument. This tool does not install recovered keys or change app configuration.");
    return 2;
}
byte[]? password = null;
try
{
    if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
    if (Console.IsInputRedirected) throw new InvalidOperationException("Use an interactive Windows console; password arguments/files/pipes are not supported.");
    if (args[0] != "restore-stage" && args[1] is not ("development" or "tests")) throw new InvalidDataException();
    Console.WriteLine("Owner recovery staging only. Keep the encrypted bundle and recovery passphrase privately; this is not the friend source archive.");
    password = ReadPassword("Recovery passphrase (16+ characters): ");
    if (args[0] is "export" or "export-full")
    {
        var confirmation = ReadPassword("Repeat passphrase: ");
        try { if (!CryptographicOperations.FixedTimeEquals(password, confirmation)) throw new InvalidOperationException("Passphrases did not match."); }
        finally { CryptographicOperations.ZeroMemory(confirmation); }
        var profile = args[1];
        var ports = profile == "tests" ? new[] { 7110, 7111, 7112, 7113 } : [7100, 7101, 7102, 7103];
        if (System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(endpoint => ports.Contains(endpoint.Port)))
            throw new InvalidOperationException("Stop the app set before exporting a coordinated snapshot.");
        var identity = new ConfigurationBuilder().AddUserSecrets("CZone.Identity.Api-" + profile).Build();
        var orders = new ConfigurationBuilder().AddUserSecrets("CZone.Orders.Api-" + profile).Build();
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), profile == "tests" ? "CZoneTests" : "CZone");
        var phoneFile = Path.Combine(root, "Orders", "keys", "phone-keys.json");
        var validationFile = Path.Combine(root, "jwt", "validation.cer");
        if (identity["LocalProfile:DataRoot"] != root || orders["LocalProfile:DataRoot"] != root || orders["Encryption:KeyFile"] != phoneFile || identity["Jwt:ValidationCertificatePath"] != validationFile)
            throw new InvalidDataException();
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);
        var thumbprint = identity["Signing:CertificateThumbprint"] ?? throw new InvalidDataException();
        using var signer = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false).OfType<X509Certificate2>().Single();
        using var extras = args[0] == "export-full" ? ReadExtras(root, profile) : null;
        PortableKeys.Export(profile, phoneFile, signer, File.ReadAllBytes(validationFile), password, args[2], extras);
        Console.WriteLine("PASS new encrypted recovery bundle written. Existing phone keys/certificates/configuration unchanged.");
    }
    else
    {
        PortableKeys.RestoreToNewDirectory(args[1], password, args[2]);
        Console.WriteLine("PASS new recovery staging directory written. Phone keys reprotected for this Windows user; password-encrypted PFX retained. No keys installed and no configuration changed.");
    }
    return 0;
}
catch (CryptographicException)
{
    Console.Error.WriteLine("Recovery failed: wrong passphrase, damaged bundle or unavailable/mismatched cryptographic material. No active material was replaced.");
    return 1;
}
catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or System.Xml.XmlException or ArgumentException or FormatException or InvalidOperationException or PlatformNotSupportedException or KeyNotFoundException)
{
    Console.Error.WriteLine("Recovery failed: check the command, interactive console, stopped app set, passphrase length, complete matching source material and new output location. Existing targets are never overwritten. No password, key or exception body is printed.");
    return 1;
}
finally { if (password is not null) CryptographicOperations.ZeroMemory(password); }

static RecoveryExtras ReadExtras(string root, string profile)
{
    if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
    var settings = new Dictionary<string, byte[]>();
    try
    {
        foreach (var service in new[] { "Identity.Api", "Inventory.Api", "Orders.Api", "Web" })
        {
            var configuration = new ConfigurationBuilder().AddUserSecrets("CZone." + service + "-" + profile).Build();
            if (service != "Web" && configuration["LocalProfile:DataRoot"] != root) throw new InvalidDataException();
            settings[service] = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(configuration.AsEnumerable().Where(item => item.Value is not null).ToDictionary(item => item.Key, item => item.Value));
        }
        return RecoveryExtras.Read(root, settings);
    }
    catch { foreach (var bytes in settings.Values) CryptographicOperations.ZeroMemory(bytes); throw; }
}

static byte[] ReadPassword(string prompt)
{
    Console.Write(prompt);
    var characters = new char[1024];
    var count = 0;
    try
    {
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); break; }
            if (key.Key == ConsoleKey.Backspace) { if (count > 0) characters[--count] = '\0'; continue; }
            if (key.KeyChar == '\0' || char.IsControl(key.KeyChar)) continue;
            if (count == characters.Length) throw new InvalidDataException();
            characters[count++] = key.KeyChar;
        }
        if (count < 16) throw new InvalidDataException();
        return new UTF8Encoding(false, true).GetBytes(characters, 0, count);
    }
    finally { Array.Clear(characters); }
}
