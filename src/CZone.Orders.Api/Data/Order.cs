namespace CZone.Orders.Api.Data;

public sealed class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OrderNumber { get; set; } = "";
    public Guid CreatedByUserId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string RequestFingerprint { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public byte[] PhoneCiphertext { get; set; } = [];
    public byte[] PhoneNonce { get; set; } = [];
    public byte[] PhoneTag { get; set; } = [];
    public string PhoneKeyId { get; set; } = "";
    public int PhoneFormatVersion { get; set; } = 1;
    public string MaskedPhone { get; set; } = "";
    public string CartJson { get; set; } = "";
    public string State { get; set; } = "Pending";
    public string Intent { get; set; } = "Reserve";
    public string? FailureCode { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal InitialPaidAmount { get; set; }
    public decimal ExpectedGrandTotal { get; set; }
    public decimal Subtotal { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }
    public Guid? LeaseToken { get; set; }
    public DateTimeOffset? LeaseUntilUtc { get; set; }
    public DateTimeOffset NextAttemptAtUtc { get; set; }
    public int Attempts { get; set; }
    public string? LastSafeError { get; set; }
    public string? OriginTraceParent { get; set; }
    public byte[] Version { get; set; } = [];
    public List<OrderItem> Items { get; set; } = [];
}

public sealed class OrderItem
{
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string Kind { get; set; } = "Initial";
    public decimal Amount { get; set; }
    public Guid RecordedByUserId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}
