namespace Ticketing.Shared.Messaging;

/// <summary>
/// Contracts exchanged between services over RabbitMQ. These are deliberately flat DTOs;
/// domain entities never cross a service boundary.
/// </summary>
public abstract record IntegrationEvent
{
    public Guid MessageId { get; init; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Order service: a customer asked to pay for a seat hold. Starts the saga.</summary>
public sealed record OrderCreated(
    Guid OrderId,
    Guid UserId,
    Guid HoldId,
    decimal Amount,
    string Currency,
    string PaymentToken) : IntegrationEvent;

/// <summary>Reservation service: the seats are pinned to the order, payment may proceed.</summary>
public sealed record ReservationLocked(
    Guid OrderId,
    Guid UserId,
    Guid HoldId,
    decimal Amount,
    string Currency,
    string PaymentToken) : IntegrationEvent;

/// <summary>Reservation service: the order can no longer get these seats.</summary>
public sealed record ReservationRejected(Guid OrderId, Guid HoldId, string Reason) : IntegrationEvent;

/// <summary>Reservation service: the seats are sold.</summary>
public sealed record ReservationConfirmed(Guid OrderId, Guid HoldId) : IntegrationEvent;

/// <summary>Payment service: the charge went through.</summary>
public sealed record PaymentSucceeded(Guid OrderId, Guid HoldId, Guid PaymentId, decimal Amount) : IntegrationEvent;

/// <summary>Payment service: the charge was declined or timed out.</summary>
public sealed record PaymentFailed(Guid OrderId, Guid HoldId, string Reason) : IntegrationEvent;

/// <summary>Payment service: compensation after a successful charge that could not be fulfilled.</summary>
public sealed record PaymentRefunded(Guid OrderId, Guid PaymentId, decimal Amount) : IntegrationEvent;
