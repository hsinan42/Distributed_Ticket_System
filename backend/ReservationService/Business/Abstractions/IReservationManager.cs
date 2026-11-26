using ReservationService.Business.DTOs;

namespace ReservationService.Business.Abstractions
{
    public interface IReservationManager
    {
        Task<HoldDto> CreateHoldAsync(
            IReadOnlyCollection<Guid> ticketIds,
            Guid userId,
            CancellationToken cancellationToken = default);

        /// <param name="userId">When set, holds of other users are reported as not found.</param>
        Task<HoldDto> GetHoldAsync(
            Guid holdId,
            Guid? userId,
            CancellationToken cancellationToken = default);

        Task<HoldDto?> GetActiveHoldAsync(
            Guid userId,
            Guid eventId,
            CancellationToken cancellationToken = default);

        Task CancelHoldAsync(
            Guid holdId,
            Guid userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<SeatStateDto>> ListSeatStatesAsync(
            Guid eventId,
            CancellationToken cancellationToken = default);
    }
}
