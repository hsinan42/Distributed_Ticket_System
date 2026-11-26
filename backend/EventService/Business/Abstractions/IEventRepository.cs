using EventService.Business.DTOs;
using EventService.Domain.Entities;

namespace EventService.Business.Abstractions
{
    public interface IEventRepository : IRepository<Event>
    {
        Task<ICollection<ListTicketDto>> ListTicketsAsync(
            Guid eventId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<TicketDetailsDto>> GetTicketDetailsAsync(
            IReadOnlyCollection<Guid> ticketIds,
            DateTimeOffset now,
            CancellationToken cancellationToken = default);
    }
}
