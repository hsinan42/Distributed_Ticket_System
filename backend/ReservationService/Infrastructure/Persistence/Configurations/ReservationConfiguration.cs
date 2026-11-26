using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReservationService.Domain.Entities;

namespace ReservationService.Infrastructure.Persistence.Configurations
{
    public class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
    {
        public void Configure(EntityTypeBuilder<Reservation> builder)
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Status).HasConversion<int>();
            builder.Property(x => x.HoldId);
            builder.Property(x => x.OrderId);
            builder.Ignore(x => x.CanUserCancel);

            builder.HasIndex(x => x.TicketId)
                .IsUnique()
                .HasFilter("\"Status\" IN (0, 1)")
                .HasDatabaseName("UX_Reservations_ActiveTicket");

            builder.HasIndex(x => x.HoldId);
            builder.HasIndex(x => new { x.EventId, x.Status });
            builder.HasIndex(x => x.ExpiresAt)
                .HasFilter("\"Status\" = 0")
                .HasDatabaseName("IX_Reservations_Due");
        }
    }
}
