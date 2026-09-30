using EventService.Domain.Enums;

namespace EventService.Business.DTOs
{
    public class CreateEventDto
    {
        public string Name { get; set; } = null!;
        public string Venue { get; set; } = null!;
        public DateTimeOffset StartDate { get; set; }
        public CreateTicketDto Ticket { get; set; } = null!;
    }
}