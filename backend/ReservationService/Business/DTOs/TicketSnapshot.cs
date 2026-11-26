namespace ReservationService.Business.DTOs
{
    public sealed record TicketSnapshot(
        Guid TicketId,
        Guid EventId,
        bool CanReserve
    );
}
