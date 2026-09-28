
using EventService.Business.Abstractions;
using EventService.Domain.Entities;

namespace EventService.Business.Concretes
{
    public class EventManager : IEventManager
    {
        private readonly IEventRepository _eventRepository;

        public EventManager(IEventRepository eventRepository)
        {
            _eventRepository = eventRepository;
        }

        public Task<Event?> GetEventByIdAsync(Guid eventId, CancellationToken cancellationToken = default)
        {

            return _eventRepository.GetByIdAsync(eventId, cancellationToken);
        }
    }
}