using EventService.Business.DTOs;

namespace EventService.Business.Abstractions
{
    public interface IEventManager
    {
        Task<Guid> CreateEventAsync(CreateEventDto createEventDto, CancellationToken cancellationToken = default);
        Task UpdateEventAsync(UpdateEventDto updateEventDto, CancellationToken cancellationToken = default);
        Task<GetByIdEventDto> GetEventByIdAsync(Guid eventId, bool includeUnpublished, CancellationToken cancellationToken = default);
        Task<ICollection<ListEventDto>> GetAllEventsAsync(bool includeUnpublished, CancellationToken cancellationToken = default);
        Task<ICollection<ListTicketDto>> ListTicketsByEventAsync(Guid eventId, CancellationToken cancellationToken = default);
        Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<TicketDetailsDto>> LookupTicketsAsync(IReadOnlyCollection<Guid> ticketIds, CancellationToken cancellationToken = default);
    }
}
