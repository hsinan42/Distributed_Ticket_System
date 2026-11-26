using System.Text.Json;
using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;
using StackExchange.Redis;

namespace ReservationService.Infrastructure.Realtime
{
    internal static class RedisKeys
    {
        public static readonly RedisChannel SeatChanges = RedisChannel.Literal("seats:changed");

        public static RedisKey Gate(Guid ticketId) => $"seats:gate:{ticketId}";

        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    }

    /// <summary>Short Redis locks per seat. Fails open: without Redis the database still decides.</summary>
    public sealed class RedisSeatGate(
        IConnectionMultiplexer redis,
        ILogger<RedisSeatGate> logger) : ISeatGate
    {
        private static readonly TimeSpan LockLifetime = TimeSpan.FromSeconds(5);

        public async Task<IAsyncDisposable?> TryEnterAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default)
        {
            var lease = new Lease(redis.GetDatabase(), Guid.NewGuid().ToString("N"), logger);

            try
            {
                foreach (var ticketId in ticketIds.Order())
                {
                    if (!await lease.TryTakeAsync(RedisKeys.Gate(ticketId), LockLifetime))
                    {
                        await lease.DisposeAsync();
                        return null;
                    }
                }
            }
            catch (Exception exception) when (exception is RedisException or TimeoutException)
            {
                logger.LogWarning("Redis seat gate unavailable: {Error}", exception.Message);
            }

            return lease;
        }

        private sealed class Lease(IDatabase database, string token, ILogger logger) : IAsyncDisposable
        {
            private readonly List<RedisKey> _keys = [];

            public async Task<bool> TryTakeAsync(RedisKey key, TimeSpan lifetime)
            {
                if (!await database.LockTakeAsync(key, token, lifetime))
                    return false;

                _keys.Add(key);
                return true;
            }

            public async ValueTask DisposeAsync()
            {
                try
                {
                    // LockRelease deletes the key only while it still carries this token.
                    foreach (var key in _keys)
                        await database.LockReleaseAsync(key, token);
                }
                catch (Exception exception) when (exception is RedisException or TimeoutException)
                {
                    logger.LogWarning("Redis seat gate release failed: {Error}", exception.Message);
                }

                _keys.Clear();
            }
        }
    }

    /// <summary>Publishes through Redis so every service instance can update its own clients.</summary>
    public sealed class RedisSeatNotifier(
        IConnectionMultiplexer redis,
        ILogger<RedisSeatNotifier> logger) : ISeatNotifier
    {
        public async Task NotifyAsync(
            Guid eventId,
            IReadOnlyList<SeatStateDto> changes,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var payload = JsonSerializer.Serialize(new SeatChange(eventId, changes), RedisKeys.Json);
                await redis.GetSubscriber().PublishAsync(RedisKeys.SeatChanges, payload);
            }
            catch (Exception exception) when (exception is RedisException or TimeoutException)
            {
                // The database change is already committed; clients catch up by polling.
                logger.LogWarning("Seat change notification failed: {Error}", exception.Message);
            }
        }
    }

    public sealed class RedisSeatSubscriber(
        IConnectionMultiplexer redis,
        SeatChangeHub hub,
        ILogger<RedisSeatSubscriber> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await redis.GetSubscriber().SubscribeAsync(RedisKeys.SeatChanges, (_, value) =>
                    {
                        var change = JsonSerializer.Deserialize<SeatChange>(value.ToString(), RedisKeys.Json);

                        if (change is not null)
                            hub.Broadcast(change);
                    });
                    return;
                }
                catch (Exception exception) when (exception is RedisException or TimeoutException)
                {
                    logger.LogWarning("Redis subscription failed, will retry: {Error}", exception.Message);
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
            }
        }
    }

    /// <summary>Used when no Redis address is configured, for example in a single local instance.</summary>
    public sealed class LocalSeatNotifier(SeatChangeHub hub) : ISeatNotifier
    {
        public Task NotifyAsync(
            Guid eventId,
            IReadOnlyList<SeatStateDto> changes,
            CancellationToken cancellationToken = default)
        {
            hub.Broadcast(new SeatChange(eventId, changes));
            return Task.CompletedTask;
        }
    }

    public sealed class OpenSeatGate : ISeatGate
    {
        private static readonly IAsyncDisposable Nothing = new Released();

        public Task<IAsyncDisposable?> TryEnterAsync(
            IReadOnlyCollection<Guid> ticketIds,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IAsyncDisposable?>(Nothing);

        private sealed class Released : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
