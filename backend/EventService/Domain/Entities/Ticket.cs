
using EventService.Domain.Enums;

namespace EventService.Domain.Entities
{
    public class Ticket : BaseEntity
    {
        public Guid EventId { get; set; }
        public string SeatNumber { get; set; } = null!;
        public decimal Price { get; set; }

        // Seat placement. Tickets of general events (without a hall) keep the defaults.
        public string RowLabel { get; set; } = string.Empty;
        public int RowIndex { get; set; }
        public int SeatColumn { get; set; }
        public SeatType SeatType { get; set; } = SeatType.Standard;
    }
}
