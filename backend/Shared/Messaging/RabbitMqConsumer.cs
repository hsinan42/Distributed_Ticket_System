using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Ticketing.Shared.Hosting;

namespace Ticketing.Shared.Messaging;

/// <summary>A deserialized message that is ready to run inside a service scope.</summary>
public sealed record PreparedMessage(Guid MessageId, Func<CancellationToken, Task> HandleAsync);

public sealed class SubscriptionRegistry(string queue)
{
    private readonly Dictionary<string, Func<IServiceProvider, byte[], PreparedMessage>> _handlers = [];

    public string Queue { get; } = queue;

    public IEnumerable<string> EventNames => _handlers.Keys;

    public void Add<TEvent>() where TEvent : IntegrationEvent
        => _handlers[typeof(TEvent).Name] = (provider, body) =>
        {
            var integrationEvent = JsonSerializer.Deserialize<TEvent>(body, MessageSerialization.Options)
                ?? throw new JsonException("Empty message body.");
            var handler = provider.GetRequiredService<IIntegrationEventHandler<TEvent>>();

            return new PreparedMessage(
                integrationEvent.MessageId,
                token => handler.HandleAsync(integrationEvent, token));
        };

    public PreparedMessage Prepare(string type, IServiceProvider provider, byte[] body)
        => _handlers.TryGetValue(type, out var factory)
            ? factory(provider, body)
            : throw new InvalidOperationException($"No handler is registered for {type}.");
}

public sealed class RabbitMqConsumer<TContext>(
    IServiceScopeFactory scopeFactory,
    RabbitMqConnection connection,
    SubscriptionRegistry subscriptions,
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqConsumer<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    private readonly SemaphoreSlim _publishGate = new(1, 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var prefetch = (ushort)options.Value.PrefetchCount;

                await using var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(
                        publisherConfirmationsEnabled: true,
                        publisherConfirmationTrackingEnabled: true,
                        consumerDispatchConcurrency: prefetch),
                    stoppingToken);

                await connection.DeclareTopologyAsync(channel, stoppingToken);
                await channel.BasicQosAsync(0, prefetch, false, stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(channel, delivery, stoppingToken);

                await channel.BasicConsumeAsync(
                    subscriptions.Queue, autoAck: false, consumer, stoppingToken);

                logger.LogInformation("Consuming queue {Queue}.", subscriptions.Queue);

                while (channel.IsOpen)
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning("RabbitMQ consumer unavailable, will retry: {Error}", exception.Message);

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task OnReceivedAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        CancellationToken cancellationToken)
    {
        // The body buffer is only valid during this callback.
        var body = delivery.Body.ToArray();
        var type = delivery.BasicProperties.Type ?? delivery.RoutingKey;
        var headers = delivery.BasicProperties.Headers;
        var traceParent = headers is not null
            && headers.TryGetValue(MessageHeaders.TraceParent, out var raw)
            && raw is byte[] bytes
                ? Encoding.UTF8.GetString(bytes)
                : null;

        using var activity = Telemetry.Messaging.StartActivity(
            $"consume {type}", ActivityKind.Consumer, traceParent);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<TContext>();
            var message = subscriptions.Prepare(type, scope.ServiceProvider, body);

            var processed = await InboxProcessor.ProcessOnceAsync(
                context, message.MessageId, subscriptions.Queue, message.HandleAsync, cancellationToken);

            if (processed)
            {
                await scope.ServiceProvider.GetRequiredService<PostCommitActions>()
                    .RunAsync(cancellationToken);
            }
            else
            {
                logger.LogInformation(
                    "Skipped duplicate message {MessageId} ({Type}).", message.MessageId, type);
            }

            await channel.BasicAckAsync(delivery.DeliveryTag, false, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Unacknowledged messages are redelivered after restart.
        }
        catch (Exception exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
            await RetryOrParkAsync(channel, delivery, body, type, exception, cancellationToken);
        }
    }

    private async Task RetryOrParkAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        byte[] body,
        string type,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var headers = delivery.BasicProperties.Headers is { } existing
            ? new Dictionary<string, object?>(existing)
            : [];
        var attempt = headers.TryGetValue(MessageHeaders.Attempt, out var value) && value is int number
            ? number + 1
            : 1;
        headers[MessageHeaders.Attempt] = attempt;

        var exhausted = attempt >= options.Value.MaxAttempts;
        var target = exhausted
            ? Topology.DeadQueue(subscriptions.Queue)
            : Topology.RetryQueue(subscriptions.Queue);

        logger.Log(
            exhausted ? LogLevel.Error : LogLevel.Warning,
            exception,
            "Handling {Type} failed (attempt {Attempt}); moved to {Queue}.",
            type, attempt, target);

        var properties = new BasicProperties(delivery.BasicProperties)
        {
            Type = type,
            Headers = headers,
            Persistent = true
        };

        await _publishGate.WaitAsync(cancellationToken);
        try
        {
            await channel.BasicPublishAsync(
                string.Empty, target, mandatory: true, properties, body, cancellationToken);
            await channel.BasicAckAsync(delivery.DeliveryTag, false, cancellationToken);
        }
        finally
        {
            _publishGate.Release();
        }
    }
}
