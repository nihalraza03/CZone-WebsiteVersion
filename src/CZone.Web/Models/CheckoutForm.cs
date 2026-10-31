using System.ComponentModel.DataAnnotations;
using CZone.Contracts;

namespace CZone.Web.Models;

public sealed class CheckoutForm
{
    public Guid IdempotencyKey { get; set; } = Guid.NewGuid();
    [Required, StringLength(150)] public string CustomerName { get; set; } = "";
    [Required, StringLength(40)] public string CustomerPhone { get; set; } = "";
    [MinLength(1), MaxLength(100)] public List<CheckoutLineForm> Items { get; set; } = [];
    [Range(typeof(decimal), "0", "9999999999999999.99")] public decimal DiscountAmount { get; set; }
    [Range(typeof(decimal), "0", "9999999999999999.99")] public decimal InitialPaidAmount { get; set; }
    public decimal ExpectedGrandTotal { get; set; }
    public IReadOnlyList<ProductDto> Products { get; set; } = [];
}
public sealed class CheckoutLineForm
{
    public Guid ProductId { get; set; }
    [Range(1, int.MaxValue)] public int Quantity { get; set; }
}
