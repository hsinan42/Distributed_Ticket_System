using EventService.Business.DTOs;
using EventService.Domain.Entities;

namespace EventService.Business.Abstractions
{
    public interface IEventManager
    {
        Task CreateEventAsync(CreateEventDto createEventDto, CancellationToken cancellationToken = default);
        Task UpdateEventAsync(UpdateEventDto updateEventDto, CancellationToken cancellationToken = default);
        Task<GetByIdEventDto> GetEventByIdAsync(Guid eventId, CancellationToken cancellationToken = default);
        Task<ICollection<ListEventDto>> GetAllEventsAsync(CancellationToken cancellationToken = default);
        Task <ICollection<ListTicketDto>> ListTicketsByEvent(Guid eventId, CancellationToken cancellationToken = default);
        Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default);
        Task<TicketForReservationDto> GetTicketForReservationAsync(Guid ticketId,CancellationToken cancellationToken = default);
    }
}