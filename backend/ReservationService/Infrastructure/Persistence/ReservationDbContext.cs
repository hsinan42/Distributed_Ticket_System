using Microsoft.EntityFrameworkCore;
using ReservationService.Domain.Entities;
using Ticketing.Shared.Messaging;

namespace ReservationService.Infrastructure.Persistence
{
    public class ReservationDbContext : DbContext
    {
        public ReservationDbContext(DbContextOptions<ReservationDbContext> options) : base(options)
        {
        }

        public DbSet<TicketInventory> TicketInventories
            => Set<TicketInventory>();

        public DbSet<Reservation> Reservations
            => Set<Reservation>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReservationDbContext).Assembly);
            modelBuilder.AddMessagingTables();
        }
    }
}
