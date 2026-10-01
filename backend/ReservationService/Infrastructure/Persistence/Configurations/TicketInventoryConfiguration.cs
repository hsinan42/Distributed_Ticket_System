using Microsoft.EntityFrameworkCore;
using ReservationService.Domain.Entities;

namespace ReservationService.Infrastructure.Persistence.Configurations
{
    public class TicketInventoryConfiguration : IEntityTypeConfiguration<TicketInventory>
    {
        public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TicketInventory> builder)
        {
            builder.HasKey(x => x.Id);

            builder.HasIndex(x => x.TicketId)
                .IsUnique()
                .HasDatabaseName("UX_TicketInventory_TicketId");
            
            builder.Property(x => x.Status).HasConversion<int>();

            builder.Property(x => x.Version)
                .IsConcurrencyToken();
        }
    }
}