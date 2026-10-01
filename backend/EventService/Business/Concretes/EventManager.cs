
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

        public EventManager(
            IEventRepository eventRepository)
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
                Status = EventStatus.Draft,
            };

            for (int i = 0; i < createEventDto.Ticket.TicketQuantity; i++)
            {
                var ticket = new Ticket
                {
                    EventId = entity.Id,
                    SeatNumber = $"Seat-{i + 1}",
                    Price = createEventDto.Ticket.Price
                };
                entity.Tickets.Add(ticket);
            }

            await _eventRepository.AddAsync(entity, cancellationToken);
            await _eventRepository.SaveChangesAsync(cancellationToken);
        }

        public async Task UpdateEventAsync(UpdateEventDto updateEventDto, CancellationToken cancellationToken = default)
        {
            var entity = await _eventRepository.GetByIdAsync(updateEventDto.Id, null, cancellationToken);

            if (entity == null)
            {
                throw NotFoundException.ForEvent(updateEventDto.Id);
            }

            entity.Name = updateEventDto.Name;
            entity.Venue = updateEventDto.Venue;
            entity.StartDate = updateEventDto.StartDate;
            entity.Status = updateEventDto.Status;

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

        public async Task <ICollection<ListTicketDto>> ListTicketsByEvent(Guid eventId, CancellationToken cancellationToken = default)
        {
            var eventEntity = await _eventRepository.GetByIdAsync(
                eventId, null, cancellationToken);

            if (eventEntity is null)
                throw NotFoundException.ForEvent(eventId);

            if (eventEntity.Status != EventStatus.Published)
                throw new BusinessValidationException(
                    "Only tickets for published events can be listed.");

            return await _eventRepository.ListTicketsAsync(
                eventId, cancellationToken);
        }

        public async Task<TicketForReservationDto> GetTicketForReservationAsync(Guid ticketId, CancellationToken cancellationToken = default)
        {
            var ticket = await _eventRepository.GetTicketForReservationAsync(
                ticketId, DateTimeOffset.UtcNow, cancellationToken);

            if (ticket is null)
                throw new NotFoundException("Ticket or event not found.");

            if (!ticket.CanReserve)
                throw new BusinessValidationException(
                    "Event is not published or start time has passed.");

            return ticket;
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