using EventService.Domain.Entities;
using EventService.Domain.Enums;

namespace EventService.Business.DTOs
{
    public class GetByIdEventDto
    {
        public string Name { get; private set; } = null!;
        public string Venue { get; private set; } = null!;
        public DateTimeOffset StartDate { get; private set; }
        public EventStatus Status { get; private set; }
        public ICollection<Ticket> Tickets { get; private set; } = new List<Ticket>();
        
    }
}