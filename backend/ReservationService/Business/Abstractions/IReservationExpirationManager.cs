namespace ReservationService.Business.Abstractions
{
    public interface IReservationExpirationManager
    {
        Task<int> ExpireDueAsync(
            int batchSize,
            CancellationToken cancellationToken = default);
    }
}