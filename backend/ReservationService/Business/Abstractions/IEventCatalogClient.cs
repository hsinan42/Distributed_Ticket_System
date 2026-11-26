using ReservationService.Business.DTOs;

namespace ReservationService.Business.Abstractions
{
    public interface IEventCatalogClient
    {
        /// <summary>One snapshot per requested ticket; throws when any ticket is unknown.</summary>
        Task<IReadOnlyList<TicketSnapshot>> GetTicketsAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default);
    }
}
