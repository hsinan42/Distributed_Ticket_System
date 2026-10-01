using EventService.Business.Abstractions;
using EventService.Business.DTOs;
using EventService.Domain.Entities;
using EventService.Domain.Enums;
using EventService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventService.Infrastructure.Repositories
{
    public class EventRepository : Repository<Event>, IEventRepository
    {
        public EventRepository(EventDbContext context) : base(context)
        {
        }

        public Task<TicketForReservationDto?> GetTicketForReservationAsync(Guid ticketId, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            return (
                from ticket in _context.Tickets.AsNoTracking()
                join eventEntity in _context.Events.AsNoTracking()
                    on ticket.EventId equals eventEntity.Id
                where ticket.Id == ticketId
                    && !ticket.IsDeleted
                    && !eventEntity.IsDeleted
                select new TicketForReservationDto(
                    ticket.Id,
                    ticket.EventId,
                    eventEntity.Status == EventStatus.Published 
                        && eventEntity.StartDate > now))
                .SingleOrDefaultAsync(cancellationToken);
        }

        public async Task<ICollection<ListTicketDto>> ListTicketsAsync(Guid eventId, CancellationToken cancellationToken = default)
        {
            return await _context.Tickets
                .AsNoTracking()
                .Where(t => t.EventId == eventId && !t.IsDeleted)
                .Select(t => new ListTicketDto
                    {
                        Id = t.Id,
                        EventId = t.EventId,
                        SeatNumber = t.SeatNumber,
                        Price = t.Price
                    }).ToListAsync(cancellationToken);
        }
    }
}