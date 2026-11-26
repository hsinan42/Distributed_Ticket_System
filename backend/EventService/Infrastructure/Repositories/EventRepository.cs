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

        public async Task<IReadOnlyList<TicketDetailsDto>> GetTicketDetailsAsync(
            IReadOnlyCollection<Guid> ticketIds,
            DateTimeOffset now,
            CancellationToken cancellationToken = default)
        {
            return await (
                from ticket in _context.Tickets.AsNoTracking()
                join eventEntity in _context.Events.AsNoTracking()
                    on ticket.EventId equals eventEntity.Id
                where ticketIds.Contains(ticket.Id)
                    && !ticket.IsDeleted
                    && !eventEntity.IsDeleted
                orderby ticket.RowIndex, ticket.SeatColumn, ticket.SeatNumber
                select new TicketDetailsDto(
                    ticket.Id,
                    ticket.EventId,
                    eventEntity.Status == EventStatus.Published
                        && eventEntity.StartDate > now,
                    ticket.SeatNumber,
                    ticket.Price,
                    eventEntity.Name,
                    eventEntity.Venue,
                    eventEntity.StartDate))
                .ToListAsync(cancellationToken);
        }

        public async Task<ICollection<ListTicketDto>> ListTicketsAsync(Guid eventId, CancellationToken cancellationToken = default)
        {
            return await _context.Tickets
                .AsNoTracking()
                .Where(t => t.EventId == eventId && !t.IsDeleted)
                .OrderBy(t => t.RowIndex)
                .ThenBy(t => t.SeatColumn)
                .ThenBy(t => t.SeatNumber)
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
