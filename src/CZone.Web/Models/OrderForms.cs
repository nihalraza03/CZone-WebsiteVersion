using System.ComponentModel.DataAnnotations;
using CZone.Contracts;

namespace CZone.Web.Models;

public sealed class OrderListViewModel
{
    [StringLength(40)] public string? Number { get; set; }
    public string? State { get; set; }
    public string? PaymentStatus { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? Creator { get; set; }
    public int Page { get; set; } = 1;
    public PageResult<OrderStatusDto>? Orders { get; set; }
    public string PageUrl(int page) => Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("/Orders", new Dictionary<string,string?>
    { ["page"] = page.ToString(), ["number"] = Number, ["state"] = State, ["paymentStatus"] = PaymentStatus,
        ["from"] = From?.ToString("yyyy-MM-dd"), ["to"] = To?.ToString("yyyy-MM-dd"), ["creator"] = Creator?.ToString() });
}
public sealed class CashPaymentForm
{
    public Guid Id { get; set; }
    public Guid Key { get; set; } = Guid.NewGuid();
    [Range(typeof(decimal), "0.01", "9999999999999999.99")] public decimal Amount { get; set; }
    public bool RetryLocked { get; set; }
    public OrderHistoryDetailDto? Record { get; set; }
}
public static class OrderDisplay
{
    public static string PaymentLabel(string status) => status switch { "PartiallyPaid" => "Partially paid", "NotRecorded" => "Not recorded", _ => status };
    public static string LocalTime(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time")).ToString("dd MMM yyyy, HH:mm");
}
