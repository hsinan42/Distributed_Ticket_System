using OrderService.Business.Abstractions;
using OrderService.Domain.Entities;
using Ticketing.Shared.Messaging;

namespace OrderService.Business.Sagas;

// The order only records how the saga ended. The row lock keeps two events for the same
// order from overwriting each other.

public abstract class OrderEventHandler(IOrderRepository orders, TimeProvider timeProvider)
{
    protected async Task ApplyAsync(
        Guid orderId,
        Action<Order, DateTimeOffset> change,
        CancellationToken cancellationToken)
    {
        // Unknown orders are retried and finally parked in the dead-letter queue.
        var order = await orders.LockAsync(orderId, cancellationToken)
            ?? throw new InvalidOperationException($"Order {orderId} does not exist.");

        change(order, timeProvider.GetUtcNow());
    }
}

public sealed class ReservationConfirmedHandler(IOrderRepository orders, TimeProvider timeProvider)
    : OrderEventHandler(orders, timeProvider), IIntegrationEventHandler<ReservationConfirmed>
{
    public Task HandleAsync(ReservationConfirmed message, CancellationToken cancellationToken)
        => ApplyAsync(message.OrderId, (order, now) => order.TryComplete(now), cancellationToken);
}

public sealed class ReservationRejectedHandler(IOrderRepository orders, TimeProvider timeProvider)
    : OrderEventHandler(orders, timeProvider), IIntegrationEventHandler<ReservationRejected>
{
    public Task HandleAsync(ReservationRejected message, CancellationToken cancellationToken)
        => ApplyAsync(message.OrderId, (order, now) => order.TryFail(message.Reason, now), cancellationToken);
}

public sealed class PaymentFailedHandler(IOrderRepository orders, TimeProvider timeProvider)
    : OrderEventHandler(orders, timeProvider), IIntegrationEventHandler<PaymentFailed>
{
    public Task HandleAsync(PaymentFailed message, CancellationToken cancellationToken)
        => ApplyAsync(message.OrderId, (order, now) => order.TryFail(message.Reason, now), cancellationToken);
}

public sealed class PaymentRefundedHandler(IOrderRepository orders, TimeProvider timeProvider)
    : OrderEventHandler(orders, timeProvider), IIntegrationEventHandler<PaymentRefunded>
{
    public Task HandleAsync(PaymentRefunded message, CancellationToken cancellationToken)
        => ApplyAsync(message.OrderId, (order, now) => order.MarkRefunded(now), cancellationToken);
}
