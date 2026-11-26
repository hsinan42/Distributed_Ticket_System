using EventService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventService.Infrastructure.Persistence.Configurations
{
    public class HallConfiguration : IEntityTypeConfiguration<Hall>
    {
        public void Configure(EntityTypeBuilder<Hall> builder)
        {
            builder.HasKey(h => h.Id);
            builder.Property(h => h.Name).IsRequired().HasMaxLength(200);
            builder.Property(h => h.Format).IsRequired().HasMaxLength(40);
            builder.Property(h => h.Rows);
            builder.Property(h => h.SeatsPerRow);
            builder.Property(h => h.AisleAfter);
            builder.Property(h => h.VipRows);
            builder.Ignore(h => h.Capacity);
            builder.HasIndex(h => h.Name).IsUnique().HasFilter("NOT \"IsDeleted\"");
        }
    }
}
