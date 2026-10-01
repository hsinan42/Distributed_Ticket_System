using ReservationService.Business.DTOs;

namespace ReservationService.Business.Abstractions
{
    public interface IReservationManager
    {
        Task<ReservationResult> CreateAsync(
            Guid ticketId,
            Guid userId,
            CancellationToken cancellationToken = default);
    }
}