
using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using EventService.Business.Exceptions;
using EventService.Domain.Entities;
using EventService.Domain.Enums;

namespace EventService.Business.Concretes
{
    public class EventManager : IEventManager
    {
        private readonly IEventRepository _eventRepository;

        public EventManager(IEventRepository eventRepository)
        {
            _eventRepository = eventRepository;
        }

        public async Task CreateEventAsync(CreateEventDto createEventDto, CancellationToken cancellationToken = default)
        {
            var entity = new Event
            {
                Name = createEventDto.Name,
                Venue = createEventDto.Venue,
                StartDate = createEventDto.StartDate,
                Status = createEventDto.Status ?? EventStatus.Draft
            };

            await _eventRepository.AddAsync(entity, cancellationToken);
            await _eventRepository.SaveChangesAsync(cancellationToken);
        }

        public async Task UpdateEventAsync(Guid eventId, CreateEventDto updateEventDto, CancellationToken cancellationToken = default)
        {
            var entity = await _eventRepository.GetByIdAsync(eventId, null, cancellationToken);

            if (entity == null)
            {
                throw NotFoundException.ForEvent(eventId);
            }

            entity.Name = updateEventDto.Name;
            entity.Venue = updateEventDto.Venue;
            entity.StartDate = updateEventDto.StartDate;
            entity.Status = updateEventDto.Status ?? entity.Status;

            _eventRepository.Update(entity, cancellationToken);
            await _eventRepository.SaveChangesAsync(cancellationToken);
        }
    
        public async Task<GetByIdEventDto> GetEventByIdAsync(Guid eventId, CancellationToken cancellationToken = default)
        {
            var entity = await _eventRepository.GetByIdAsync(eventId, null, cancellationToken);

            if (entity == null)
            {
                throw NotFoundException.ForEvent(eventId);
            }

            return new GetByIdEventDto
            {
                Name = entity.Name,
                Venue = entity.Venue,
                StartDate = entity.StartDate,
                Status = entity.Status,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<ICollection<ListEventDto>> GetAllEventsAsync(CancellationToken cancellationToken = default)
        {
            var entities = await _eventRepository.GetAllAsync(null, cancellationToken);

            return entities.Select(entity => new ListEventDto
            {
                Id = entity.Id,
                Name = entity.Name,
                Venue = entity.Venue,
                StartDate = entity.StartDate,
                Status = entity.Status,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt
            }).ToList();
        }

        public async Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default)
        {
            var entity = await _eventRepository.GetByIdAsync(eventId, null, cancellationToken);

            if (entity == null)
            {
                throw NotFoundException.ForEvent(eventId);
            }

            await _eventRepository.DeleteAsync(entity, cancellationToken);
        }
    }
}