using ReservationService.Domain.Entities;

namespace ReservationService.Business.Abstractions
{
    public interface IReservationRepository
    {
        Task<bool> TryCreateAsync(
            Reservation reservation,
            CancellationToken cancellationToken = default);
        
        Task<int> ExpireDueAsync(
            DateTimeOffset now,
            int batchSize,
            CancellationToken cancellationToken = default);
    }
}