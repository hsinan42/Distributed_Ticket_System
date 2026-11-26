using ReservationService.Domain.Enums;

namespace ReservationService.Domain.Entities
{
    /// <summary>
    /// One seat claimed by one user. Seats chosen together share a <see cref="HoldId"/> and
    /// move through the lifecycle together.
    /// </summary>
    public sealed class Reservation : BaseEntity
    {
        public Guid TicketId { get; private set; }
        public Guid EventId { get; private set; }
        public Guid UserId { get; private set; }
        public Guid HoldId { get; private set; }

        /// <summary>Set once an order starts paying; from then on the user cannot cancel.</summary>
        public Guid? OrderId { get; private set; }

        public DateTimeOffset ExpiresAt { get; private set; }

        public ReservationStatus Status { get; private set; }
            = ReservationStatus.Pending;

        private Reservation() { }

        public Reservation(
            Guid ticketId,
            Guid eventId,
            Guid userId,
            Guid holdId,
            DateTimeOffset expiresAt)
        {
            if (ticketId == Guid.Empty
                || eventId == Guid.Empty
                || userId == Guid.Empty
                || holdId == Guid.Empty)
            {
                throw new ArgumentException("Kimlik alanları boş olamaz.");
            }

            if (expiresAt <= CreatedAt)
                throw new ArgumentException(
                    "Bitiş zamanı gelecekte olmalı.", nameof(expiresAt));

            TicketId = ticketId;
            EventId = eventId;
            UserId = userId;
            HoldId = holdId;
            ExpiresAt = expiresAt;
        }

        /// <summary>
        /// Whether the user may give the seat up. The saga can still cancel a locked seat
        /// with <see cref="TryCancel"/> when its payment fails.
        /// </summary>
        public bool CanUserCancel
            => !IsDeleted && Status == ReservationStatus.Pending && OrderId is null;

        public bool CanLock(Guid orderId, DateTimeOffset now)
            => !IsDeleted
                && Status == ReservationStatus.Pending
                && ExpiresAt > now
                && (OrderId is null || OrderId == orderId);

        /// <summary>Pins the seat to an order and gives payment its own time window.</summary>
        public bool TryLock(Guid orderId, DateTimeOffset now, DateTimeOffset lockedUntil)
        {
            if (orderId == Guid.Empty || lockedUntil <= now || !CanLock(orderId, now))
                return false;

            OrderId = orderId;
            ExpiresAt = lockedUntil;
            UpdateTimestamp();
            return true;
        }

        public bool CanConfirm(Guid orderId)
            => !IsDeleted && Status == ReservationStatus.Pending && OrderId == orderId;

        public bool TryConfirm(Guid orderId)
        {
            if (!CanConfirm(orderId))
                return false;

            Status = ReservationStatus.Confirmed;
            UpdateTimestamp();
            return true;
        }

        public bool TryCancel()
        {
            if (IsDeleted || Status != ReservationStatus.Pending)
                return false;

            Status = ReservationStatus.Cancelled;
            UpdateTimestamp();
            return true;
        }

        public bool TryExpire(DateTimeOffset now)
        {
            if (!IsDeleted
                && Status == ReservationStatus.Pending
                && ExpiresAt <= now)
            {
                Status = ReservationStatus.Expired;
                UpdateTimestamp();
                return true;
            }
            return false;
        }
    }
}
