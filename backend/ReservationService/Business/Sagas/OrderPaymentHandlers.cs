using Microsoft.Extensions.Options;
using ReservationService.Business.Abstractions;
using ReservationService.Business.Configurations;
using ReservationService.Business.DTOs;
using ReservationService.Domain.Entities;
using ReservationService.Domain.Enums;
using Ticketing.Shared.Messaging;

namespace ReservationService.Business.Sagas
{
    // Reservation side of the order saga. Each handler runs in the consumer's transaction:
    // seat changes, the inbox record and outgoing events commit together.

    /// <summary>Step 1: pin the seats to the order before any money moves.</summary>
    public sealed class OrderCreatedHandler(
        IReservationRepository reservations,
        IOutbox outbox,
        TimeProvider timeProvider,
        IOptions<ReservationOptions> options) : IIntegrationEventHandler<OrderCreated>
    {
        public async Task HandleAsync(OrderCreated message, CancellationToken cancellationToken)
        {
            var now = timeProvider.GetUtcNow();
            var hold = await reservations.LockHoldAsync(message.HoldId, cancellationToken);

            var lockable = hold.Count > 0
                && hold.All(x => x.UserId == message.UserId && x.CanLock(message.OrderId, now));

            if (!lockable)
            {
                outbox.Add(new ReservationRejected(
                    message.OrderId, message.HoldId, "Koltuk seçiminin süresi doldu."));
                return;
            }

            var lockedUntil = now.AddSeconds(options.Value.PaymentWindowSeconds);

            foreach (var reservation in hold)
                reservation.TryLock(message.OrderId, now, lockedUntil);

            outbox.Add(new ReservationLocked(
                message.OrderId,
                message.UserId,
                message.HoldId,
                message.Amount,
                message.Currency,
                message.PaymentToken));
        }
    }

    /// <summary>Step 2a: payment succeeded, so the seats are sold.</summary>
    public sealed class PaymentSucceededHandler(
        IReservationRepository reservations,
        IOutbox outbox,
        ISeatNotifier seatNotifier,
        IPostCommitActions postCommit) : IIntegrationEventHandler<PaymentSucceeded>
    {
        public async Task HandleAsync(PaymentSucceeded message, CancellationToken cancellationToken)
        {
            var hold = await reservations.LockHoldAsync(message.HoldId, cancellationToken);

            // Already sold to this order: answering with a rejection would refund a good sale.
            if (hold.Count > 0 && hold.All(x =>
                    x.OrderId == message.OrderId && x.Status == ReservationStatus.Confirmed))
                return;

            if (hold.Count == 0 || !hold.All(x => x.CanConfirm(message.OrderId)))
            {
                // The seats are gone; the payment service refunds when it sees this.
                outbox.Add(new ReservationRejected(
                    message.OrderId, message.HoldId, "Koltuklar artık ayrılmış değil."));
                return;
            }

            var inventories = await reservations.LockInventoriesAsync(
                hold.Select(x => x.TicketId).ToArray(), cancellationToken);

            foreach (var reservation in hold)
            {
                var inventory = inventories.Single(x => x.TicketId == reservation.TicketId);

                if (!reservation.TryConfirm(message.OrderId) || !inventory.TrySell())
                    throw new InvalidOperationException(
                        $"Cannot sell reservation {reservation.Id}: inventory state is inconsistent.");
            }

            outbox.Add(new ReservationConfirmed(message.OrderId, message.HoldId));

            postCommit.Add(token => seatNotifier.NotifyAsync(
                hold[0].EventId,
                hold.Select(x => new SeatStateDto(x.TicketId, SeatStates.Sold)).ToList(),
                token));
        }
    }

    /// <summary>Step 2b (compensation): payment failed, so the seats go back on sale.</summary>
    public sealed class PaymentFailedHandler(
        IReservationRepository reservations,
        ISeatNotifier seatNotifier,
        IPostCommitActions postCommit) : IIntegrationEventHandler<PaymentFailed>
    {
        public async Task HandleAsync(PaymentFailed message, CancellationToken cancellationToken)
        {
            var hold = await reservations.LockHoldAsync(message.HoldId, cancellationToken);
            var owned = hold.Where(x => x.CanConfirm(message.OrderId)).ToList();

            if (owned.Count == 0)
                return;

            var inventories = await reservations.LockInventoriesAsync(
                owned.Select(x => x.TicketId).ToArray(), cancellationToken);

            foreach (Reservation reservation in owned)
            {
                var inventory = inventories.Single(x => x.TicketId == reservation.TicketId);

                if (!reservation.TryCancel() || !inventory.TryRelease())
                    throw new InvalidOperationException(
                        $"Cannot release reservation {reservation.Id}: inventory state is inconsistent.");
            }

            postCommit.Add(token => seatNotifier.NotifyAsync(
                owned[0].EventId,
                owned.Select(x => new SeatStateDto(x.TicketId, SeatStates.Available)).ToList(),
                token));
        }
    }
}
