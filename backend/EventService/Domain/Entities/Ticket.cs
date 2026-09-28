
namespace EventService.Domain.Entities
{
    public class Ticket : BaseEntity
    {
        public Guid EventId { get; private set; }
        public string SeatNumber { get; private set; }
        public decimal Price { get; private set; }

        public Ticket(Guid eventId, string seatNumber, decimal price)
        {
            if (eventId == Guid.Empty)
                throw new ArgumentException("EventId cannot be empty.", nameof(eventId));

            ArgumentException.ThrowIfNullOrWhiteSpace(seatNumber);

            if (price <= 0)
                throw new ArgumentOutOfRangeException(nameof(price), "Price must be positive.");

            EventId = eventId;
            SeatNumber = seatNumber;
            Price = price;
        }
    }
}
