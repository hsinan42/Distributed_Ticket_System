using System.Threading.Channels;
using ReservationService.Business.Abstractions;

namespace ReservationService.Infrastructure.Realtime
{
    /// <summary>In-process fan-out from seat changes to the open event streams of this instance.</summary>
    public sealed class SeatChangeHub : ISeatChangeFeed
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<Guid, HashSet<Channel<SeatChange>>> _subscribers = [];

        /// <summary>Events that currently have at least one open stream.</summary>
        public int WatchedEventCount
        {
            get
            {
                lock (_gate)
                    return _subscribers.Count;
            }
        }

        public ISeatSubscription Subscribe(Guid eventId)
        {
            // A slow client loses old updates and refetches on reconnect; it never blocks others.
            var channel = Channel.CreateBounded<SeatChange>(new BoundedChannelOptions(100)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });

            lock (_gate)
            {
                if (!_subscribers.TryGetValue(eventId, out var channels))
                    _subscribers[eventId] = channels = [];

                channels.Add(channel);
            }

            return new Subscription(channel.Reader, () => Unsubscribe(eventId, channel));
        }

        public void Broadcast(SeatChange change)
        {
            // TryWrite never blocks on a bounded channel that drops, so the lock is held briefly.
            lock (_gate)
            {
                if (!_subscribers.TryGetValue(change.EventId, out var channels))
                    return;

                foreach (var channel in channels)
                    channel.Writer.TryWrite(change);
            }
        }

        private void Unsubscribe(Guid eventId, Channel<SeatChange> channel)
        {
            lock (_gate)
            {
                // Anyone may open a stream for any id, so an unwatched event must not linger.
                if (_subscribers.TryGetValue(eventId, out var channels)
                    && channels.Remove(channel)
                    && channels.Count == 0)
                {
                    _subscribers.Remove(eventId);
                }
            }
        }

        private sealed class Subscription(ChannelReader<SeatChange> reader, Action dispose) : ISeatSubscription
        {
            public ChannelReader<SeatChange> Reader { get; } = reader;

            public void Dispose() => dispose();
        }
    }
}
