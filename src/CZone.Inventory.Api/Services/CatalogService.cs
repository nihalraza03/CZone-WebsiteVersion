using System.Diagnostics;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CZone.Contracts;
using CZone.Hosting;
using CZone.Inventory.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CZone.Inventory.Api.Services;

public sealed class CatalogService(InventoryDbContext database)
{
    private static readonly Expression<Func<Product, ProductDto>> Projection = product => new ProductDto(
        product.Id, product.Sku, product.Name, product.Description, product.BrandId, product.Brand.Name,
        product.CategoryId, product.Category.Name, product.UnitPrice, product.OnHand, product.Reserved,
        product.OnHand - product.Reserved, product.ReorderThreshold, product.IsActive,
        product.IsActive && product.Brand.IsActive && product.Category.IsActive && product.OnHand > product.Reserved,
        product.ImageKey != null, Convert.ToBase64String(product.Version), product.Brand.IsActive, product.Category.IsActive);

    public async Task<PageResult<ProductDto>> ListAsync(bool editor, int page, int pageSize, string? search,
        Guid? brand, Guid? category, bool? active, string sort, bool descending, CancellationToken cancellationToken)
    {
        if (page is < 1 or > 1_000_000 || pageSize is < 1 or > 100 || search?.Length > 150)
            throw new ApiFault(400, "VALIDATION_FAILED", "Invalid page, page size or search length.");
        var query = database.Products.AsNoTracking().AsQueryable();
        if (!editor) query = query.Where(item => item.IsActive && item.Brand.IsActive && item.Category.IsActive);
        else if (active.HasValue) query = query.Where(item => item.IsActive == active.Value);
        if (brand.HasValue) query = query.Where(item => item.BrandId == brand.Value);
        if (category.HasValue) query = query.Where(item => item.CategoryId == category.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(item => item.Sku.Contains(text) || item.Name.Contains(text));
        }
        var total = await query.CountAsync(cancellationToken);
        var ordered = sort switch
        {
            "name" => descending ? query.OrderByDescending(item => item.Name) : query.OrderBy(item => item.Name),
            "sku" => descending ? query.OrderByDescending(item => item.Sku) : query.OrderBy(item => item.Sku),
            "price" => descending ? query.OrderByDescending(item => item.UnitPrice) : query.OrderBy(item => item.UnitPrice),
            "available" => descending ? query.OrderByDescending(item => item.OnHand - item.Reserved) : query.OrderBy(item => item.OnHand - item.Reserved),
            _ => throw new ApiFault(400, "VALIDATION_FAILED", "Unsupported sort field.")
        };
        var items = await ordered.ThenBy(item => item.Id).Skip((page - 1) * pageSize).Take(pageSize).Select(Projection).ToListAsync(cancellationToken);
        return new PageResult<ProductDto>(items, total, page, pageSize);
    }

    public async Task<ProductDto> GetAsync(Guid id, bool editor, CancellationToken cancellationToken)
    {
        var query = database.Products.AsNoTracking().Where(item => item.Id == id);
        if (!editor) query = query.Where(item => item.IsActive && item.Brand.IsActive && item.Category.IsActive);
        return await query.Select(Projection).SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Product not found.");
    }

    public async Task<ProductDto> CreateAsync(CreateProductRequest input, string actor, CancellationToken cancellationToken)
    {
        await ValidateReferencesAsync(input.BrandId, input.CategoryId, cancellationToken);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var product = new Product
        {
            Sku = input.Sku.Trim(), NormalizedSku = Normalize(input.Sku), Name = input.Name.Trim(),
            Description = input.Description?.Trim(), BrandId = input.BrandId, CategoryId = input.CategoryId,
            UnitPrice = decimal.Round(input.UnitPrice, 2, MidpointRounding.AwayFromZero),
            OnHand = input.InitialStock, ReorderThreshold = input.ReorderThreshold, IsActive = input.IsActive
        };
        database.Products.Add(product);
        Audit(actor, "ProductCreated", product.Id);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(product.Id, true, cancellationToken);
    }

