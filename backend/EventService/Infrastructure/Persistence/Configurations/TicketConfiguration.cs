using EventService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventService.Infrastructure.Persistence.Configurations
{
    public class TicketConfiguration : IEntityTypeConfiguration<Ticket>
    {
        public void Configure(EntityTypeBuilder<Ticket> builder)
        {
            builder.HasKey(t => t.Id);
            builder.HasOne<Event>()
                   .WithMany(e => e.Tickets)
                   .HasForeignKey(t => t.EventId)
                   .OnDelete(DeleteBehavior.Cascade);
            builder.Property(t => t.SeatNumber)
                .IsRequired()
                .HasMaxLength(30);

            builder.HasIndex(t => new { t.EventId, t.SeatNumber })
                .IsUnique();

            builder.Property(t => t.Price)
                .HasPrecision(18, 2);

            builder.Property(t => t.RowLabel)
                .IsRequired()
                .HasMaxLength(5);

            builder.Property(t => t.SeatType)
                .HasConversion<int>();
        }
    }
}
