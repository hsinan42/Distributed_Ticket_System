namespace EventService.Business.DTOs
{
    public class ListTicketDto
    {
        public Guid Id { get; set; }
        public Guid EventId { get; set; }
        public string SeatNumber { get; set; } = null!;
        public decimal Price { get; set; }
    }
}