using System.ComponentModel.DataAnnotations;
using CZone.Contracts;

namespace CZone.Web.Models;

public sealed class ProductListViewModel
{
    public string ReturnUrl { get; set; } = "/Products";
    public PageResult<ProductDto>? Products { get; set; }
    public IReadOnlyList<LookupDto> Brands { get; set; } = [];
    public IReadOnlyList<LookupDto> Categories { get; set; } = [];
    public string? Search { get; set; }
    public Guid? Brand { get; set; }
    public Guid? Category { get; set; }
    public string Sort { get; set; } = "name";
    public bool Descending { get; set; }
    public bool? Active { get; set; } = true;
    public PaginationViewModel? Pagination { get; set; }
}
public sealed record PaginationViewModel(int Page, int Pages, string? PreviousUrl, string? NextUrl);

public sealed class ProductDetailsViewModel
{
    public ProductDto? Product { get; set; }
    public string ReturnUrl { get; set; } = "/Products";
}

public static class ProductAvailability
{
    public static IEnumerable<string> Reasons(ProductDto product)
    {
        if (!product.IsActive) yield return "Product is inactive.";
        if (!product.BrandIsActive) yield return "Brand is inactive.";
        if (!product.CategoryIsActive) yield return "Category is inactive.";
        if (product.Available <= 0)
            yield return product.OnHand == 0 ? "Out of stock." : "All stock is currently reserved.";
    }
}

public sealed class ProductForm
{
    [StringLength(2048)] public string? ReturnUrl { get; set; }
    public Guid? Id { get; set; }
    public string? Version { get; set; }
    [Required, StringLength(50)] public string Sku { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(2000)] public string? Description { get; set; }
    public Guid BrandId { get; set; }
    public Guid CategoryId { get; set; }
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] public decimal UnitPrice { get; set; }
    [Range(0, int.MaxValue)] public int InitialStock { get; set; }
    [Range(0, int.MaxValue)] public int ReorderThreshold { get; set; }
    public bool IsActive { get; set; } = true;
    public IReadOnlyList<LookupDto> Brands { get; set; } = [];
    public IReadOnlyList<LookupDto> Categories { get; set; } = [];
}
public sealed class StockAdjustmentForm
{
    [StringLength(2048)] public string? ReturnUrl { get; set; }
    public Guid ProductId { get; set; }
    public Guid Key { get; set; } = Guid.NewGuid();
    public string? ProductName { get; set; }
    public int Delta { get; set; }
    [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = "";
}
public sealed class LookupForm
{
    public string Kind { get; set; } = "brands";
    [StringLength(150)] public string? Search { get; set; }
    public string Status { get; set; } = "all";
    public int TotalCount { get; set; }
    public Guid? Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public string? Version { get; set; }
    public IReadOnlyList<LookupDto>? Items { get; set; }
}

public sealed class DeleteLookupForm
{
    public string Kind { get; set; } = "brands";
    [StringLength(150)] public string? Search { get; set; }
    public string Status { get; set; } = "all";
    public Guid Id { get; set; }
    [Required(ErrorMessage = "Reload the confirmation page before deleting this entry.")]
    public string? Version { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? Name { get; set; }
}

public sealed class LookupStatusForm
{
    public string Kind { get; set; } = "brands";
    [StringLength(150)] public string? Search { get; set; }
    public string Status { get; set; } = "all";
    public Guid Id { get; set; }
    [Required(ErrorMessage = "Reload the confirmation page before changing this entry.")]
    public string? Version { get; set; }
    [Required(ErrorMessage = "Choose Deactivate or Reactivate from the catalog.")]
    public bool? IsActive { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? Name { get; set; }
}
