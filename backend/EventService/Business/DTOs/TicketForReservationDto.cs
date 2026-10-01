namespace EventService.Business.DTOs
{
    public sealed record TicketForReservationDto(
        Guid TicketId,
        Guid EventId,
        bool CanReserve
    );
}
