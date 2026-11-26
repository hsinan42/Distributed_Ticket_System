using System.ComponentModel.DataAnnotations;

namespace EventService.Business.DTOs
{
    public class CreateTicketDto
    {
        [Range(1, 2000)]
        public int TicketQuantity { get; set; }

        [Range(0.01, 100000)]
        public decimal Price { get; set; }
    }
}
