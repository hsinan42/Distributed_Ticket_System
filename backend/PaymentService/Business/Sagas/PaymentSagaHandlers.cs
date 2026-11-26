using PaymentService.Business.Abstractions;
using PaymentService.Domain.Entities;
using Ticketing.Shared.Messaging;

namespace PaymentService.Business.Sagas;

/// <summary>Charges the customer once the seats are locked to the order.</summary>
public sealed class ReservationLockedHandler(
    IPaymentRepository payments,
    IPaymentGateway gateway,
    IOutbox outbox,
    TimeProvider timeProvider) : IIntegrationEventHandler<ReservationLocked>
{
    public async Task HandleAsync(ReservationLocked message, CancellationToken cancellationToken)
    {
        // Second line of defence behind the inbox: one payment per order.
        if (await payments.LockByOrderAsync(message.OrderId, cancellationToken) is not null)
            return;

        var result = await gateway.ChargeAsync(
            message.OrderId,
            message.PaymentToken,
            message.Amount,
            message.Currency,
            cancellationToken);

        var now = timeProvider.GetUtcNow();

        if (result.Succeeded)
        {
            var payment = Payment.Succeeded(
                message.OrderId, message.UserId, message.Amount, message.Currency, now);
            payments.Add(payment);
            outbox.Add(new PaymentSucceeded(message.OrderId, message.HoldId, payment.Id, payment.Amount));
            return;
        }

        var reason = result.FailureReason ?? "Ödeme reddedildi.";
        payments.Add(Payment.Failed(
            message.OrderId, message.UserId, message.Amount, message.Currency, reason, now));
        outbox.Add(new PaymentFailed(message.OrderId, message.HoldId, reason));
    }
}

/// <summary>Compensation: gives the money back when the paid seats could not be delivered.</summary>
public sealed class ReservationRejectedHandler(
    IPaymentRepository payments,
    IPaymentGateway gateway,
    IOutbox outbox,
    TimeProvider timeProvider) : IIntegrationEventHandler<ReservationRejected>
{
    public async Task HandleAsync(ReservationRejected message, CancellationToken cancellationToken)
    {
        var payment = await payments.LockByOrderAsync(message.OrderId, cancellationToken);

        // Nothing was charged. If a charge is still in flight, its PaymentSucceeded event
        // makes the reservation service reject again, and that second event refunds it.
        if (payment is null || payment.Status != PaymentStatus.Succeeded)
            return;

        await gateway.RefundAsync(payment.OrderId, payment.Amount, cancellationToken);
        payment.TryRefund(timeProvider.GetUtcNow());
        outbox.Add(new PaymentRefunded(payment.OrderId, payment.Id, payment.Amount));
    }
}
