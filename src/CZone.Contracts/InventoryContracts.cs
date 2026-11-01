using System.ComponentModel.DataAnnotations;

namespace CZone.Contracts;

public sealed record PageResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize);
public sealed record LookupDto(Guid Id, string Name, bool IsActive, string Version);
public sealed record LookupInput([Required, StringLength(150, MinimumLength = 1)] string Name, bool IsActive = true);
public sealed record ProductDto(Guid Id, string Sku, string Name, string? Description,
    Guid BrandId, string Brand, Guid CategoryId, string Category, decimal UnitPrice,
    int OnHand, int Reserved, int Available, int ReorderThreshold, bool IsActive, bool CanOrder, bool HasImage, string Version,
    bool BrandIsActive = true, bool CategoryIsActive = true);
public sealed record CreateProductRequest(
    [Required, StringLength(50, MinimumLength = 1)] string Sku,
    [Required, StringLength(150, MinimumLength = 1)] string Name,
    [StringLength(2000)] string? Description,
    Guid BrandId, Guid CategoryId,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal UnitPrice,
    [Range(0, int.MaxValue)] int InitialStock,
    [Range(0, int.MaxValue)] int ReorderThreshold, bool IsActive = true);
public sealed record UpdateProductRequest(
    [Required, StringLength(150, MinimumLength = 1)] string Name,
    [StringLength(2000)] string? Description,
    Guid BrandId, Guid CategoryId,
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] decimal UnitPrice,
    [Range(0, int.MaxValue)] int ReorderThreshold, bool IsActive);
public sealed record AdjustStockRequest(int Delta, [Required, StringLength(500, MinimumLength = 5)] string Reason);
public sealed record StockAdjustmentDto(Guid Id, Guid ProductId, int Delta, string Reason, DateTimeOffset OccurredAtUtc);
public sealed record StockSummary(int ActiveProducts, int LowStockProducts, int Brands, int Categories, long AvailableUnits);
