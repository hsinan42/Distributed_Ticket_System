using EventService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventService.Infrastructure.Persistence.Configurations
{
    public class MovieConfiguration : IEntityTypeConfiguration<Movie>
    {
        public void Configure(EntityTypeBuilder<Movie> builder)
        {
            builder.HasKey(m => m.Id);
            builder.Property(m => m.Title).IsRequired().HasMaxLength(200);
            builder.Property(m => m.Description).IsRequired().HasMaxLength(2000);
            builder.Property(m => m.Genre).IsRequired().HasMaxLength(80);
            builder.Property(m => m.Director).IsRequired().HasMaxLength(120);
            builder.Property(m => m.AgeRating).IsRequired().HasMaxLength(10);
            builder.Property(m => m.PrimaryColor).IsRequired().HasMaxLength(9);
            builder.Property(m => m.SecondaryColor).IsRequired().HasMaxLength(9);
            builder.Property(m => m.PosterUrl).HasMaxLength(500);
        }
    }
}
