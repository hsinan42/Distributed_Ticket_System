namespace PaymentService.Domain.Entities;

public enum PaymentStatus
{
    Succeeded,
    Failed,
    Refunded
}

public sealed class Payment
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid OrderId { get; private set; }
    public Guid UserId { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RefundedAt { get; private set; }

    private Payment() { }

    private Payment(Guid orderId, Guid userId, decimal amount, string currency, DateTimeOffset now)
    {
        if (orderId == Guid.Empty || userId == Guid.Empty)
            throw new ArgumentException("Identifiers cannot be empty.");

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        OrderId = orderId;
        UserId = userId;
        Amount = amount;
        Currency = currency;
        CreatedAt = now;
    }

    public static Payment Succeeded(
        Guid orderId, Guid userId, decimal amount, string currency, DateTimeOffset now)
        => new(orderId, userId, amount, currency, now) { Status = PaymentStatus.Succeeded };

    public static Payment Failed(
        Guid orderId, Guid userId, decimal amount, string currency, string reason, DateTimeOffset now)
        => new(orderId, userId, amount, currency, now)
        {
            Status = PaymentStatus.Failed,
            FailureReason = reason
        };

    public bool TryRefund(DateTimeOffset now)
    {
        if (Status != PaymentStatus.Succeeded)
            return false;

        Status = PaymentStatus.Refunded;
        RefundedAt = now;
        return true;
    }
}
