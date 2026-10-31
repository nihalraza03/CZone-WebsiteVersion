namespace CZone.Inventory.Api.Data;

public sealed class Reservation
{
    public Guid OrderId { get; set; }
    public string? RequestFingerprint { get; set; }
    public string State { get; set; } = "Active";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public DateTimeOffset? TerminalAtUtc { get; set; }
    public List<ReservationItem> Items { get; set; } = [];
}

public sealed class ReservationItem
{
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal UnitPrice { get; set; }
}
