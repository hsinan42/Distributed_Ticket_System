
using EventService.Domain.Enums;

namespace EventService.Domain.Entities
{
    public class Ticket : BaseEntity
    {
        public Guid EventId { get; set; }
        public string SeatNumber { get; set; } = null!;
        public decimal Price { get; set; }
        public long Version { get; set; }
    }
}
