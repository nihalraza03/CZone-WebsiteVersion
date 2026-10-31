using System.ComponentModel.DataAnnotations;

namespace CZone.Contracts;

public sealed record CartLine(Guid ProductId, [Range(1, int.MaxValue)] int Quantity);
public sealed record ReserveRequest([Required, MinLength(1), MaxLength(1000)] CartLine[] Items);
public sealed record ReservationLine(Guid ProductId, string Sku, string Name, int Quantity, decimal UnitPrice);
public sealed record ReservationDto(Guid OrderId, string State, DateTimeOffset? ExpiresAtUtc, IReadOnlyList<ReservationLine> Items);
public sealed record CheckoutRequest(
    [Required, StringLength(150)] string CustomerName,
    [Required, StringLength(40)] string CustomerPhone,
    [Required, MinLength(1), MaxLength(1000)] CartLine[] Items,
    decimal DiscountAmount, decimal InitialPaidAmount, decimal ExpectedGrandTotal);
public sealed record OrderLineDto(Guid ProductId, string Sku, string Name, int Quantity, decimal UnitPrice, decimal LineTotal);
public sealed record OrderStatusDto(Guid Id, string OrderNumber, string State, string PaymentStatus, string CustomerName,
    string MaskedPhone, decimal Subtotal, decimal DiscountAmount, decimal GrandTotal, decimal PaidAmount, decimal DueAmount,
    string? FailureCode, DateTimeOffset CreatedAtUtc, DateTimeOffset? ConfirmedAtUtc, string StatusUrl);
public sealed record OrderDetailDto(OrderStatusDto Order, string CustomerPhone, IReadOnlyList<OrderLineDto> Items);
public sealed record CashPaymentRequest(decimal Amount);
public sealed record PaymentDto(Guid Id, decimal Amount, string Kind, Guid RecordedByUserId, DateTimeOffset OccurredAtUtc);
public sealed record OrderHistoryDetailDto(OrderDetailDto Detail, Guid CashierId, IReadOnlyList<PaymentDto> Payments, int PaymentCount);
public sealed record ReceiptDto(OrderStatusDto Order, Guid CashierId, IReadOnlyList<OrderLineDto> Items);
