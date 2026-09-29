using EventService.Domain.Entities;
using EventService.Domain.Enums;

namespace EventService.Business.DTOs
{
    public class GetByIdEventDto
    {
        public string Name { get; set; } = null!;
        public string Venue { get; set; } = null!;
        public DateTimeOffset StartDate { get; set; }
        public EventStatus Status { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }     
    }
}