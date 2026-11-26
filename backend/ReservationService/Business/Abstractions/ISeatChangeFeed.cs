using System.Threading.Channels;
using ReservationService.Business.DTOs;

namespace ReservationService.Business.Abstractions
{
    public sealed record SeatChange(Guid EventId, IReadOnlyList<SeatStateDto> Changes);

    public interface ISeatSubscription : IDisposable
    {
        ChannelReader<SeatChange> Reader { get; }
    }

    /// <summary>The live stream of seat changes that this instance receives.</summary>
    public interface ISeatChangeFeed
    {
        ISeatSubscription Subscribe(Guid eventId);
    }
}
