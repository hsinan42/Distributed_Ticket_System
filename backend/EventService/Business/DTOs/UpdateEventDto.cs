using System.ComponentModel.DataAnnotations;
using EventService.Domain.Enums;

namespace EventService.Business.DTOs
{
    public class UpdateEventDto
    {
        public Guid Id { get; set; }

        [Required, StringLength(200)]
        public string Name { get; set; } = null!;

        [Required, StringLength(200)]
        public string Venue { get; set; } = null!;

        public DateTimeOffset StartDate { get; set; }

        [EnumDataType(typeof(EventStatus))]
        public EventStatus Status { get; set; }
    }
}
