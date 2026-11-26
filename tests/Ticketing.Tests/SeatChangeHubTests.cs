using ReservationService.Business.Abstractions;
using ReservationService.Business.DTOs;
using ReservationService.Infrastructure.Realtime;

namespace Ticketing.Tests;

public sealed class SeatChangeHubTests
{
    [Fact]
    public void Changes_reach_every_watcher_and_an_unwatched_event_is_forgotten()
    {
        var hub = new SeatChangeHub();
        var eventId = Guid.NewGuid();
        var change = new SeatChange(eventId, [new SeatStateDto(Guid.NewGuid(), SeatStates.Held)]);
        var first = hub.Subscribe(eventId);
        var second = hub.Subscribe(eventId);

        hub.Broadcast(change);

        Assert.True(first.Reader.TryRead(out _));
        Assert.True(second.Reader.TryRead(out _));

        first.Dispose();
        hub.Broadcast(change);

        Assert.False(first.Reader.TryRead(out _));
        Assert.True(second.Reader.TryRead(out _));
        Assert.Equal(1, hub.WatchedEventCount);

        second.Dispose();
        second.Dispose();

        Assert.Equal(0, hub.WatchedEventCount);
    }
}