    public async Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest input, byte[] version, string actor, CancellationToken cancellationToken)
    {
        await ValidateReferencesAsync(input.BrandId, input.CategoryId, cancellationToken);
        var product = await database.Products.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Product not found.");
        database.Entry(product).Property(item => item.Version).OriginalValue = version;
        product.Name = input.Name.Trim();
        product.Description = input.Description?.Trim();
        product.BrandId = input.BrandId;
        product.CategoryId = input.CategoryId;
        product.UnitPrice = decimal.Round(input.UnitPrice, 2, MidpointRounding.AwayFromZero);
        product.ReorderThreshold = input.ReorderThreshold;
        product.IsActive = input.IsActive;
        database.Entry(product).Property(item => item.Name).IsModified = true;
        // SKU, OnHand, Reserved and ImageKey cannot be mass-assigned through this DTO.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        Audit(actor, "ProductUpdated", id);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(id, true, cancellationToken);
    }

    public async Task<IReadOnlyList<LookupDto>> BrandsAsync(bool editor, CancellationToken cancellationToken)
        => await database.Brands.AsNoTracking().Where(item => editor || item.IsActive).OrderBy(item => item.Name)
            .Select(item => new LookupDto(item.Id, item.Name, item.IsActive, Convert.ToBase64String(item.Version))).ToListAsync(cancellationToken);
    public async Task<IReadOnlyList<LookupDto>> CategoriesAsync(bool editor, CancellationToken cancellationToken)
        => await database.Categories.AsNoTracking().Where(item => editor || item.IsActive).OrderBy(item => item.Name)
            .Select(item => new LookupDto(item.Id, item.Name, item.IsActive, Convert.ToBase64String(item.Version))).ToListAsync(cancellationToken);

    public async Task<LookupDto> SaveBrandAsync(Guid? id, LookupInput input, byte[]? version, string actor, CancellationToken cancellationToken)
    {
        var item = id.HasValue ? await database.Brands.SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Brand not found.") : new Brand();
        if (id.HasValue) database.Entry(item).Property(row => row.Version).OriginalValue = version!;
        else database.Brands.Add(item);
        item.Name = input.Name.Trim(); item.NormalizedName = Normalize(input.Name); item.IsActive = input.IsActive;
        if (id.HasValue) database.Entry(item).Property(row => row.Name).IsModified = true;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        Audit(actor, id.HasValue ? "BrandUpdated" : "BrandCreated", item.Id);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new LookupDto(item.Id, item.Name, item.IsActive, Convert.ToBase64String(item.Version));
    }

    public async Task<LookupDto> SaveCategoryAsync(Guid? id, LookupInput input, byte[]? version, string actor, CancellationToken cancellationToken)
    {
        var item = id.HasValue ? await database.Categories.SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Category not found.") : new Category();
        if (id.HasValue) database.Entry(item).Property(row => row.Version).OriginalValue = version!;
        else database.Categories.Add(item);
        item.Name = input.Name.Trim(); item.NormalizedName = Normalize(input.Name); item.IsActive = input.IsActive;
        if (id.HasValue) database.Entry(item).Property(row => row.Name).IsModified = true;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        Audit(actor, id.HasValue ? "CategoryUpdated" : "CategoryCreated", item.Id);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new LookupDto(item.Id, item.Name, item.IsActive, Convert.ToBase64String(item.Version));
    }

    public async Task DeleteBrandAsync(Guid id, byte[] version, string actor, CancellationToken cancellationToken)
    {
        var item = await database.Brands.SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Brand not found. Reload the catalog.");
        if (!item.Version.SequenceEqual(version)) throw new DbUpdateConcurrencyException();
        if (await database.Products.AnyAsync(product => product.BrandId == id, cancellationToken)) throw EntryInUse();
        database.Entry(item).Property(row => row.Version).OriginalValue = version;
        database.Brands.Remove(item);
        await SaveDeletionAsync(actor, "BrandDeleted", id, cancellationToken);
    }

    public async Task DeleteCategoryAsync(Guid id, byte[] version, string actor, CancellationToken cancellationToken)
    {
        var item = await database.Categories.SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
            ?? throw new ApiFault(404, "NOT_FOUND", "Category not found. Reload the catalog.");
        if (!item.Version.SequenceEqual(version)) throw new DbUpdateConcurrencyException();
        if (await database.Products.AnyAsync(product => product.CategoryId == id, cancellationToken)) throw EntryInUse();
        database.Entry(item).Property(row => row.Version).OriginalValue = version;
        database.Categories.Remove(item);
        await SaveDeletionAsync(actor, "CategoryDeleted", id, cancellationToken);
    }

    private async Task SaveDeletionAsync(string actor, string action, Guid id, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        Audit(actor, action, id);
        try
        {
            // The restrictive SQL foreign key also protects references added after the precheck.
            // The rowversion predicate protects edits/deletes after the record was read.
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 547 })
        {
            throw EntryInUse(); // Disposal rolls back both the deletion and its success audit.
        }
    }

    private static ApiFault EntryInUse() => new(409, "ENTRY_IN_USE",
        "Products use this entry, including any inactive products. Deactivate it instead.");

    public async Task<StockSummary> SummaryAsync(CancellationToken cancellationToken)
    {
        var active = database.Products.Where(item => item.IsActive && item.Brand.IsActive && item.Category.IsActive);
        return new StockSummary(await active.CountAsync(cancellationToken),
            await active.CountAsync(item => item.OnHand - item.Reserved <= item.ReorderThreshold, cancellationToken),
            await database.Brands.CountAsync(item => item.IsActive, cancellationToken),
            await database.Categories.CountAsync(item => item.IsActive, cancellationToken),
            await active.SumAsync(item => (long)item.OnHand - item.Reserved, cancellationToken));
    }

    public async Task<StockAdjustmentDto> AdjustAsync(Guid id, AdjustStockRequest input, Guid key, string actor, CancellationToken cancellationToken)
    {
        var reason = input.Reason.Trim();
        if (input.Delta == 0 || reason.Length < 5) throw new ApiFault(400, "VALIDATION_FAILED", "Enter a nonzero stock change and a reason of at least five characters.");
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { ProductId = id, input.Delta, Reason = reason }))));
        var previous = await database.StockAdjustments.AsNoTracking().SingleOrDefaultAsync(item => item.ActorId == actor && item.IdempotencyKey == key, cancellationToken);
        if (previous is not null) return Replay(previous, fingerprint);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var changed = await database.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE [inventory].[Products]
                SET [OnHand] = CONVERT(int, CAST([OnHand] AS bigint) + {input.Delta})
                WHERE [Id] = {id} AND CAST([OnHand] AS bigint) + {input.Delta} >= [Reserved]
                  AND CAST([OnHand] AS bigint) + {input.Delta} BETWEEN 0 AND 2147483647
                """, cancellationToken);
            if (changed == 0)
            {
                if (!await database.Products.AnyAsync(item => item.Id == id, cancellationToken)) throw new ApiFault(404, "NOT_FOUND", "Product not found.");
                BusinessMetrics.StockConflicts.Add(1);
                throw new ApiFault(409, "STOCK_CONFLICT", "This change would exceed stock limits or reduce stock below its reservations.");
            }
            var adjustment = new StockAdjustment { ProductId = id, Delta = input.Delta, Reason = reason, ActorId = actor, IdempotencyKey = key, RequestFingerprint = fingerprint };
            database.StockAdjustments.Add(adjustment);
            Audit(actor, "StockAdjusted", id);
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            BusinessMetrics.StockAdjustments.Add(1);
            return ToDto(adjustment);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // The transaction also rolls back the preceding stock update for a concurrent replay.
            await transaction.RollbackAsync(cancellationToken);
            await transaction.DisposeAsync();
            database.ChangeTracker.Clear();
            var existing = await database.StockAdjustments.AsNoTracking().SingleAsync(item => item.ActorId == actor && item.IdempotencyKey == key, cancellationToken);
            return Replay(existing, fingerprint);
        }
    }

    public static byte[] ParseVersion(string? header)
    {
        if (header is null || header.Length < 3 || header[0] != '"' || header[^1] != '"')
            throw new ApiFault(400, "VALIDATION_FAILED", "A strong If-Match version is required.");
        try
        {
            var version = Convert.FromBase64String(header[1..^1]);
            if (version.Length != 8) throw new FormatException();
            return version;
        }
        catch (FormatException) { throw new ApiFault(400, "VALIDATION_FAILED", "Invalid If-Match version."); }
    }

    private async Task ValidateReferencesAsync(Guid brand, Guid category, CancellationToken cancellationToken)
    {
        if (!await database.Brands.AnyAsync(item => item.Id == brand, cancellationToken) ||
            !await database.Categories.AnyAsync(item => item.Id == category, cancellationToken))
            throw new ApiFault(400, "VALIDATION_FAILED", "Choose an existing brand and category.");
    }
    private static string Normalize(string name) => name.Trim().ToUpperInvariant();
    private static StockAdjustmentDto ToDto(StockAdjustment item) => new(item.Id, item.ProductId, item.Delta, item.Reason, item.OccurredAtUtc);
    private static StockAdjustmentDto Replay(StockAdjustment item, string fingerprint) => item.RequestFingerprint == fingerprint
        ? ToDto(item) : throw new ApiFault(409, "IDEMPOTENCY_CONFLICT", "This stock-adjustment key was already used with a different request.");
    private void Audit(string actor, string action, Guid entity) => database.AuditEvents.Add(new AuditEvent
    {
        ActorId = actor, Action = action, EntityId = entity.ToString(), Outcome = "Succeeded", TraceId = Activity.Current?.TraceId.ToString() ?? ""
    });
}
