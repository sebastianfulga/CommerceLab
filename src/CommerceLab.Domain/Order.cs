namespace CommerceLab.Domain;

public enum OrderStatus
{
    /// <summary>Saved, but the payment provider has not confirmed the charge.</summary>
    AwaitingPayment = 0,
    Paid = 1,
    PaymentFailed = 2,
}

public sealed class Order
{
    public Guid Id { get; init; }

    /// <summary>The cart this order came from. Unique among orders whose payment did not fail.</summary>
    public Guid CartId { get; init; }

    public required string Email { get; init; }

    public required string FirstName { get; init; }

    public required string LastName { get; init; }

    public required Address ShippingAddress { get; init; }

    public List<OrderLine> Lines { get; init; } = [];

    public decimal Subtotal { get; init; }

    public decimal Tax { get; init; }

    public decimal Total { get; init; }

    public OrderStatus Status { get; private set; }

    public string? PaymentTransactionId { get; private set; }

    public DateTimeOffset CreatedAt { get; init; }

    public void MarkPaid(string transactionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(transactionId);
        Status = OrderStatus.Paid;
        PaymentTransactionId = transactionId;
    }

    public void MarkPaymentFailed() => Status = OrderStatus.PaymentFailed;
}

public sealed class OrderLine
{
    public int Id { get; init; }

    public int ProductId { get; init; }

    public required string ProductName { get; init; }

    public decimal UnitPrice { get; init; }

    public int Quantity { get; init; }
}
