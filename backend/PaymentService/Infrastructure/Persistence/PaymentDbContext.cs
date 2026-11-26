using Microsoft.EntityFrameworkCore;
using PaymentService.Domain.Entities;
using Ticketing.Shared.Messaging;

namespace PaymentService.Infrastructure.Persistence;

public sealed class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Payment>(builder =>
        {
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.UserId);
            builder.Property(x => x.Amount).HasPrecision(18, 2);
            builder.Property(x => x.Currency).IsRequired().HasMaxLength(3);
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(x => x.FailureReason).HasMaxLength(300);
            builder.Property(x => x.CreatedAt);
            builder.Property(x => x.RefundedAt);
            builder.HasIndex(x => x.OrderId).IsUnique().HasDatabaseName("UX_Payments_Order");
        });

        modelBuilder.AddMessagingTables();
    }
}
