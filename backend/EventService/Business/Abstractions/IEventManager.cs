using EventService.Domain.Entities;

namespace EventService.Business.Abstractions
{
    public interface IEventManager
    {
        public Task<Event?> GetEventByIdAsync(Guid eventId, CancellationToken cancellationToken = default);
    }
}