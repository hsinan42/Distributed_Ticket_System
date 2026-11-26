using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using EventService.Domain.Entities;
using EventService.Domain.Enums;
using Ticketing.Shared.Errors;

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

        public async Task<Guid> CreateEventAsync(CreateEventDto createEventDto, CancellationToken cancellationToken = default)
        {
            var entity = new Event
            {
                Name = createEventDto.Name,
                Venue = createEventDto.Venue,
                StartDate = createEventDto.StartDate.ToUniversalTime(),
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

            return entity.Id;
        }

        public async Task UpdateEventAsync(UpdateEventDto updateEventDto, CancellationToken cancellationToken = default)
        {
            var entity = await FindAsync(updateEventDto.Id, cancellationToken);

            // A showtime takes its name, hall and time slot from the schedule. Changing them
            // here would skip the check that keeps two movies out of the same hall.
            if (entity.MovieId is not null)
                throw new BusinessValidationException(
                    "Film seansları buradan değiştirilemez; seansı iptal edip yeniden oluşturun.");

            entity.Name = updateEventDto.Name;
            entity.Venue = updateEventDto.Venue;
            entity.StartDate = updateEventDto.StartDate.ToUniversalTime();
            entity.Status = updateEventDto.Status;

            _eventRepository.Update(entity);
            await _eventRepository.SaveChangesAsync(cancellationToken);
        }

        public async Task<GetByIdEventDto> GetEventByIdAsync(Guid eventId, bool includeUnpublished, CancellationToken cancellationToken = default)
        {
            var entity = await FindAsync(eventId, cancellationToken);

            if (!includeUnpublished && entity.Status != EventStatus.Published)
                throw EventNotFound();

            return entity.ToDetailDto();
        }

        public async Task<ICollection<ListEventDto>> GetAllEventsAsync(bool includeUnpublished, CancellationToken cancellationToken = default)
        {
            var entities = await _eventRepository.GetAllAsync(
                includeUnpublished ? null : x => x.Status == EventStatus.Published,
                cancellationToken);

            return entities
                .OrderBy(entity => entity.StartDate)
                .Select(entity => entity.ToListDto())
                .ToList();
        }

        public async Task<ICollection<ListTicketDto>> ListTicketsByEventAsync(Guid eventId, CancellationToken cancellationToken = default)
        {
            var eventEntity = await FindAsync(eventId, cancellationToken);

            if (eventEntity.Status != EventStatus.Published)
                throw new BusinessValidationException(
                    "Yalnızca yayındaki etkinliklerin biletleri listelenebilir.");

            return await _eventRepository.ListTicketsAsync(
                eventId, cancellationToken);
        }

        public async Task<IReadOnlyList<TicketDetailsDto>> LookupTicketsAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default)
        {
            var requested = ticketIds.Distinct().ToArray();
            var tickets = await _eventRepository.GetTicketDetailsAsync(
                requested, DateTimeOffset.UtcNow, cancellationToken);

            if (tickets.Count != requested.Length)
                throw new NotFoundException("Koltuk veya etkinlik bulunamadı.");

            return tickets;
        }

        public async Task DeleteEventAsync(Guid eventId, CancellationToken cancellationToken = default)
        {
            var entity = await FindAsync(eventId, cancellationToken);

            _eventRepository.Remove(entity);
            await _eventRepository.SaveChangesAsync(cancellationToken);
        }

        private async Task<Event> FindAsync(Guid eventId, CancellationToken cancellationToken)
            => await _eventRepository.GetByIdAsync(eventId, null, cancellationToken)
                ?? throw EventNotFound();

        private static NotFoundException EventNotFound() => new("Etkinlik bulunamadı.");
    }
}
