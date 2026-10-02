using ReservationService.Domain.Enums;

namespace ReservationService.Domain.Entities
{
    public sealed class Reservation : BaseEntity
    {
        public Guid TicketId { get; private set; }
        public Guid EventId { get; private set; }
        public Guid UserId { get; private set; }
        public DateTimeOffset ExpiresAt { get; private set; }

        public ReservationStatus Status { get; private set; }
            = ReservationStatus.Pending;

        private Reservation() { }

        public Reservation(
            Guid ticketId,
            Guid eventId,
            Guid userId,
            DateTimeOffset expiresAt)
        {
            if (ticketId == Guid.Empty
                || eventId == Guid.Empty
                || userId == Guid.Empty)
            {
                throw new ArgumentException("Kimlik alanları boş olamaz.");
            }

            if (expiresAt <= CreatedAt)
                throw new ArgumentException(
                    "Bitiş zamanı gelecekte olmalı.", nameof(expiresAt));

            TicketId = ticketId;
            EventId = eventId;
            UserId = userId;
            ExpiresAt = expiresAt;
        }

        public bool TryExpire(DateTimeOffset now)
        {
            if(!IsDeleted 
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
