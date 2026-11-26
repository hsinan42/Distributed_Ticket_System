using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Ticketing.Shared.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    /// <summary>Example: amqp://user:password@localhost:5672</summary>
    public string Uri { get; init; } = string.Empty;
    public int PrefetchCount { get; init; } = 16;
    public int MaxAttempts { get; init; } = 5;
    public int RetryDelayMilliseconds { get; init; } = 5000;
    public int OutboxPollMilliseconds { get; init; } = 500;
}

public sealed class RabbitMqConnection(IOptions<RabbitMqOptions> options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;

    public async Task<IChannel> CreateChannelAsync(
        CreateChannelOptions? channelOptions,
        CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        return await connection.CreateChannelAsync(channelOptions, cancellationToken);
    }

    public async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            Topology.Exchange, ExchangeType.Topic, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);

        foreach (var (queue, routingKeys) in Topology.Bindings)
        {
            await DeclareQueueAsync(channel, queue, null, cancellationToken);
            await DeclareQueueAsync(channel, Topology.DeadQueue(queue), null, cancellationToken);

            // Messages wait here for the delay, then dead-letter back into the main queue.
            await DeclareQueueAsync(channel, Topology.RetryQueue(queue), new Dictionary<string, object?>
            {
                ["x-message-ttl"] = options.Value.RetryDelayMilliseconds,
                ["x-dead-letter-exchange"] = string.Empty,
                ["x-dead-letter-routing-key"] = queue
            }, cancellationToken);

            foreach (var routingKey in routingKeys)
            {
                await channel.QueueBindAsync(
                    queue, Topology.Exchange, routingKey, cancellationToken: cancellationToken);
            }
        }
    }

    private static Task DeclareQueueAsync(
        IChannel channel,
        string queue,
        IDictionary<string, object?>? arguments,
        CancellationToken cancellationToken)
        => channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false,
            arguments: arguments, cancellationToken: cancellationToken);

    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
            return _connection;

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
                return _connection;

            if (_connection is not null)
                await _connection.DisposeAsync();

            var factory = new ConnectionFactory { Uri = new Uri(options.Value.Uri) };
            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();

        _gate.Dispose();
    }
}
