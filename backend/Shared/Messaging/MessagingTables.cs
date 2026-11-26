using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Ticketing.Shared.Messaging;

public sealed class OutboxMessage
{
    public Guid Id { get; private set; }
    public string Type { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public string? TraceParent { get; private set; }

    private OutboxMessage() { }

    public static OutboxMessage From(IntegrationEvent integrationEvent) => new()
    {
        Id = integrationEvent.MessageId,
        Type = integrationEvent.GetType().Name,
        Payload = JsonSerializer.Serialize(
            integrationEvent, integrationEvent.GetType(), MessageSerialization.Options),
        OccurredAt = integrationEvent.OccurredAt,
        TraceParent = Activity.Current?.Id
    };

    public void MarkProcessed(DateTimeOffset now) => ProcessedAt = now;
}

/// <summary>Inbox row: proof that a consumer already handled a message.</summary>
public sealed class ProcessedMessage
{
    public Guid MessageId { get; private set; }
    public string Consumer { get; private set; } = null!;
    public DateTimeOffset ProcessedAt { get; private set; }

    private ProcessedMessage() { }
}

public static class MessageSerialization
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

public static class MessagingModelBuilderExtensions
{
    public static ModelBuilder AddMessagingTables(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(builder =>
        {
            builder.ToTable("OutboxMessages");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Type).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Payload).IsRequired().HasColumnType("jsonb");
            builder.Property(x => x.TraceParent).HasMaxLength(100);
            builder.HasIndex(x => x.OccurredAt)
                .HasFilter("\"ProcessedAt\" IS NULL")
                .HasDatabaseName("IX_OutboxMessages_Pending");
        });

        modelBuilder.Entity<ProcessedMessage>(builder =>
        {
            builder.ToTable("ProcessedMessages");
            builder.HasKey(x => new { x.MessageId, x.Consumer });
            builder.Property(x => x.Consumer).HasMaxLength(100);
        });

        return modelBuilder;
    }
}

public sealed class EfOutbox<TContext>(TContext context) : IOutbox where TContext : DbContext
{
    public void Add(IntegrationEvent integrationEvent)
        => context.Set<OutboxMessage>().Add(OutboxMessage.From(integrationEvent));
}
