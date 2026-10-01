namespace ReservationService.Api.Contracts
{
    public sealed record CreateReservationRequest(
        Guid TicketId,
        Guid UserId
    );
}