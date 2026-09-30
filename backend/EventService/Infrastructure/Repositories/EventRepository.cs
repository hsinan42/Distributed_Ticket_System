using EventService.Business.Abstractions;
using EventService.Domain.Entities;
using EventService.Infrastructure.Persistence;

namespace EventService.Infrastructure.Repositories
{
    public class EventRepository : Repository<Event>, IEventRepository
    {
        public EventRepository(EventDbContext context) : base(context)
        {
        }

        
    }
}