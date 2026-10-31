using System.Net.Mail;

namespace CZone.Identity.Api.Services;

public sealed class DevelopmentResetMail(IWebHostEnvironment environment, IConfiguration configuration)
{
    public async Task SendAsync(string email, string link)
    {
        if (!environment.IsDevelopment()) throw new InvalidOperationException("A real mail delivery provider must be configured outside development.");
        var directory = Path.Combine(configuration["LocalProfile:DataRoot"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZone"), "mail-sink");
        Directory.CreateDirectory(directory);
        using var message = new MailMessage("no-reply@czone.example.invalid", email)
        {
            Subject = "CZone password reset (local development)",
            Body = $"A CZone password reset was requested. This link expires after 15 minutes and works once.\r\n\r\n{link}\r\n\r\nIf you did not request this, ignore this local message."
        };
        var transport = configuration["Mail:Transport"] ?? "Pickup";
        if (transport is not ("Pickup" or "LocalSmtp")) throw new InvalidOperationException("Choose Pickup or LocalSmtp for the development mail sink.");
        // This local demonstration cannot relay mail to a personal/external destination.
        using var sink = transport == "LocalSmtp"
            ? new SmtpClient("127.0.0.1", 1025) { DeliveryMethod = SmtpDeliveryMethod.Network, UseDefaultCredentials = false, Timeout = 3000 }
            : new SmtpClient { DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory, PickupDirectoryLocation = directory };
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await sink.SendMailAsync(message, budget.Token);
    }
}
