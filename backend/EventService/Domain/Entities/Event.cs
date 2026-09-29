using System.ComponentModel.DataAnnotations;
using EventService.Domain.Enums;

namespace EventService.Domain.Entities
{
    public class Event : BaseEntity
    {
        public string Name { get; set; } = null!;
        public string Venue { get; set; } = null!;
        public DateTimeOffset StartDate { get; set; }
        public EventStatus Status { get; set; } = EventStatus.Draft;
        public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
    }
}
