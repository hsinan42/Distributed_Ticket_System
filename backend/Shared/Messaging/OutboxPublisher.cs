using System.Diagnostics;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Ticketing.Shared.Hosting;

namespace Ticketing.Shared.Messaging;

internal static class MessageHeaders
{
    public const string TraceParent = "traceparent";
    public const string Attempt = "x-attempt";
}

/// <summary>
/// Moves committed outbox rows to RabbitMQ. A row is marked processed only after the broker
/// confirms it, so delivery is at-least-once and consumers must be idempotent.
/// </summary>
public sealed class OutboxPublisher<TContext>(
    IServiceScopeFactory scopeFactory,
    RabbitMqConnection connection,
    IOptions<RabbitMqOptions> options,
    ILogger<OutboxPublisher<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private const int BatchSize = 50;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = TimeSpan.FromMilliseconds(options.Value.OutboxPollMilliseconds);

            try
            {
                if (await PublishBatchAsync(stoppingToken) == BatchSize)
                    continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning("Outbox publishing failed, will retry: {Error}", exception.Message);
                delay = TimeSpan.FromSeconds(3);

                if (_channel is not null)
                {
                    await _channel.DisposeAsync();
                    _channel = null;
                }
            }

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<int> PublishBatchAsync(CancellationToken cancellationToken)
    {
        if (_channel is not { IsOpen: true })
        {
            _channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                cancellationToken);
            await connection.DeclareTopologyAsync(_channel, cancellationToken);
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // SKIP LOCKED lets several instances of a service publish without sending the same row twice.
        var messages = await context.Set<OutboxMessage>()
            .FromSqlInterpolated($"""
                SELECT * FROM "OutboxMessages"
                WHERE "ProcessedAt" IS NULL
                ORDER BY "OccurredAt"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            using var activity = Telemetry.Messaging.StartActivity(
                $"publish {message.Type}", ActivityKind.Producer, message.TraceParent);

            var properties = new BasicProperties
            {
                MessageId = message.Id.ToString(),
                Type = message.Type,
                ContentType = "application/json",
                Persistent = true,
                Headers = new Dictionary<string, object?>()
            };

            var traceParent = activity?.Id ?? message.TraceParent;
            if (traceParent is not null)
                properties.Headers[MessageHeaders.TraceParent] = traceParent;

            await _channel.BasicPublishAsync(
                Topology.Exchange, message.Type, mandatory: true, properties,
                Encoding.UTF8.GetBytes(message.Payload), cancellationToken);

            message.MarkProcessed(DateTimeOffset.UtcNow);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return messages.Count;
    }
}
