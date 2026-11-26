using ReservationService.Business.DTOs;

namespace ReservationService.Business.Abstractions
{
    /// <summary>
    /// A cheap, short-lived guard that rejects most losers of a seat race before they reach the
    /// database. It is an optimization only: PostgreSQL remains the source of truth.
    /// </summary>
    public interface ISeatGate
    {
        /// <returns>Null when another request is currently claiming one of the seats.</returns>
        Task<IAsyncDisposable?> TryEnterAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default);
    }

    /// <summary>Tells connected clients that seats changed. Delivery is best effort.</summary>
    public interface ISeatNotifier
    {
        Task NotifyAsync(
            Guid eventId,
            IReadOnlyList<SeatStateDto> changes,
            CancellationToken cancellationToken = default);
    }
}
