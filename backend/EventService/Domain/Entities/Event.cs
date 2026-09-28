using EventService.Domain.Enums;

namespace EventService.Domain.Entities
{
    public class Event : BaseEntity
    {
        public string Name { get; private set; }
        public string Venue { get; private set; }
        public DateTimeOffset StartDate { get; private set; }
        public EventStatus Status { get; private set; }
        public ICollection<Ticket> Tickets { get; private set; } = new List<Ticket>();

        public Event(string name, string venue, DateTimeOffset startDate)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentException.ThrowIfNullOrWhiteSpace(venue);

            Name = name;
            Venue = venue;
            StartDate = startDate;
            Status = EventStatus.Draft;
        }
    }
}
