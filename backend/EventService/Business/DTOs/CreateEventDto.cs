using System.ComponentModel.DataAnnotations;

namespace EventService.Business.DTOs
{
    public class CreateEventDto
    {
        [Required, StringLength(200)]
        public string Name { get; set; } = null!;

        [Required, StringLength(200)]
        public string Venue { get; set; } = null!;

        public DateTimeOffset StartDate { get; set; }

        [Required]
        public CreateTicketDto Ticket { get; set; } = null!;
    }
}
