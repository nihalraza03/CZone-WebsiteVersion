using System.Diagnostics;
using System.Text.RegularExpressions;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Inventory.Api.Data;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace CZone.Inventory.Api.Services;

public sealed class ProductImages(InventoryDbContext database, CatalogService catalog, IConfiguration configuration)
{
    public const int UploadLimit = 5 * 1024 * 1024;
    public string StorageDirectory { get; } = Path.Combine(configuration["LocalProfile:DataRoot"] ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CZone"), "Inventory", "images");
    private static readonly Regex SafeKey = new("^[a-f0-9]{32}\\.png$", RegexOptions.CultureInvariant);
    // Limit concurrent decoded buffers on the local laptop; each source is capped at 16 MP.
    private static readonly SemaphoreSlim DecodeSlots = new(2);

    public async Task<ProductDto> UploadAsync(Guid id, IFormFile file, byte[] version, string actor, CancellationToken cancellationToken)
    {
        if (file.Length is <= 0 or > UploadLimit) throw new ApiFault(413, "IMAGE_TOO_LARGE", "Choose an image up to 5 MiB.");
        var product = await database.Products.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Product not found.");
        Directory.CreateDirectory(StorageDirectory);
        var key = Guid.NewGuid().ToString("N") + ".png";
        var destination = Path.Combine(StorageDirectory, key);
        var temporary = destination + ".tmp";
        var committed = false;
        var previous = product.ImageKey;
        try
        {
            var png = await DecodeAsync(file, cancellationToken);
            await File.WriteAllBytesAsync(temporary, png, cancellationToken);
            File.Move(temporary, destination);
            database.Entry(product).Property(item => item.Version).OriginalValue = version;
            product.ImageKey = key;
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            database.AuditEvents.Add(new AuditEvent
            {
                ActorId = actor, Action = "ProductImageChanged", EntityId = id.ToString(), Outcome = "Succeeded",
                TraceId = Activity.Current?.TraceId.ToString() ?? ""
            });
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            if (!committed && File.Exists(destination)) File.Delete(destination);
        }
        if (previous is not null && SafeKey.IsMatch(previous))
        {
            // Failure here must not turn a committed image change into an unsuccessful response.
            try { File.Delete(Path.Combine(StorageDirectory, previous)); } catch (IOException) { }
        }
        return await catalog.GetAsync(id, true, cancellationToken);
    }

    private static async Task<byte[]> DecodeAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await DecodeSlots.WaitAsync(cancellationToken);
        try
        {
            using var input = new MemoryStream();
            await file.CopyToAsync(input, cancellationToken);
            if (input.Length > UploadLimit) throw new ApiFault(413, "IMAGE_TOO_LARGE", "Choose an image up to 5 MiB.");
            using var data = SKData.CreateCopy(input.ToArray());
            using var codec = SKCodec.Create(data);
            if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
                throw new ApiFault(415, "INVALID_IMAGE", "Only actual JPEG, PNG and WebP images are accepted.");
            var info = codec.Info;
            if ((long)info.Width * info.Height > 16_000_000 || info.Width <= 0 || info.Height <= 0)
                throw new ApiFault(400, "IMAGE_DIMENSIONS", "Images must contain at most 16 megapixels.");
            if (codec.FrameCount > 1) throw new ApiFault(415, "INVALID_IMAGE", "Choose a still image rather than an animation.");
            using var bitmap = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
                throw new ApiFault(400, "INVALID_IMAGE", "The image is damaged or incomplete.");
            var scale = Math.Min(1d, 1600d / Math.Max(info.Width, info.Height));
            var target = new SKImageInfo(Math.Max(1, (int)(info.Width * scale)), Math.Max(1, (int)(info.Height * scale)), SKColorType.Rgba8888, SKAlphaType.Premul);
            using var resized = bitmap.Resize(target, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
            if (resized is null) throw new ApiFault(400, "INVALID_IMAGE", "The image could not be resized.");
            using var image = SKImage.FromBitmap(resized);
            using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            // Reencode only decoded pixels, stripping supplied metadata and filenames.
            return encoded.ToArray();
        }
        finally { DecodeSlots.Release(); }
    }

    public async Task<Stream?> OpenAsync(Guid id, bool editor, CancellationToken cancellationToken)
    {
        _ = await catalog.GetAsync(id, editor, cancellationToken);
        var key = await database.Products.AsNoTracking().Where(item => item.Id == id).Select(item => item.ImageKey).SingleAsync(cancellationToken);
        if (key is null || !SafeKey.IsMatch(key)) return null;
        try { return new FileStream(Path.Combine(StorageDirectory, key), FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous); }
        catch (FileNotFoundException) { return null; }
    }
}

public sealed class AbandonedImageCleanup(IServiceScopeFactory scopes, ILogger<AbandonedImageCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var storage = scope.ServiceProvider.GetRequiredService<ProductImages>().StorageDirectory;
                if (!Directory.Exists(storage)) continue;
                var database = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
                var referenced = (await database.Products.AsNoTracking().Where(item => item.ImageKey != null)
                    .Select(item => item.ImageKey!).ToListAsync(stoppingToken)).ToHashSet(StringComparer.Ordinal);
                foreach (var path in Directory.EnumerateFiles(storage))
                {
                    if (File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddHours(-1) && !referenced.Contains(Path.GetFileName(path)))
                        File.Delete(path);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Microsoft.Data.SqlClient.SqlException)
            {
                logger.LogWarning(new EventId(3101, "ImageCleanupDeferred"), "Image cleanup deferred because storage or the database was unavailable.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
