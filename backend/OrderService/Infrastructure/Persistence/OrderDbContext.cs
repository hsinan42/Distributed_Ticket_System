using Microsoft.EntityFrameworkCore;
using OrderService.Domain.Entities;
using Ticketing.Shared.Messaging;

namespace OrderService.Infrastructure.Persistence;

public sealed class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(builder =>
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.FailureReason).HasMaxLength(300);
            builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(3);
            builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Venue).IsRequired().HasMaxLength(200);
            builder.Property(x => x.TicketCode).HasMaxLength(20);
            builder.Property(x => x.EventId);
            builder.Property(x => x.IsRefunded);
            builder.Property(x => x.StartsAt);
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.UpdatedAt);

            // One seat hold can only be paid for by one order that has not failed.
            builder.HasIndex(x => x.HoldId)
                .IsUnique()
                .HasFilter("\"Status\" <> 'Failed'")
                .HasDatabaseName("UX_Orders_ActiveHold");
            builder.HasIndex(x => new { x.UserId, x.CreatedAt });
            builder.HasIndex(x => x.TicketCode).IsUnique();

            builder.OwnsMany(x => x.Items, items =>
            {
                items.ToTable("OrderItems");
                items.WithOwner().HasForeignKey("OrderId");
                items.HasKey(x => x.Id);
                items.Property(x => x.Id).ValueGeneratedNever();
                items.Property(x => x.TicketId);
                items.Property(x => x.SeatLabel).IsRequired().HasMaxLength(30);
                items.Property(x => x.Price).HasPrecision(18, 2);
            });
            builder.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<IdempotencyRecord>(builder =>
        {
            builder.HasKey(x => new { x.UserId, x.Key });
            builder.Property(x => x.Key).HasMaxLength(100);
            builder.Property(x => x.RequestHash).IsRequired().HasMaxLength(64);
            builder.Property(x => x.StatusCode);
            builder.Property(x => x.ResponseBody).IsRequired();
            builder.Property(x => x.CreatedAt);
        });

        modelBuilder.AddMessagingTables();
    }
}
