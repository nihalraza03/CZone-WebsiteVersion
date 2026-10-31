using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using CZone.Contracts;
using CZone.Hosting;

namespace CZone.Orders.Api.Services;

public static partial class CheckoutRules
{
    public const decimal MaxMoney = 9999999999999999.99m;
    public static decimal Money(decimal value)
    {
        if (value < 0 || value > MaxMoney) throw new ApiFault(400, "VALIDATION_FAILED", "Money values must be nonnegative and within the storage limit.");
        return decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    }
    [GeneratedRegex(@"^(?:03[0-9]{9}|\+923[0-9]{9})$", RegexOptions.CultureInvariant)]
    private static partial Regex PakistaniMobile();
    public static CheckoutRequest Normalize(CheckoutRequest input)
    {
        var name = input.CustomerName?.Trim() ?? "";
        var phone = input.CustomerPhone?.Trim() ?? "";
        if (name.Length is < 1 or > 150 || !PakistaniMobile().IsMatch(phone))
            throw new ApiFault(400, "VALIDATION_FAILED", "Enter a customer name and a Pakistani mobile number (03XXXXXXXXX or +923XXXXXXXXX).");
        if (phone.StartsWith('0')) phone = "+92" + phone[1..];
        if (input.Items is null || input.Items.Length is < 1 or > 1000 || input.Items.Any(line => line is null || line.ProductId == Guid.Empty || line.Quantity <= 0))
            throw new ApiFault(400, "VALIDATION_FAILED", "Choose products with positive quantities.");
        var grouped = input.Items.GroupBy(line => line.ProductId).OrderBy(group => group.Key)
            .Select(group => new { Id = group.Key, Quantity = group.Sum(line => (long)line.Quantity) }).ToArray();
        if (grouped.Length > 100 || grouped.Any(line => line.Quantity > int.MaxValue))
            throw new ApiFault(400, "VALIDATION_FAILED", "Use at most 100 distinct products and valid combined quantities.");
        return new CheckoutRequest(name, phone, grouped.Select(line => new CartLine(line.Id, (int)line.Quantity)).ToArray(),
            Money(input.DiscountAmount), Money(input.InitialPaidAmount), Money(input.ExpectedGrandTotal));
    }
    public static string Fingerprint(CheckoutRequest normalized) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        normalized.CustomerName, normalized.CustomerPhone, normalized.Items,
        // Decimal JSON preserves scale (10 versus 10.00); equivalent money must hash identically.
        DiscountAmount = normalized.DiscountAmount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
        InitialPaidAmount = normalized.InitialPaidAmount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
        ExpectedGrandTotal = normalized.ExpectedGrandTotal.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
    })));
    public static (decimal Subtotal, decimal GrandTotal) Totals(IEnumerable<ReservationLine> items, decimal discount, decimal paid)
    {
        decimal subtotal = 0;
        foreach (var item in items)
        {
            if (item.Quantity <= 0 || item.UnitPrice <= 0) throw new ApiFault(409, "INVALID_PRICE", "The authoritative catalog has invalid values.");
            var line = item.UnitPrice * item.Quantity;
            if (line > MaxMoney || subtotal > MaxMoney - line) throw new ApiFault(409, "TOTAL_TOO_LARGE", "The order total exceeds the storage limit.");
            subtotal += Money(line);
        }
        if (discount > subtotal) throw new ApiFault(409, "INVALID_DISCOUNT", "Discount cannot exceed the subtotal.");
        var grand = subtotal - discount;
        if (paid > grand) throw new ApiFault(409, "OVERPAYMENT", "Initial payment cannot exceed the grand total.");
        return (subtotal, grand);
    }
}
